# Homestead 0.3.1

A client-side Valheim mod for crafting, hammer building and manually supplying stations from nearby chests. Supply starts **off** each session. Nothing runs production for you.

## Install on Windows

1. Close Valheim. Back up your character and world before testing.
2. Install [BepInExPack Valheim 5.4.2360](https://thunderstore.io/c/valheim/p/denikson/BepInExPack_Valheim/) following its manual instructions.
3. Extract the release ZIP into `Valheim/BepInEx/plugins/`. Check that `Homestead/Homestead.dll` is directly inside that folder. Replace any earlier Homestead copy. Avoid combining it with Automatics or other chest mods.
4. Start Valheim, join a private world and press **F8** with all menus closed. Place some wood in a player-built chest, close it and equip your hammer. The material count should include the wood.

To uninstall, exit the game and remove the Homestead folder. F8 controls chest supply only. For vanilla play, disable the mod loader before launching.

## Controls

- **F8** toggles supply within 10 metres of your character, including height.
- **Ctrl+F8** excludes or restores the chest you are aiming at.
- **Shift+F8** clears exclusions. Portal travel keeps your settings. Rejoining resets them.

Your pack pays first, then the nearest eligible chests. Building and station inputs need room in your pack. Use the normal station controls. If several inputs fit, carry the one you want. Kilns take only ordinary wood from chests. Recipes with alternative ingredients use vanilla behaviour.

## Before joining a server

Use only with permission. Shared chests can be used. Access, ward and busy checks apply. Your client must own the chest and any station being supplied on the network. Open and close an accessible chest normally if needed. Other players need no plugin. Simultaneous access and disconnect recovery are still experimental.

**Achievements** — With Homestead as the only BepInEx plugin, the default setting permits progress despite the modded flag, even with F8 off. Character, world, item and event cheat checks remain. Set `AllowHomesteadOnly = false` under `[Achievements]` to keep the game's original eligibility rules. Steam unlocks are not guaranteed.

## Settings and feedback

After the first launch, exit and edit `BepInEx/config/nz.homestead.chests.cfg`. Set `RangeMetres` under `[Supply]` to 1–20. Session logs default to off on fresh installs. For troubleshooting, set `SessionLogs = true` under `[Diagnostics]` and restart.

Report the mod and game versions, steps, expected result and actual item counts. Share only relevant redacted lines from `BepInEx/HomesteadLogs/`. Keep account IDs, server addresses, local paths and full game logs private.

## Development

On Windows with PowerShell 7, .NET 8 SDK and the .NET Framework 4.7.1 targeting pack, run `./build.ps1`. It verifies pinned dependencies, builds, runs offline tests and packages the release in `dist/`. Run `dotnet run --project tests -c Release` for inventory simulations alone. Unity, Steam and multiplayer need in-game checks.

[MIT licence](LICENSE) · [Third-party notices](THIRD-PARTY-NOTICES.md) · [Changelog](CHANGELOG.md)
