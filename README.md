# Battleships

[![Play on LaunchPlay](https://raw.githubusercontent.com/criticmind/launchplay/main/docs/badges/play.svg)](https://criticmind.ai/launchplay/open/?url=LameHeron/battleships/launchplay)
[![Install LaunchPlay](https://raw.githubusercontent.com/criticmind/launchplay/main/docs/badges/install.svg)](https://github.com/criticmind/launchplay/releases/latest)

A free 3D Battleships game for desktop, built with C# and the
[BRUTAL](https://github.com/ahwootech/BRUTAL) framework. Play against the computer, or against
another person over a direct connection with no game server.

## Run

Requires the .NET 10 SDK, a Vulkan 1.3 GPU and [Git LFS](https://git-lfs.com). On macOS (Apple
silicon) also install the Vulkan libraries:

```sh
brew install vulkan-loader molten-vk git-lfs
```

```sh
dotnet run --project src/Battleships.Game
dotnet test
```

Left click picks up, places and shoots. Right click or R turns a ship you are placing. Escape
closes the game.

## Package

`tools/package.sh` builds the downloads for Windows, macOS and Linux into `dist/`. It runs on a Mac with
Apple silicon. The macOS app includes MoltenVK, so players do not need Homebrew. The version is in
`Directory.Build.props`. After changing `assets/source/app-icon/icon.svg`, run `tools/make-icons.sh`
(needs `brew install librsvg`).

`launchplay/` describes the game for the [LaunchPlay](https://github.com/criticmind/launchplay) launcher.

## Structure

| Path | What goes there |
| --- | --- |
| `assets/source` | Editable originals (`.blend`, `.psd`). Not shipped. |
| `assets/content` | Files the game loads. The build copies them to `assets/` next to the game. |
| `src/Battleships.Core` | Rules, computer player, network messages. No BRUTAL, graphics or sockets. |
| `src/Battleships.Engine` | Our layer over BRUTAL: window, rendering, asset loading, audio, network connection. |
| `src/Battleships.Game` | The application: scenes, 3D presentation, UI. Connects Core and Engine. |
| `tests` | Automated tests. |
| `tools` | Scripts that make the icons and the downloads. |

Core and Engine do not reference each other. The match talks to `IOpponent`, which the computer
player and the remote player both implement.

## Network play

- On a local network one player creates a game and the other joins it from the list. Other computers
  on the network see the game under the computer's name.
- `Core/Protocol` holds the messages, `Engine/Networking` holds the RakNet connection. A host uses
  the first free UDP port from 47820 to 47823. The system may ask to allow local network access or
  incoming connections; the game cannot be found without it.
- Before the match the players swap a hash of their fleet, and after it the fleet itself, so a
  player who moved ships or lied about a shot is found out.
- Over the internet there is no game server either. Each game asks two public STUN servers
  (Cloudflare and Google) for its own public address and shows it as an invite code. The players send
  each other their codes, for example in a chat, and both enter them. Then both games send packets to
  each other, which makes the routers let the connection through.
- This cannot get through every router: it fails when a router uses a new port for each address, as
  some mobile networks and VPNs do. Two computers behind the same router should use the local network.
- An invite code contains the player's internet address and is not encrypted.
- To find games on a local network, broadcast to each network interface's own broadcast address.
  `255.255.255.255` fails on macOS when a VPN is the default route.

## Licence

The [MIT licence with attribution](LICENSE): do what you like with the code, but products that use it
must credit the original author where their users can see it.

BRUTAL has its own licence. The game must show its logo before gameplay, include its copyright notice in
the credits, and ship `NOTICE.txt`. The original logos are in `assets/source/branding`.
