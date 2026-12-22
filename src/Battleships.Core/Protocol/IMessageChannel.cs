namespace Battleships.Core;

/// <summary>A connection that delivers whole messages in order.</summary>
public interface IMessageChannel
{
    void Send(byte[] message);

    Task<byte[]> ReceiveAsync(CancellationToken cancellationToken);
}
