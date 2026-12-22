using System.Threading.Channels;
using Xunit;

namespace Battleships.Core.Tests;

public class RemoteOpponentTests
{
    private static readonly CancellationToken Token = TestContext.Current.CancellationToken;

    private sealed class MemoryChannel(Channel<byte[]> incoming, Channel<byte[]> outgoing) : IMessageChannel
    {
        /// <summary>Changes messages on their way out, to act as a cheater.</summary>
        public Func<byte[], byte[]> Tamper { get; set; } = message => message;

        public void Send(byte[] message) => outgoing.Writer.TryWrite(Tamper(message));

        public Task<byte[]> ReceiveAsync(CancellationToken cancellationToken) =>
            incoming.Reader.ReadAsync(cancellationToken).AsTask();
    }

    private static (MemoryChannel Host, MemoryChannel Guest) Connect()
    {
        var (a, b) = (Channel.CreateUnbounded<byte[]>(), Channel.CreateUnbounded<byte[]>());
        return (new MemoryChannel(a, b), new MemoryChannel(b, a));
    }

    private static async Task<(BattleMatch Host, BattleMatch Guest)> StartAsync(
        MemoryChannel host, MemoryChannel guest, int seed
    )
    {
        var random = new Random(seed);
        var hostMatch = RemoteOpponent.StartMatchAsync(host, PlayerBoard.CreateRandom(random), true, random, Token);
        var guestMatch = RemoteOpponent.StartMatchAsync(guest, PlayerBoard.CreateRandom(random), false, random, Token);
        return (await hostMatch, await guestMatch);
    }

    private static async Task PlayAsync(BattleMatch match, Random random)
    {
        while (match.Winner is null)
        {
            if (match.Turn == Side.Opponent)
            {
                await match.WaitForOpponentAsync(Token);
                continue;
            }

            var cells = (
                from row in Enumerable.Range(0, GameRules.BoardSize)
                from column in Enumerable.Range(0, GameRules.BoardSize)
                let cell = new Coordinate(column, row)
                where match.Target.CanShoot(cell)
                select cell).ToArray();
            await match.FireAsync(cells[random.Next(cells.Length)], Token);
        }
    }

    [Fact]
    public async Task BothSidesAgreeOnTurnsWinnerAndFleets()
    {
        var firstTurns = new HashSet<Side>();
        for (var seed = 0; seed < 20; seed++)
        {
            var (hostChannel, guestChannel) = Connect();
            var (host, guest) = await StartAsync(hostChannel, guestChannel, seed);
            Assert.NotEqual(host.Turn, guest.Turn);
            firstTurns.Add(host.Turn);

            await Task.WhenAll(PlayAsync(host, new Random(seed)), PlayAsync(guest, new Random(seed + 100)));
            Assert.NotEqual(host.Winner, guest.Winner);

            var hostSees = host.RevealOpponentAsync(Token);
            var guestSees = guest.RevealOpponentAsync(Token);
            Assert.Equal(guest.Board.Ships, (await hostSees).Ships);
            Assert.Equal(host.Board.Ships, (await guestSees).Ships);
        }

        Assert.Equal(2, firstTurns.Count);
    }

    [Fact]
    public async Task SwappingTheFleetAfterTheMatchIsCaught()
    {
        var (hostChannel, guestChannel) = Connect();
        var (host, guest) = await StartAsync(hostChannel, guestChannel, 1);
        await Task.WhenAll(PlayAsync(host, new Random(1)), PlayAsync(guest, new Random(2)));

        var other = FleetSecret.Create(PlayerBoard.CreateRandom(new Random(99)));
        guestChannel.Tamper = message => [message[0], .. other.Bytes];
        _ = guest.RevealOpponentAsync(Token);

        await Assert.ThrowsAsync<ProtocolException>(() => host.RevealOpponentAsync(Token));
    }

    [Fact]
    public async Task HidingAHitIsCaughtAfterTheMatch()
    {
        var (hostChannel, guestChannel) = Connect();
        var (host, guest) = await StartAsync(hostChannel, guestChannel, 1);

        // The guest answers "miss" to the host's first hit, then both play on as if it were true.
        var secret = guest.Board.Ships[0].Start;
        guestChannel.Tamper = message => message is [3, _] ? [3, (byte)ShotResult.Miss] : message;
        if (host.Turn == Side.Opponent)
        {
            var water = AllCells().First(cell => host.Board.ShipAt(cell) is null);
            var incoming = host.WaitForOpponentAsync(Token);
            await guest.FireAsync(water, Token);
            await incoming;
        }

        var answer = guest.WaitForOpponentAsync(Token);
        Assert.Equal(ShotResult.Miss, await host.FireAsync(secret, Token));
        await answer;

        guestChannel.Tamper = message => message;
        _ = guest.Opponent.RevealAsync(Token);
        await Assert.ThrowsAsync<ProtocolException>(() => host.Opponent.RevealAsync(Token));
    }

    [Fact]
    public async Task AlwaysAnsweringMissIsCaughtWhenNoCellIsLeft()
    {
        var (own, theirs) = Connect();
        theirs.Send([1, RemoteOpponent.Version, 0, .. new byte[32]]);
        var match = await RemoteOpponent.StartMatchAsync(own, PlayerBoard.CreateRandom(new Random(1)), true, new Random(1), Token);

        var cells = AllCells().ToArray();
        foreach (var cell in cells[..^1])
        {
            theirs.Send([3, (byte)ShotResult.Miss]);
            await match.Opponent.ReceiveShotAsync(cell, Token);
        }

        theirs.Send([3, (byte)ShotResult.Miss]);
        await Assert.ThrowsAsync<ProtocolException>(() => match.Opponent.ReceiveShotAsync(cells[^1], Token));
    }

    [Theory]
    [InlineData(new byte[] { 2, 10, 0 })] // Off the board.
    [InlineData(new byte[] { 2, 1 })] // Too short.
    [InlineData(new byte[] { 3, 0 })] // An answer when a shot was due.
    [InlineData(new byte[] { })]
    public async Task BrokenMessagesEndTheMatch(byte[] message)
    {
        var (hostChannel, guestChannel) = Connect();
        var (host, guest) = await StartAsync(hostChannel, guestChannel, 1);
        var (waiting, sender) = host.Turn == Side.Opponent ? (host, guestChannel) : (guest, hostChannel);

        sender.Send(message);

        await Assert.ThrowsAsync<ProtocolException>(() => waiting.WaitForOpponentAsync(Token));
    }

    [Fact]
    public async Task DifferentVersionsDoNotPlay()
    {
        var (hostChannel, guestChannel) = Connect();
        guestChannel.Tamper = message => [message[0], RemoteOpponent.Version + 1, .. message[2..]];

        await Assert.ThrowsAsync<ProtocolException>(() => StartAsync(hostChannel, guestChannel, 1));
    }

    private static IEnumerable<Coordinate> AllCells() =>
        from row in Enumerable.Range(0, GameRules.BoardSize)
        from column in Enumerable.Range(0, GameRules.BoardSize)
        select new Coordinate(column, row);
}
