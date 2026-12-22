using Battleships.Core;
using Battleships.Engine.Networking;

namespace Battleships.Game.Scenes;

/// <summary>Turns a network connection into a match, once both players are there.</summary>
internal sealed class MatchStart(PeerConnection peer, PlayerBoard board, Random random)
{
    private Task<BattleMatch>? _match;

    public string? Problem =>
        _match is not { IsCompleted: true, IsCompletedSuccessfully: false } ? null
        : _match.Exception?.InnerException is ProtocolException error ? error.Message
        : "The other player left";

    public void Update()
    {
        peer.Poll();
        if (peer.State == PeerState.Connected)
            _match ??= RemoteOpponent.StartMatchAsync(new PeerChannel(peer), board, peer.IsHost, random);
    }

    /// <summary>The battle when it is ready. It takes over the connection.</summary>
    public BattleScene? TryBegin() =>
        _match is { IsCompletedSuccessfully: true } ? new BattleScene(_match.Result, random, peer) : null;
}
