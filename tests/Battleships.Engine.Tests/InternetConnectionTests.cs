using System.Net;
using Battleships.Engine.Networking;
using Xunit;

namespace Battleships.Engine.Tests;

public class InternetConnectionTests
{
    private static void Wait(Func<bool> isDone, params Action[] polls)
    {
        var end = DateTime.UtcNow.AddSeconds(15);
        while (!isDone())
        {
            Assert.True(DateTime.UtcNow < end, "Timed out");
            foreach (var poll in polls)
                poll();
            Thread.Sleep(5);
        }
    }

    [Fact]
    public void LearnsItsPublicAddress()
    {
        using var first = new FakeStunServer();
        using var second = new FakeStunServer();
        using var client = new StunClient([first.Address, second.Address]);

        Wait(() => client.PublicAddress is not null, client.Poll);

        Assert.Equal(new IPEndPoint(IPAddress.Loopback, client.LocalPort), client.PublicAddress);
        Assert.False(client.PortChanges);
    }

    [Fact]
    public void NoticesARouterThatChangesPorts()
    {
        using var first = new FakeStunServer();
        using var second = new FakeStunServer(portShift: 1);
        using var client = new StunClient([first.Address, second.Address]);

        Wait(() => client.PublicAddress is not null, client.Poll);

        Assert.True(client.PortChanges);
    }

    [Fact]
    public void OneServerIsEnough()
    {
        using var server = new FakeStunServer();
        using var client = new StunClient([("127.0.0.1", 9), server.Address]);

        Wait(() => client.PublicAddress is not null, client.Poll);

        Assert.False(client.HasFailed);
    }

    [Fact]
    public void IgnoresBrokenAnswers()
    {
        var id = new byte[12];
        var request = new byte[20];
        new byte[] { 0x21, 0x12, 0xA4, 0x42 }.CopyTo(request, 4);
        var good = FakeStunServer.Answer(request, new IPEndPoint(IPAddress.Loopback, 5));
        Assert.NotNull(StunClient.ReadAnswer(good, id));

        for (var length = 0; length < good.Length; length++)
            Assert.Null(StunClient.ReadAnswer(good.AsSpan(0, length), id));
        Assert.Null(StunClient.ReadAnswer(good, [1, .. id[1..]]));

        var random = new Random(1);
        for (var i = 0; i < 10_000; i++)
        {
            var broken = good.ToArray();
            broken[random.Next(20, broken.Length)] = (byte)random.Next(256);
            StunClient.ReadAnswer(broken, id); // Must not throw.
        }
    }

    [Fact]
    public async Task ConnectsOnThePortsThatStunSawAndDeliversMessages()
    {
        using var server = new FakeStunServer();
        var stunA = new StunClient([server.Address]);
        var stunB = new StunClient([server.Address]);
        Wait(() => stunA.PublicAddress is not null && stunB.PublicAddress is not null, stunA.Poll, stunB.Poll);
        var (addressA, addressB) = (stunA.PublicAddress!, stunB.PublicAddress!);
        stunA.Dispose();
        stunB.Dispose();

        // The guest starts well before the host, as when one player enters the code later.
        using var guest = PeerConnection.OverInternet(stunB.LocalPort, addressA, isHost: false);
        var hostStart = DateTime.UtcNow.AddSeconds(1);
        Wait(() => DateTime.UtcNow > hostStart, guest.Poll);
        Assert.Equal(PeerState.Connecting, guest.State);

        using var host = PeerConnection.OverInternet(stunA.LocalPort, addressB, isHost: true);
        Wait(() => host.State == PeerState.Connected && guest.State == PeerState.Connected, host.Poll, guest.Poll);

        host.Send([1, 2, 3]);
        guest.Send([4]);
        var token = TestContext.Current.CancellationToken;
        var (atGuest, atHost) = (guest.ReceiveAsync(token), host.ReceiveAsync(token));
        Wait(() => atGuest.IsCompleted && atHost.IsCompleted, host.Poll, guest.Poll);
        Assert.Equal([1, 2, 3], await atGuest);
        Assert.Equal([4], await atHost);

        guest.Dispose();
        Wait(() => host.State == PeerState.Closed, host.Poll);
    }

    [Fact]
    public void DoesNotAcceptAStranger()
    {
        // The host expects a friend at another address, so a connection from this computer is a stranger.
        using var host = PeerConnection.OverInternet(47901, new IPEndPoint(IPAddress.Parse("192.0.2.1"u8), 9), isHost: true);
        using var stranger = PeerConnection.OverInternet(47902, new IPEndPoint(IPAddress.Loopback, 47901), isHost: false);

        Wait(() => stranger.State == PeerState.Closed, host.Poll, stranger.Poll);

        Assert.Equal(PeerState.Connecting, host.State);
    }
}
