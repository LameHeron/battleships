using System.Net;
using Battleships.Core;
using Battleships.Engine.Networking;
using Battleships.Engine.Platform;
using Battleships.Game.Presentation;
using Battleships.Game.Ui;

namespace Battleships.Game.Scenes;

/// <summary>
/// Connects two players over the internet without a game server. Each sends the other a code with
/// their address, and once both have entered it, the games reach out to each other.
/// </summary>
public sealed class InternetScene : IScene, IDisposable
{
    private const float SecondsBeforeHint = 20;

    private readonly PlayerBoard _board;
    private readonly Random _random;
    private readonly IReadOnlyList<(string Host, int Port)> _servers;
    private readonly byte[] _entered = new byte[64];

    // First the STUN client holds the port, then the connection does. Never both.
    private StunClient? _stun;
    private PeerConnection? _peer;
    private MatchStart? _start;

    private string? _ownCode;
    private string? _problem;
    private float _connectingSeconds;
    private bool _isSameNetwork; // Many routers do not connect two of their own computers this way.

    public InternetScene(PlayerBoard board, Random random, IReadOnlyList<(string Host, int Port)>? servers = null)
    {
        (_board, _random, _servers) = (board, random, servers ?? StunClient.PublicServers);
        _stun = new StunClient(_servers);
    }

    public IReadOnlyList<Side> VisibleSides { get; } = [Side.Player];

    public void Update(FrameInput input, SeaView view, float seconds)
    {
        if (_stun is not null)
        {
            _stun.Poll();
            if (_stun.PublicAddress is { } address)
            {
                var code = InviteCode.Create(address, RemoteOpponent.Version);
                if (_ownCode is not null && _ownCode != code)
                    _problem = "Your code has changed. Send the new one";
                _ownCode = code;
            }
        }

        if (_start is null)
            return;
        _start.Update();
        _connectingSeconds += seconds;
        if (_start.Problem is { } problem)
            StopConnecting(problem);
    }

    public void Draw(SeaView view)
    {
        view.DrawBoard(Side.Player);
        foreach (var ship in _board.Ships)
            view.DrawShip(Side.Player, ship);
    }

    public IScene DrawUi(SeaView view)
    {
        if (_start?.TryBegin() is { } battle)
        {
            _peer = null;
            return battle;
        }

        view.DrawLabels(Side.Player);
        Hud.Title("Play over the internet", Status());

        var isConnecting = _peer is not null;
        if (!isConnecting && _ownCode is not null)
            DrawCodes(_ownCode);

        IScene next = this;
        if (Hud.BeginButtons())
        {
            if (isConnecting)
            {
                if (Hud.Button("Cancel"))
                    StopConnecting(null);
            }
            else if (_ownCode is null && _stun!.HasFailed)
            {
                if (Hud.Button("Try again"))
                    Restart();
            }
            else if (Hud.Button("Connect", enabled: _ownCode is not null && FriendAddress() is not null))
                Connect(FriendAddress()!);

            if (Hud.Button("Back"))
                next = new PlacementScene(_random, _board);
        }

        Hud.EndButtons();
        return next;
    }

    public void Dispose()
    {
        _stun?.Dispose();
        _peer?.Dispose();
    }

    private string Status() =>
        _peer is not null
            ? _isSameNetwork ? "You seem to be on the same network. If this does not connect, use Local network"
            : _connectingSeconds < SecondsBeforeHint
                ? "Connecting. Your friend has to enter your code too"
                : "Still trying. Some routers do not allow direct connections"
            : _ownCode is not null && Hud.TextOf(_entered).Length > 0 && FriendAddress() is null
                ? "Check your friend's code: it is incomplete or has a typo"
            : _problem is not null ? _problem
            : _ownCode is null
                ? _stun!.HasFailed ? "Could not find your internet address" : "Finding your internet address"
            : _stun!.PortChanges ? "Your router or VPN may not allow a direct connection"
            : "Send your code to your friend, and enter theirs";

    private void DrawCodes(string ownCode)
    {
        if (Hud.BeginList("Your code"))
        {
            Hud.Code(ownCode);
            if (Hud.RowButton("Copy"))
                Hud.CopyText(ownCode);

            Hud.Text("Your friend's code");
            Hud.TextField("FriendCode", _entered);
            if (Hud.RowButton("Paste"))
                Hud.PasteText(_entered);

            Hud.Note("A code contains your internet address. Send it only to the person you play with.");
        }

        Hud.EndList();
    }

    private IPEndPoint? FriendAddress() =>
        InviteCode.TryParse(Hud.TextOf(_entered), RemoteOpponent.Version, out var address)
        && InviteCode.Create(address, RemoteOpponent.Version) != _ownCode
            ? address
            : null;

    private void Connect(IPEndPoint friend)
    {
        // Both games know both codes, so they agree on who is the host without asking each other.
        var friendCode = InviteCode.Create(friend, RemoteOpponent.Version);
        var isHost = string.CompareOrdinal(_ownCode, friendCode) > 0;

        _isSameNetwork = friend.Address.Equals(_stun!.PublicAddress?.Address);

        var port = _stun.LocalPort;
        _stun.Dispose();
        _stun = null;
        _problem = null;
        _connectingSeconds = 0;
        try
        {
            _peer = PeerConnection.OverInternet(port, friend, isHost);
            _start = new MatchStart(_peer, _board, _random);
        }
        catch (InvalidOperationException error)
        {
            _problem = error.Message;
            _stun = new StunClient(_servers, port);
        }
    }

    private void StopConnecting(string? problem)
    {
        var port = _peer!.LocalPort;
        _peer.Dispose();
        (_peer, _start, _problem) = (null, null, problem);
        _stun = new StunClient(_servers, port);
    }

    private void Restart()
    {
        _stun?.Dispose();
        _stun = new StunClient(_servers);
    }
}
