# Homestead 0.4.0 for Valheim

**Less hauling. More Viking.** Craft, build and feed stations from chests within 10 metres. Your backpack goes first, then the nearest eligible chest. You still do the work.

## Install on Windows

1. Close Valheim and back up your saves. Install [BepInExPack Valheim 5.4.2360](https://thunderstore.io/c/valheim/p/denikson/BepInExPack_Valheim/) using its manual instructions.
2. Download [Homestead-0.4.0.zip](https://github.com/WeekendQuest/valheim-homestead/releases/download/v0.4.0/Homestead-0.4.0.zip) from Releases. Skip the source archives.
3. Extract into `Valheim/BepInEx/plugins/`. You should have exactly one copy at `Valheim/BepInEx/plugins/Homestead/Homestead.dll`.

**Try it** — Join a private world. Put wood in a chest, close it and press **F8** with menus closed. Equip your hammer and check the wood count for a wall. Skål!

## Controls

- **F8** — Toggle supply. Starts off each session.
- **Ctrl + F8** — Exclude or restore the chest under your crosshair.
- **Shift + F8** — Clear all exclusions. Portals keep your settings. Rejoining resets them.
- **Shift + E** — Cycle chest ingredients at a station. Check the choice and count on hover.
- **E** — Add one. If several fit, choose first. Cycling spends nothing.

**Public beta** · Ask before using on servers. Shared chests count too. Multiplayer is experimental. Homestead changes achievement eligibility by default, even with supply off.

<details>
<summary>Station tips and missing materials</summary>

Aim at the input on a smelter, blast furnace, cooking rack, oven or fermenter. Empty compatible items from your pack first. Use your bound Use key in place of E. Release both keys before adding an item. Cycling requires a keyboard.

When stock runs out, choose again. Looking away, opening inventory, changing exclusions or teleporting clears the choice. Fuel uses normal controls. Kilns only take ordinary wood from chests.

Distance includes height. Just built a chest? Give it three seconds and try again. Leave room in your pack for building and station inputs. Recipes with alternative ingredients follow vanilla rules. Avoid combining Homestead with Automatics or other chest mods.

</details>

<details>
<summary>Multiplayer and achievements</summary>

Other players need no plugin. Ward, access and busy checks apply. Your client needs network ownership of the chest and station. Try opening and closing an accessible chest. Avoid simultaneous use. Disconnect recovery is experimental.

As the only BepInEx plugin, Homestead allows progress despite the modded flag. Character, world, item and event cheat checks still apply. Steam unlocks aren't guaranteed. For vanilla eligibility, set `AllowHomesteadOnly = false` under `[Achievements]`.

</details>

<details>
<summary>Settings, feedback and uninstall</summary>

After first launch, exit and edit `BepInEx/config/nz.homestead.chests.cfg`. Adjust `RangeMetres` under `[Supply]` (1–20). Restart to apply.

For troubleshooting, enable `SessionLogs = true` under `[Diagnostics]` and restart. Logs default to off. Report versions, steps and expected vs actual counts. Share only redacted excerpts from `BepInEx/HomesteadLogs/`. Remove IDs, server addresses and local paths.

To uninstall, close Valheim and remove `BepInEx/plugins/Homestead/`. For vanilla play, disable the loader before launching. F8 only toggles supply.

</details>

<details>
<summary>Build from source</summary>

On Windows with PowerShell 7, .NET 8 SDK and the .NET Framework 4.7.1 targeting pack, run `./build.ps1`. It checks dependencies, builds, runs offline tests and packages the ZIP in `dist/`. Unity, Steam and multiplayer require in-game testing.

</details>

[MIT licence](LICENSE) · [Third-party notices](THIRD-PARTY-NOTICES.md) · [Changelog](CHANGELOG.md)
