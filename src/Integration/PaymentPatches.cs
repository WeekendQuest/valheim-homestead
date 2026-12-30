using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace Homestead
{
    internal static partial class Patches
    {
        // Every removal overload records what it took from the open action's player inventory.
        // Overloads call each other, so only the outermost one measures.
        private static int _removalDepth;

        private static int BeginRemoval(Inventory inventory, string name, bool countHeld = false)
        {
            if (_removalDepth++ > 0) return -1;
            return SupplyTransfer.DebitBaseline(inventory, name, countHeld);
        }

        // Returns the units the removal took from the inventory.
        private static int EndRemoval(Inventory inventory, string name, int before)
        {
            if (_removalDepth > 0) _removalDepth--;
            return before >= 0 ? SupplyTransfer.RecordDebit(inventory, name, before) : 0;
        }

        private static string NameOf(ItemDrop.ItemData item)
        {
            return item?.m_shared?.m_name;
        }

        internal readonly struct RemovalByName
        {
            public RemovalByName(int before, int requested)
            {
                Before = before;
                Requested = requested;
            }

            public int Before { get; }
            public int Requested { get; }
        }

        // The removal by name is the one vanilla's consumption makes, and it takes what it finds
        // and is silently short. A name the open craft holds is measured too, and the part of the
        // request the inventory did not supply is charged to the held units. The request is read
        // here: vanilla counts its own amount down as it removes.
        [HarmonyPrefix]
        [HarmonyPatch(typeof(Inventory), nameof(Inventory.RemoveItem), typeof(string), typeof(int), typeof(int), typeof(bool))]
        private static void Inventory_RemoveItemByName_Prefix(Inventory __instance, string name, int amount,
            out RemovalByName __state)
        {
            __state = new RemovalByName(BeginRemoval(__instance, name, true), amount);
        }

        [HarmonyFinalizer]
        [HarmonyPatch(typeof(Inventory), nameof(Inventory.RemoveItem), typeof(string), typeof(int), typeof(int), typeof(bool))]
        private static void Inventory_RemoveItemByName_Finalizer(Inventory __instance, string name, int itemQuality,
            bool worldLevelBased, RemovalByName __state)
        {
            var removed = EndRemoval(__instance, name, __state.Before);
            if (__state.Before >= 0)
                CraftReservations.ChargeHeld(__instance, name, itemQuality, worldLevelBased, __state.Requested - removed);
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(Inventory), nameof(Inventory.RemoveItem), typeof(ItemDrop.ItemData))]
        private static void Inventory_RemoveItem_Prefix(Inventory __instance, ItemDrop.ItemData item,
            out KeyValuePair<string, int> __state)
        {
            var name = NameOf(item);
            __state = new KeyValuePair<string, int>(name, BeginRemoval(__instance, name));
        }

        [HarmonyFinalizer]
        [HarmonyPatch(typeof(Inventory), nameof(Inventory.RemoveItem), typeof(ItemDrop.ItemData))]
        private static void Inventory_RemoveItem_Finalizer(Inventory __instance, KeyValuePair<string, int> __state)
        {
            EndRemoval(__instance, __state.Key, __state.Value);
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(Inventory), nameof(Inventory.RemoveItem), typeof(ItemDrop.ItemData), typeof(int))]
        private static void Inventory_RemoveItemAmount_Prefix(Inventory __instance, ItemDrop.ItemData item,
            out KeyValuePair<string, int> __state)
        {
            var name = NameOf(item);
            __state = new KeyValuePair<string, int>(name, BeginRemoval(__instance, name));
        }

        [HarmonyFinalizer]
        [HarmonyPatch(typeof(Inventory), nameof(Inventory.RemoveItem), typeof(ItemDrop.ItemData), typeof(int))]
        private static void Inventory_RemoveItemAmount_Finalizer(Inventory __instance,
            KeyValuePair<string, int> __state)
        {
            EndRemoval(__instance, __state.Key, __state.Value);
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(Inventory), nameof(Inventory.RemoveOneItem), typeof(ItemDrop.ItemData))]
        private static void Inventory_RemoveOneItem_Prefix(Inventory __instance, ItemDrop.ItemData item,
            out KeyValuePair<string, int> __state)
        {
            var name = NameOf(item);
            __state = new KeyValuePair<string, int>(name, BeginRemoval(__instance, name));
        }

        [HarmonyFinalizer]
        [HarmonyPatch(typeof(Inventory), nameof(Inventory.RemoveOneItem), typeof(ItemDrop.ItemData))]
        private static void Inventory_RemoveOneItem_Finalizer(Inventory __instance, KeyValuePair<string, int> __state)
        {
            EndRemoval(__instance, __state.Key, __state.Value);
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(Inventory), nameof(Inventory.RemoveItem), typeof(int))]
        private static void Inventory_RemoveItemAt_Prefix(Inventory __instance, int index,
            out KeyValuePair<string, int> __state)
        {
            var name = NameOf(index >= 0 && index < __instance.NrOfItems() ? __instance.GetItem(index) : null);
            __state = new KeyValuePair<string, int>(name, BeginRemoval(__instance, name));
        }

        [HarmonyFinalizer]
        [HarmonyPatch(typeof(Inventory), nameof(Inventory.RemoveItem), typeof(int))]
        private static void Inventory_RemoveItemAt_Finalizer(Inventory __instance, KeyValuePair<string, int> __state)
        {
            EndRemoval(__instance, __state.Key, __state.Value);
        }
    }
}
