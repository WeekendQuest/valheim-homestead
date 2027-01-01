# Homestead for Valheim

**Less hauling. More Viking.** Craft, build and feed stations from player-built chests, carts and ship holds within 10 metres. Your backpack goes first, then the nearest eligible storage. You still do the work.

## Install on Windows

1. Close Valheim and back up your saves. Install [BepInExPack Valheim 5.4.2360](https://thunderstore.io/c/valheim/p/denikson/BepInExPack_Valheim/) using its manual instructions.
2. Download `Homestead-<version>.zip` from [Releases](https://github.com/WeekendQuest/valheim-homestead/releases). Skip the source archives.
3. Extract into `Valheim/BepInEx/plugins/`. You should have exactly one copy at `Valheim/BepInEx/plugins/Homestead/Homestead.dll`.

**Try it** — Join a private world. Put wood in a chest, close it and press **F8** with menus closed. Equip your hammer and check the wood count for a wall. Skål!

## Controls

- **F8** — Toggle supply with menus closed. Starts off each session.
- **Ctrl + F8** — Exclude or restore the chest or cargo compartment under your crosshair.
- **Shift + F8** — Clear all exclusions. Portals keep your settings. Rejoining resets them.
- **Shift + E** — Cycle nearby ingredients at a station. Check the choice and count on hover.
- **E** — Add one. If several fit, choose first. Cycling spends nothing.

**Achievements can still unlock** with Homestead alone by default. Playing with other plugins? See the options below. F8 only toggles nearby supply.

Ask before using on servers. Shared storage counts too. Multiplayer is experimental.

<details>
<summary>Station tips and missing materials</summary>

Aim at the input on a smelter, blast furnace, cooking rack, oven or fermenter. Empty compatible items from your pack first. Use your bound Use key in place of E. Release both keys before adding an item. Cycling requires a keyboard.

When stock runs out, choose again. Looking away, opening inventory, changing exclusions or teleporting clears the choice. Fuel uses normal controls. Kilns only take ordinary wood from nearby storage.

Distance includes height. For carts and ships, range is measured to the cargo compartment. Allow up to three seconds for newly arrived vehicles or new chests to appear. World-generated chests, including Dvergr chests, are excluded. Leave room in your pack for building and station inputs. Recipes with alternative ingredients follow vanilla rules. Avoid combining Homestead with Automatics or other chest mods.

</details>

<details>
<summary>How do achievements work with other mods?</summary>

BepInExPack Valheim marks the game as modded, which normally blocks achievement progress. To choose how Homestead handles that flag, close Valheim, edit `BepInEx/config/nz.homestead.chests.cfg` and restart.

```ini
[Achievements]
Compatibility = HomesteadOnly
```

- **HomesteadOnly** (default) — Ignore the modded flag only when Homestead is the sole loaded BepInEx plugin. Even a cosmetic plugin counts.
- **AllowOtherMods** — Ignore the flag alongside other plugins. Choose this only if you trust what they change.
- **Vanilla** — Leave eligibility to Valheim. Homestead makes no exception.

Homestead keeps character, world, item and event cheat checks intact. Other plugins can change game behaviour. Valheim also has its own [official achievement opt-in](https://www.valheimgame.com/news/hotfix-1-0-10-1-0-12/).

Upgrading from 0.4.0? The old `AllowHomesteadOnly` setting migrates automatically. `false` becomes `Vanilla` and `true` becomes `HomesteadOnly`.

</details>

<details>
<summary>Playing with friends</summary>

Other players need no plugin. Ward, access and busy checks apply. Your client needs network ownership of the chest or vehicle and the station. Try opening and closing the chest or cargo compartment. Avoid simultaneous use. Disconnect recovery is experimental.

</details>

<details>
<summary>Settings, feedback and uninstall</summary>

After first launch, exit and edit `BepInEx/config/nz.homestead.chests.cfg`. Adjust `RangeMetres` under `[Supply]` (1–20). Restart to apply.

For troubleshooting, enable `SessionLogs = true` under `[Diagnostics]` and restart. Add `Verbose = true` for storage and station details. Both settings start off on fresh installs. Upgrades keep your settings. Report versions, steps and expected vs actual counts. Share only redacted excerpts from `BepInEx/HomesteadLogs/`. Remove IDs, server addresses and local paths.

To uninstall, close Valheim and remove `BepInEx/plugins/Homestead/`. For vanilla play, disable the loader before launching. F8 only toggles supply.

</details>

<details>
<summary>Build from source</summary>

On Windows with PowerShell 7, .NET 8 SDK and the .NET Framework 4.7.1 targeting pack, run `./build.ps1`. It checks dependencies, builds, runs offline tests and packages the ZIP in `dist/`. Unity, Steam and multiplayer require in-game testing.

</details>

[MIT licence](LICENSE) · [Third-party notices](THIRD-PARTY-NOTICES.md) · [Changelog](CHANGELOG.md)
