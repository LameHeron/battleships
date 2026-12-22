using Battleships.Core;
using Battleships.Engine.Networking;

namespace Battleships.Game.Scenes;

/// <summary>Carries the match's messages over a network connection.</summary>
internal sealed class PeerChannel(PeerConnection peer) : IMessageChannel
{
    public void Send(byte[] message) => peer.Send(message);

    public Task<byte[]> ReceiveAsync(CancellationToken cancellationToken) => peer.ReceiveAsync(cancellationToken);
}
