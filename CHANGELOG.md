# Homestead changelog

## 0.4.2

- Craft, build and feed stations from player-built carts and ships within supply range. Aim at the cargo compartment and press Ctrl + F8 to exclude or restore it. World-generated chests remain excluded.

## 0.4.1

- Homestead does less work while you explore or fight. The chest overlay runs only for inventory and hammer previews. F8 now stops supply updates immediately.
- Choose how achievements work under `[Achievements]`. The default is `Compatibility = HomesteadOnly`. Choose `Vanilla` to leave eligibility to Valheim or `AllowOtherMods` to opt in with other plugins. Existing opt-outs carry over to `Vanilla`.
- Disabled diagnostics skip timing and message formatting. Fresh installs start with session logs and verbose details off. Upgrades keep your settings.

## 0.4.0

- Added **Shift + Use** to cycle station ingredients from chests. Hover to see the selection and stock, then press **Use** to add one.
- Supply stops when the selected ingredient runs out, even if you hold **Use**.

## 0.3.1

- Removed local build paths and revision details from the DLL. Made session logs optional on fresh installs.

## 0.3.0

- Reorganised chest access, inventory transfers and crafting reservations. Fixed a failed inventory read that could block later transfers.
- Added compact diagnostics and included the Automatics licence notice.

## 0.2.1

- Reused unchanged chest counts and added achievement compatibility for Homestead-only sessions.

## 0.2.0

- Added on-demand chest discovery, chest exclusions and manual station supply.

## 0.1.2

- Added chest availability and distance indicators.

## 0.1.1

- Added diagnostic logs for crafting, transfers and building.

## 0.1.0

- Introduced nearby chest supply for crafting and hammer building.
