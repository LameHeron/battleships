using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;

namespace Battleships.Engine.Networking;

/// <summary>
/// Asks public STUN servers (RFC 8489) which address and port this computer has on the internet, and
/// keeps asking so that the router does not forget the port. Call <see cref="Poll"/> every frame.
/// </summary>
/// <remarks>
/// The answer is about this client's own port. To use it, dispose the client and open the connection
/// on <see cref="LocalPort"/> right away.
/// </remarks>
public sealed class StunClient : IDisposable
{
    /// <summary>Two servers of different owners, to compare what they see.</summary>
    public static IReadOnlyList<(string Host, int Port)> PublicServers { get; } =
        [("stun.cloudflare.com", 3478), ("stun.l.google.com", 19302)];

    private const uint MagicCookie = 0x2112A442;
    private const int HeaderSize = 20;
    private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan KeepAliveInterval = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan SecondOpinionWait = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan GiveUpAfter = TimeSpan.FromSeconds(10);

    private sealed class Server(string host, int port)
    {
        public Task<IPAddress[]> Lookup { get; } = Dns.GetHostAddressesAsync(host, AddressFamily.InterNetwork);
        public int Port { get; } = port;
        public byte[] TransactionId { get; } = RandomNumberGenerator.GetBytes(12);
        public DateTime NextRequest { get; set; }
        public IPEndPoint? Answer { get; set; }
    }

    private readonly Socket _socket = new(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
    private readonly Server[] _servers;
    private readonly DateTime _started = DateTime.UtcNow;

    /// <param name="localPort">A port used before, to keep the same public address if possible.</param>
    public StunClient(IReadOnlyList<(string Host, int Port)> servers, int localPort = 0)
    {
        _socket.Blocking = false;
        try
        {
            _socket.Bind(new IPEndPoint(IPAddress.Any, localPort));
        }
        catch (SocketException) when (localPort != 0)
        {
            _socket.Bind(new IPEndPoint(IPAddress.Any, 0));
        }

        LocalPort = ((IPEndPoint)_socket.LocalEndPoint!).Port;
        _servers = [.. servers.Select(server => new Server(server.Host, server.Port))];
    }

    public int LocalPort { get; }

    /// <summary>Null until the servers have answered.</summary>
    public IPEndPoint? PublicAddress
    {
        get
        {
            var isSettled = _servers.All(server => server.Answer is not null)
                || DateTime.UtcNow - _started > SecondOpinionWait;
            return isSettled ? _servers.FirstOrDefault(server => server.Answer is not null)?.Answer : null;
        }
    }

    public bool HasFailed => PublicAddress is null && DateTime.UtcNow - _started > GiveUpAfter;

    /// <summary>
    /// True when the router shows a different port to each server. The other player would then see
    /// yet another one, so a direct connection is unlikely.
    /// </summary>
    public bool PortChanges => _servers.Select(server => server.Answer).OfType<IPEndPoint>().Distinct().Count() > 1;

    public void Poll()
    {
        var now = DateTime.UtcNow;
        foreach (var server in _servers)
        {
            if (now < server.NextRequest || !server.Lookup.IsCompletedSuccessfully || server.Lookup.Result.Length == 0)
                continue;
            server.NextRequest = now + (server.Answer is null ? RetryInterval : KeepAliveInterval);
            Send(server);
        }

        Span<byte> buffer = stackalloc byte[1500];
        while (true)
        {
            EndPoint sender = new IPEndPoint(IPAddress.Any, 0);
            int length;
            try
            {
                length = _socket.ReceiveFrom(buffer, ref sender);
            }
            catch (SocketException error)
            {
                if (error.SocketErrorCode == SocketError.WouldBlock)
                    return;
                continue; // An earlier request was refused, or the packet was too long.
            }

            foreach (var server in _servers)
                if (ReadAnswer(buffer[..length], server.TransactionId) is { } answer)
                    server.Answer = answer;
        }
    }

    public void Dispose() => _socket.Dispose();

    private void Send(Server server)
    {
        Span<byte> request = stackalloc byte[HeaderSize];
        request.Clear();
        request[1] = 1; // Binding request, no attributes.
        BinaryPrimitives.WriteUInt32BigEndian(request[4..], MagicCookie);
        server.TransactionId.CopyTo(request[8..]);
        try
        {
            _socket.SendTo(request, new IPEndPoint(server.Lookup.Result[0], server.Port));
        }
        catch (SocketException)
        {
            // No network right now. The next request may get through.
        }
    }

    /// <summary>Reads the address from a success response, or returns null for anything else.</summary>
    internal static IPEndPoint? ReadAnswer(ReadOnlySpan<byte> packet, ReadOnlySpan<byte> transactionId)
    {
        const int success = 0x0101;
        const int xorMappedAddress = 0x0020;

        if (packet.Length < HeaderSize
            || BinaryPrimitives.ReadUInt16BigEndian(packet) != success
            || BinaryPrimitives.ReadUInt32BigEndian(packet[4..]) != MagicCookie
            || !packet[8..HeaderSize].SequenceEqual(transactionId))
            return null;

        var rest = packet[HeaderSize..];
        while (rest.Length >= 4)
        {
            var type = BinaryPrimitives.ReadUInt16BigEndian(rest);
            var length = BinaryPrimitives.ReadUInt16BigEndian(rest[2..]);
            var paddedLength = (length + 3) & ~3;
            if (rest.Length < 4 + length)
                return null;

            var value = rest.Slice(4, length);
            if (type == xorMappedAddress && length == 8 && value[1] == 1)
            {
                var port = BinaryPrimitives.ReadUInt16BigEndian(value[2..]) ^ (MagicCookie >> 16);
                var address = new byte[4];
                BinaryPrimitives.WriteUInt32BigEndian(
                    address, BinaryPrimitives.ReadUInt32BigEndian(value[4..]) ^ MagicCookie);
                return new IPEndPoint(new IPAddress(address), (int)port);
            }

            rest = rest[Math.Min(4 + paddedLength, rest.Length)..];
        }

        return null;
    }
}
