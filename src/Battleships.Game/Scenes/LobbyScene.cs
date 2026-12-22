using Battleships.Core;
using Battleships.Engine.Networking;
using Battleships.Engine.Platform;
using Battleships.Game.Presentation;
using Battleships.Game.Ui;

namespace Battleships.Game.Scenes;

/// <summary>Finds another player on the local network: one creates a game, the other joins it.</summary>
public sealed class LobbyScene : IScene, IDisposable
{
    // Different versions of the game do not see each other.
    private static readonly string GameId = $"battleships-{RemoteOpponent.Version}";

    private readonly PlayerBoard _board;
    private readonly Random _random;

    // Null when the network is not available, and after the battle has taken the connection over.
    private LocalPeer? _peer;
    private Task<BattleMatch>? _starting;
    private string? _problem;

    public LobbyScene(PlayerBoard board, Random random)
    {
        (_board, _random) = (board, random);
        Open(() => LocalPeer.Search(GameId));
    }

    public IReadOnlyList<Side> VisibleSides { get; } = [Side.Player];

    public void Update(FrameInput input, SeaView view, float seconds)
    {
        if (_peer is null)
            return;
        _peer.Poll();

        if (_peer.JoinFailed)
            _problem = "Could not join that game";
        if (_peer.State == PeerState.Connected)
            _starting ??= RemoteOpponent.StartMatchAsync(new PeerChannel(_peer), _board, _peer.IsHost, _random);

        // The match may be ready even if the other player has left since: the battle reports that.
        if (_starting is { IsCompleted: true, IsCompletedSuccessfully: false })
        {
            _problem = _starting.Exception?.InnerException is ProtocolException error
                ? error.Message
                : "The other player left";
            Open(() => LocalPeer.Search(GameId));
        }
    }

    public void Draw(SeaView view)
    {
        view.DrawBoard(Side.Player);
        foreach (var ship in _board.Ships)
            view.DrawShip(Side.Player, ship);
    }

    public IScene DrawUi(SeaView view)
    {
        if (_starting is { IsCompletedSuccessfully: true })
        {
            var battle = new BattleScene(_starting.Result, _random, _peer);
            _peer = null;
            return battle;
        }

        view.DrawLabels(Side.Player);
        var state = _peer?.State;
        Hud.Title("Local network", state switch
        {
            null => _problem ?? "The network is not available",
            PeerState.Hosting => $"Your game is called {_peer!.Name}. Waiting for a player to join",
            PeerState.Searching => _problem ?? "Join a game, or create one and wait for the other player",
            _ => "Connecting",
        });

        if (state == PeerState.Searching)
            DrawGames(_peer!);

        IScene next = this;
        if (Hud.BeginButtons())
        {
            if (state is null or PeerState.Searching && Hud.Button("Create a game"))
            {
                _problem = null;
                Open(() => LocalPeer.Host(GameId, Environment.MachineName));
            }

            if (state is not (null or PeerState.Searching) && Hud.Button("Cancel"))
            {
                _problem = null;
                Open(() => LocalPeer.Search(GameId));
            }

            if (Hud.Button("Back"))
                next = new PlacementScene(_random, _board);
        }

        Hud.EndButtons();
        return next;
    }

    public void Dispose() => _peer?.Dispose();

    private void DrawGames(LocalPeer peer)
    {
        if (Hud.BeginList(peer.Games.Count == 0 ? "Looking for games..." : "Games on this network"))
            foreach (var game in peer.Games)
                if (Hud.ListButton(game.Name, game.Id))
                {
                    _problem = null;
                    peer.Join(game);
                    break;
                }

        Hud.EndList();
    }

    private void Open(Func<LocalPeer> open)
    {
        _peer?.Dispose();
        _peer = null;
        _starting = null;
        try
        {
            _peer = open();
        }
        catch (InvalidOperationException error)
        {
            _problem = error.Message;
        }
    }
}
