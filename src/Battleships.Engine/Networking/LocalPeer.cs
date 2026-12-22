using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using Brutal.RakNetApi;

namespace Battleships.Engine.Networking;

public enum PeerState
{
    /// <summary>Looking for games on the local network.</summary>
    Searching,

    /// <summary>Waiting for a player to join.</summary>
    Hosting,
    Connecting,
    Connected,

    /// <summary>The other player left or the connection was lost. A closed peer stays closed.</summary>
    Closed,
}

/// <summary>A game that another computer on the local network offers.</summary>
/// <param name="Id">Random, and different for each copy of the game that hosts.</param>
public sealed record FoundGame(string Name, ulong Id, string Address, ushort Port);

/// <summary>
/// One direct connection between two computers on a local network, without a server. Nothing happens
/// on its own: call <see cref="Poll"/> every frame. Tasks from <see cref="ReceiveAsync"/> complete
/// inside Poll, so the code that awaits them stays on the game's thread.
/// </summary>
public sealed class LocalPeer : IDisposable
{
    // Several ports, so that two copies of the game on one computer can both host.
    private const ushort FirstPort = 47820;
    private const int PortCount = 4;
    private const int MaxNameLength = 24;
    private const int MaxMessageLength = 1024;
    private const int MaxWaitingMessages = 32;
    private static readonly TimeSpan SearchInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan ForgetAfter = TimeSpan.FromSeconds(4);

    private readonly RakPeerInstance _raknet = RakNetLibrary.CreateInstance();
    private readonly byte[] _signature;
    private readonly Dictionary<ulong, (FoundGame Game, DateTime Seen)> _games = [];
    private readonly Queue<byte[]> _inbox = [];
    private TaskCompletionSource<byte[]>? _receiver;
    private SystemAddress _other;
    private DateTime _nextSearch;

    private LocalPeer(string gameId) => _signature = Encoding.ASCII.GetBytes(gameId + "|");

    /// <summary>What other players see in their list.</summary>
    public string Name { get; private init; } = "";

    public PeerState State { get; private set; }
    public bool IsHost { get; private init; }

    /// <summary>True after a game that was found could not be joined.</summary>
    public bool JoinFailed { get; private set; }

    public IReadOnlyList<FoundGame> Games => [.. _games.Values.Select(entry => entry.Game).OrderBy(game => game.Name).ThenBy(game => game.Id)];

    /// <param name="gameId">Only peers with the same id see each other. Include the protocol version.</param>
    /// <param name="name">What other players see in their list.</param>
    public static LocalPeer Host(string gameId, string name)
    {
        var peer = new LocalPeer(gameId) { IsHost = true, State = PeerState.Hosting, Name = CleanName(name) };
        for (var port = FirstPort; port < FirstPort + PortCount; port++)
        {
            if (!peer.TryStart(port))
                continue;
            peer._raknet.SetMaximumIncomingConnections(1);
            peer._raknet.SetOfflinePingResponse([.. peer._signature, .. Encoding.ASCII.GetBytes(peer.Name)]);
            return peer;
        }

        peer.Dispose();
        throw new InvalidOperationException("All network ports of the game are in use");
    }

    public static LocalPeer Search(string gameId)
    {
        var peer = new LocalPeer(gameId) { State = PeerState.Searching };
        if (peer.TryStart(0))
            return peer;
        peer.Dispose();
        throw new InvalidOperationException("The network is not available");
    }

    public void Join(FoundGame game)
    {
        if (State != PeerState.Searching)
            throw new InvalidOperationException($"Cannot join while {State}");
        unsafe
        {
            var result = _raknet.Connect(Encoding.ASCII.GetBytes(game.Address + '\0'), game.Port, default, null);
            JoinFailed = result != ConnectionAttemptResult.ConnectionAttemptStarted;
        }

        if (!JoinFailed)
            State = PeerState.Connecting;
    }

    public void Send(byte[] message)
    {
        // A message to a player who just left is lost, and State tells the game that they left.
        if (State == PeerState.Connected)
            _raknet.Send(
                [(byte)DefaultMessageIDTypes.UserPacketEnum, .. message],
                PacketPriority.HighPriority, PacketReliability.ReliableOrdered, 0, new AddressOrGUID(_other), false);
    }

    public Task<byte[]> ReceiveAsync(CancellationToken cancellationToken)
    {
        if (_inbox.TryDequeue(out var message))
            return Task.FromResult(message);
        if (State == PeerState.Closed)
            return Task.FromCanceled<byte[]>(new CancellationToken(canceled: true));
        if (_receiver is not null)
            throw new InvalidOperationException("Something is already waiting for a message");

        _receiver = new TaskCompletionSource<byte[]>();
        return _receiver.Task.WaitAsync(cancellationToken);
    }

    public unsafe void Poll()
    {
        if (State == PeerState.Closed)
            return;
        if (State == PeerState.Searching)
            SearchAgain();

        for (var packet = _raknet.Receive(); packet != null; packet = _raknet.Receive())
        {
            var data = new ReadOnlySpan<byte>(packet->Data, (int)packet->Length).ToArray();
            var sender = packet->SystemAddress;
            var id = packet->Guid.G;
            _raknet.DeallocatePacket(packet);
            if (data.Length > 0)
                Handle((DefaultMessageIDTypes)data[0], data, sender, id);
            if (State == PeerState.Closed)
                return;
        }
    }

    public void Dispose()
    {
        if (_raknet.IsActive())
            _raknet.Shutdown(300);
        Close();
        _raknet.Dispose();
    }

    private void Handle(DefaultMessageIDTypes type, byte[] data, SystemAddress sender, ulong id)
    {
        switch (type)
        {
            case DefaultMessageIDTypes.UnconnectedPong when State == PeerState.Searching:
                RememberGame(data, sender, id);
                break;
            case DefaultMessageIDTypes.NewIncomingConnection when State == PeerState.Hosting:
            case DefaultMessageIDTypes.ConnectionRequestAccepted when State == PeerState.Connecting:
                _other = sender;
                State = PeerState.Connected;
                _raknet.SetOfflinePingResponse([]); // Leave other players' lists.
                break;
            case DefaultMessageIDTypes.ConnectionAttemptFailed when State == PeerState.Connecting:
            case DefaultMessageIDTypes.NoFreeIncomingConnections when State == PeerState.Connecting:
                JoinFailed = true;
                _games.Clear();
                State = PeerState.Searching;
                break;
            case DefaultMessageIDTypes.DisconnectionNotification when State == PeerState.Connected:
            case DefaultMessageIDTypes.ConnectionLost when State == PeerState.Connected:
                Close();
                break;
            case DefaultMessageIDTypes.UserPacketEnum
                when State == PeerState.Connected && data.Length <= MaxMessageLength:
                Deliver(data[1..]);
                break;
        }
    }

    private void Deliver(byte[] message)
    {
        if (_receiver is not { } receiver)
        {
            // Nobody who plays by the rules gets this far ahead.
            if (_inbox.Count == MaxWaitingMessages)
                Close();
            else
                _inbox.Enqueue(message);
            return;
        }

        // Clear it first: the code that waited may ask for the next message right away.
        _receiver = null;
        receiver.TrySetResult(message);
    }

    private void Close()
    {
        State = PeerState.Closed;
        var receiver = _receiver;
        _receiver = null;
        receiver?.TrySetCanceled();
    }

    private bool TryStart(int port)
    {
        var socket = new SocketDescriptor((ushort)port);
        return _raknet.Startup(1, new Span<SocketDescriptor>(ref socket)) == StartupResult.RaknetStarted;
    }

    private void SearchAgain()
    {
        var now = DateTime.UtcNow;
        if (now < _nextSearch)
            return;
        _nextSearch = now + SearchInterval;

        foreach (var (id, entry) in _games)
            if (now - entry.Seen > ForgetAfter)
                _games.Remove(id);

        foreach (var address in BroadcastAddresses())
            for (var port = FirstPort; port < FirstPort + PortCount; port++)
                _raknet.Ping(Encoding.ASCII.GetBytes(address + "\0"), port, true);
    }

    private void RememberGame(byte[] pong, SystemAddress sender, ulong id)
    {
        // One byte of type and four of time come before the host's own data.
        var data = pong.AsSpan(Math.Min(5, pong.Length));
        if (!data.StartsWith(_signature))
            return;

        var name = CleanName(Encoding.ASCII.GetString(data[_signature.Length..]));
        var address = sender.ToString(includePort: true).Split(':');
        // A game may answer on several addresses. The id keeps it in the list once.
        _games[id] = (new FoundGame(name, id, address[0], ushort.Parse(address[1])), DateTime.UtcNow);
    }

    /// <summary>
    /// The broadcast address of each network. The general address 255.255.255.255 is not enough: on
    /// macOS it fails when a VPN is the default route.
    /// </summary>
    private static IEnumerable<IPAddress> BroadcastAddresses()
    {
        yield return IPAddress.Loopback;
        foreach (var network in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (network.OperationalStatus != OperationalStatus.Up
                || network.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
                continue;

            foreach (var unicast in network.GetIPProperties().UnicastAddresses)
            {
                if (unicast.Address.AddressFamily != AddressFamily.InterNetwork || unicast.PrefixLength > 30)
                    continue;
                var address = unicast.Address.GetAddressBytes();
                var mask = unicast.IPv4Mask.GetAddressBytes();
                yield return new IPAddress([.. address.Zip(mask, (a, m) => (byte)(a | ~m))]);
            }
        }
    }

    /// <summary>Names come from other computers, so keep only short, printable text.</summary>
    private static string CleanName(string name)
    {
        var clean = new string([.. name.Where(c => c is >= ' ' and <= '~' and not '#' and not '%').Take(MaxNameLength)]);
        return string.IsNullOrWhiteSpace(clean) ? "Player" : clean.Trim();
    }
}
