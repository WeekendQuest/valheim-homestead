# Homestead changelog

## 0.4.0

- Press Shift + Use to cycle compatible chest ingredients on supported station inputs. Press Use to submit the selection.
- Show the selected ingredient and stock on hover. Stop when it runs out, including during held interactions.
- Keep fuel switches, backpack priority, explicit item use and kiln wood protection unchanged.

## 0.3.1

- Removed local build paths and source revision metadata from the release DLL.
- Made session logs opt-in on fresh installs and reduced identifying details in diagnostics. Existing settings are preserved.
- Added regression checks for interrupted crafting, station inputs and diagnostic records.

## 0.3.0

- Separated chest access, inventory moves, crafting reservations, station inputs and game integration. Controls, radius, payment order and achievement settings remain unchanged.
- Fixed a transfer guard that could stay active after a failed inventory read.
- Added compact diagnostics through the optional Verbose setting. Detailed logging remains the default.
- Added regression coverage for mixed payments, interrupted actions and diagnostic modes.
- Packaged the WeekendQuest Contributors MIT licence with the full Automatics notice.

## 0.2.1

- Reused decoded counts for identical chest data, added timing and station diagnostics, and introduced achievement compatibility for Homestead-only sessions.

## 0.2.0

- Added on-demand chest discovery, exclusions and manual station supply.

## 0.1.2

- Added chest availability and distance indicators.

## 0.1.1

- Added detailed crafting, transfer and placement logs.

## 0.1.0

- Introduced opt-in chest supply for crafting and hammer building.
