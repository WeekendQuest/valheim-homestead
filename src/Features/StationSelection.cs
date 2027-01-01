using System;
using System.Linq;
using UnityEngine;

namespace Homestead
{
    // Local to the current interaction. Hover never scans inventories.
    internal static class StationSelection
    {
        private static Component current;
        private static string selected;
        private static SupplyAction pending;
        private static bool suppressRepeats;
        private static int quantity, index, options;

        // The caller supplies a target only for Shift + Use. Suppression survives a change
        // of aim so a held key cannot accidentally spend the next material.
        internal static bool AllowUse(Player player, Component shiftTarget, bool hold)
        {
            if (!hold || !Plugin.Active) suppressRepeats = false;
            if (suppressRepeats) return false;
            if (!shiftTarget) return true;
            var station = Resolve(shiftTarget);
            if (!station) return true;
            suppressRepeats = true;
            if (!hold) Cycle(player, station);
            return false;
        }

        internal static bool IsKiln(Smelter station) =>
            station.gameObject.name.StartsWith("charcoal_kiln", StringComparison.OrdinalIgnoreCase);

        internal static string For(Component station) => station && current == station ? selected : null;

        internal static void Reset()
        {
            current = null;
            pending = null;
            selected = null;
            quantity = index = options = 0;
        }

        internal static void CheckFocus()
        {
            if (selected == null) return;
            var hover = Plugin.Active ? Player.m_localPlayer.GetHoverObject() : null;
            if (!current || !hover || InventoryGui.IsVisible() || !hover.transform.IsChildOf(current.transform))
                Reset();
        }

        // Only the ingredient input qualifies. Fuel and output switches keep their vanilla controls.
        internal static Component Resolve(Component target)
        {
            if (target is Switch input)
            {
                var smelter = input.GetComponentInParent<Smelter>();
                if (smelter && smelter.m_addOreSwitch == input && smelter.m_conversion.Count > 1 && !IsKiln(smelter))
                    return smelter;
                var oven = input.GetComponentInParent<CookingStation>();
                if (oven && oven.m_addFoodSwitch == input && oven.m_conversion.Count > 1) return oven;
            }
            if (target is CookingStation rack && !rack.m_addFoodSwitch && rack.m_conversion.Count > 1) return rack;
            if (target is Fermenter fermenter && fermenter.m_conversion.Count > 1) return fermenter;
            return null;
        }

        internal static string Prompt() => Localization.instance.Localize("[Shift + $KEY_Use] Choose nearby ingredient");

        internal static string Hover(Component station)
        {
            if (For(station) == null) return Prompt();
            var item = Localization.instance.Localize(selected);
            var position = quantity > 0 && options > 1 ? $"   {index + 1}/{options}" : "";
            return $"Nearby: {item} ({quantity}){position}\n{Prompt()}";
        }

        internal static void Remember(Component station, string item, int left, SupplyAction action = null)
        {
            if (For(station) != item) Reset();
            current = station;
            selected = item;
            quantity = left;
            pending = action;
        }

        // A rejected interaction returns the staged unit. Only a measured payment changes the display.
        internal static void Settle(SupplyAction action)
        {
            if (action == null || !ReferenceEquals(action, pending)) return;
            pending = null;
            if (action.DebitedUnits(selected) == 0) return;
            quantity--;
            if (quantity == 0) Empty(action.Player);
        }

        internal static void Empty(Player player)
        {
            quantity = 0;
            suppressRepeats = true;
            player.Message(MessageHud.MessageType.TopLeft,
                Localization.instance.Localize(selected) + " unavailable. " + Prompt());
        }

        internal static void Cycle(Player player, Component station)
        {
            var view = station.GetComponent<ZNetView>();
            if (!view || !view.IsValid() || !view.IsOwner() || SupplyTransfer.Current != null || InventoryMoves.InProgress)
            {
                player.Message(MessageHud.MessageType.TopLeft, "Nearby supply unavailable at this station.");
                return;
            }
            var names = station switch
            {
                Smelter smelter => StationSupply.Names(smelter.m_conversion.Select(c => c?.m_from)),
                CookingStation oven => StationSupply.Names(oven.m_conversion.Select(c => c?.m_from)),
                Fermenter fermenter => StationSupply.Names(fermenter.m_conversion.Select(c => c?.m_from)),
                _ => Array.Empty<string>()
            };
            if (names.Any(name => SupplyTransfer.CountRaw(player.GetInventory(), name, -1) > 0))
            {
                player.Message(MessageHud.MessageType.TopLeft, "Backpack ingredients take priority. Store them to choose from nearby storage.");
                return;
            }

            SupplyContainers.Invalidate();
            int Stock(string name) => SupplyContainers.Count(player, name, -1, true, "station-cycle");
            var available = names.Where(name => Stock(name) > 0).ToArray();
            var next = StationInputs.Next(available, For(station));
            if (next < 0)
            {
                if (For(station) != null) Empty(player);
                else player.Message(MessageHud.MessageType.TopLeft, "No compatible ingredients in nearby storage.");
                return;
            }
            var item = available[next];
            Remember(station, item, Stock(item));
            index = next;
            options = available.Length;
            if (SessionLog.Enabled)
                SessionLog.Write($"station={station.gameObject.name} selected={item} available={quantity} option={index + 1}/{options}");
            player.Message(MessageHud.MessageType.TopLeft, Localization.instance.Localize(item) + $" ({quantity})");
        }
    }
}
