using System.Net;
using System.Net.Sockets;

namespace Battleships.Engine.Tests;

/// <summary>Answers STUN requests on this computer with the sender's address, like a real server.</summary>
internal sealed class FakeStunServer : IDisposable
{
    private readonly UdpClient _socket = new(new IPEndPoint(IPAddress.Loopback, 0));

    public FakeStunServer(int portShift = 0) => _ = AnswerAsync(portShift);

    public (string Host, int Port) Address => ("127.0.0.1", ((IPEndPoint)_socket.Client.LocalEndPoint!).Port);

    public void Dispose() => _socket.Dispose();

    /// <summary>A success response with an attribute to skip, then XOR-MAPPED-ADDRESS.</summary>
    public static byte[] Answer(byte[] request, IPEndPoint sender)
    {
        var port = sender.Port ^ 0x2112;
        var ip = sender.Address.GetAddressBytes();
        return
        [
            1, 1, 0, 20, .. request[4..20],
            0x80, 0x22, 0, 3, (byte)'a', (byte)'b', (byte)'c', 0,
            0, 0x20, 0, 8, 0, 1, (byte)(port >> 8), (byte)port,
            (byte)(ip[0] ^ 0x21), (byte)(ip[1] ^ 0x12), (byte)(ip[2] ^ 0xA4), (byte)(ip[3] ^ 0x42),
        ];
    }

    private async Task AnswerAsync(int portShift)
    {
        try
        {
            while (true)
            {
                var request = await _socket.ReceiveAsync();
                var seen = new IPEndPoint(request.RemoteEndPoint.Address, request.RemoteEndPoint.Port + portShift);
                await _socket.SendAsync(Answer(request.Buffer, seen), request.RemoteEndPoint);
            }
        }
        catch (Exception error) when (error is ObjectDisposedException or SocketException)
        {
        }
    }
}
