namespace Battleships.Core;

/// <summary>
/// A person playing on another computer. Nothing they send is trusted: a message that breaks the
/// rules ends the match with a <see cref="ProtocolException"/>.
/// </summary>
/// <remarks>
/// Each message is one type byte and its data. Both sides send Start, then the side whose turn it is
/// sends Shot and gets Result. After the match both send Reveal.
/// </remarks>
public sealed class RemoteOpponent : IOpponent
{
    /// <summary>Raise this when the messages change, so that different versions do not play together.</summary>
    public const byte Version = 1;

    private const int HashSize = 32;

    private enum MessageType : byte
    {
        Start = 1,
        Shot,
        Result,
        Reveal,
    }

    private readonly IMessageChannel _channel;
    private readonly FleetSecret _ownSecret;
    private readonly byte[] _theirHash;

    // Their answers so far, to catch impossible ones at once and check the rest after the match.
    private readonly TargetBoard _answers = new();
    private readonly List<(Coordinate Target, ShotResult Result)> _answerOrder = [];
    private readonly HashSet<Coordinate> _theirShots = [];

    private RemoteOpponent(IMessageChannel channel, FleetSecret ownSecret, byte[] theirHash) =>
        (_channel, _ownSecret, _theirHash) = (channel, ownSecret, theirHash);

    /// <summary>
    /// Waits until both players are ready and starts the match. Exactly one side is the host, and
    /// its choice of who shoots first counts.
    /// </summary>
    public static async Task<BattleMatch> StartMatchAsync(
        IMessageChannel channel, PlayerBoard board, bool isHost, Random random,
        CancellationToken cancellationToken = default
    )
    {
        var secret = FleetSecret.Create(board);
        var hostShootsFirst = random.Next(2) == 0;
        channel.Send([(byte)MessageType.Start, Version, hostShootsFirst ? (byte)1 : (byte)0, .. secret.Hash()]);

        var start = await ReceiveAsync(channel, MessageType.Start, 2 + HashSize, cancellationToken);
        if (start[0] != Version)
            throw new ProtocolException("The other player has a different version of the game");
        if (!isHost)
            hostShootsFirst = start[1] == 1;

        var opponent = new RemoteOpponent(channel, secret, start[2..]);
        return new BattleMatch(board, opponent, hostShootsFirst == isHost ? Side.Player : Side.Opponent);
    }

    public async Task<ShotResult> ReceiveShotAsync(Coordinate target, CancellationToken cancellationToken)
    {
        _channel.Send([(byte)MessageType.Shot, (byte)target.Column, (byte)target.Row]);
        var data = await ReceiveAsync(_channel, MessageType.Result, 1, cancellationToken);
        var result = (ShotResult)data[0];
        if (!Enum.IsDefined(result))
            throw new ProtocolException("The opponent sent an unknown answer");

        try
        {
            _answers.Record(target, result);
        }
        catch (InvalidOperationException error)
        {
            throw new ProtocolException("The opponent's answers contradict each other", error);
        }

        if (!_answers.IsDefeated && !HasUnknownCell(_answers))
            throw new ProtocolException("The opponent hid a hit: no cell is left, but not every ship is sunk");
        _answerOrder.Add((target, result));
        return result;
    }

    public async Task<Coordinate> ChooseShotAsync(CancellationToken cancellationToken)
    {
        var data = await ReceiveAsync(_channel, MessageType.Shot, 2, cancellationToken);
        var target = new Coordinate(data[0], data[1]);
        if (!target.IsInside(GameRules.BoardSize) || !_theirShots.Add(target))
            throw new ProtocolException("The opponent made an impossible shot");
        return target;
    }

    public Task ReportShotAsync(Coordinate target, ShotResult result, CancellationToken cancellationToken)
    {
        _channel.Send([(byte)MessageType.Result, (byte)result]);
        return Task.CompletedTask;
    }

    public async Task<PlayerBoard> RevealAsync(CancellationToken cancellationToken)
    {
        _channel.Send([(byte)MessageType.Reveal, .. _ownSecret.Bytes]);
        var data = await ReceiveAsync(_channel, MessageType.Reveal, FleetSecret.Size, cancellationToken);

        var board = FleetSecret.Open(data, _theirHash);
        foreach (var (target, result) in _answerOrder)
            if (board.ReceiveShot(target) != result)
                throw new ProtocolException("The opponent lied about a shot");
        return board;
    }

    private static bool HasUnknownCell(TargetBoard board) =>
        Enumerable.Range(0, GameRules.BoardSize * GameRules.BoardSize).Any(i =>
            board.CanShoot(new Coordinate(i % GameRules.BoardSize, i / GameRules.BoardSize)));

    private static async Task<byte[]> ReceiveAsync(
        IMessageChannel channel, MessageType type, int size, CancellationToken cancellationToken
    )
    {
        var message = await channel.ReceiveAsync(cancellationToken);
        if (message.Length != size + 1 || message[0] != (byte)type)
            throw new ProtocolException($"Expected {type}, but the opponent sent something else");
        return message[1..];
    }
}
