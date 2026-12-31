using System;
using System.Linq;
using HarmonyLib;
using UnityEngine;

namespace Homestead
{
    internal static partial class Patches
    {
        private static readonly Func<Smelter, int> SmelterQueueSize =
            AccessTools.MethodDelegate<Func<Smelter, int>>(AccessTools.Method(typeof(Smelter), "GetQueueSize"));

        private static readonly Func<Smelter, float> SmelterFuel =
            AccessTools.MethodDelegate<Func<Smelter, float>>(AccessTools.Method(typeof(Smelter), "GetFuel"));

        private static readonly Func<CookingStation, float> CookingStationFuel =
            AccessTools.MethodDelegate<Func<CookingStation, float>>(AccessTools.Method(typeof(CookingStation), "GetFuel"));

        private static readonly Func<CookingStation, bool> CookingStationHasDoneItem =
            AccessTools.MethodDelegate<Func<CookingStation, bool>>(AccessTools.Method(typeof(CookingStation), "HaveDoneItem"));

        private static readonly Func<CookingStation, bool> CookingStationFireLit =
            AccessTools.MethodDelegate<Func<CookingStation, bool>>(AccessTools.Method(typeof(CookingStation), "IsFireLit"));

        private static readonly Func<CookingStation, int> CookingStationFreeSlot =
            AccessTools.MethodDelegate<Func<CookingStation, int>>(AccessTools.Method(typeof(CookingStation), "GetFreeSlot"));

        private static void EndIntake(SupplyAction action, bool accepted, Exception exception)
        {
            if (SessionLog.Enabled && action != null)
                SessionLog.Write($"action={action.TraceId} station-result vanilla={accepted} staged={action.Ledger.Count}");
            SupplyTransfer.End(action, exception == null);
            StationSelection.Settle(action);
            if (action == null || accepted || exception != null || action.Ledger.Count > 0) return;
            if (action.InventoryFull) SupplyTransfer.ShowShortage(action);
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(Fireplace), nameof(Fireplace.Interact))]
        private static void Fireplace_Interact_Prefix(Fireplace __instance, Humanoid user, bool hold, bool alt,
            ZNetView ___m_nview, out SupplyAction __state)
        {
            __state = null;
            if (!Plugin.Active || !IsLocalPlayer(user)) return;
            // A held key refuels on each repeat, as vanilla does, unless the fire takes no repeats.
            // Vanilla's own repeat-interval check reads a last-use time it never sets, so the
            // player's hold repeat alone paces the repeats.
            if (hold && __instance.m_holdRepeatInterval <= 0f) return;
            if (!__instance.m_canRefill || __instance.m_infiniteFuel || !__instance.m_fuelItem) return;
            if (!ValidStation(__instance, ___m_nview)) return;
            var fuel = ___m_nview.GetZDO().GetFloat(ZDOVars.s_fuel);
            if (__instance.m_canTurnOff && !hold && !alt && fuel > 0f) { Skip(__instance, "toggle"); return; }
            if (Full(__instance, "fuel", Mathf.CeilToInt(fuel), __instance.m_maxFuel)) return;
            StationSupply.PullOne((Player)user, __instance, new[] { __instance.m_fuelItem }, ref __state);
        }

        [HarmonyFinalizer]
        [HarmonyPatch(typeof(Fireplace), nameof(Fireplace.Interact))]
        private static void Fireplace_Interact_Finalizer(Exception __exception, bool __result, SupplyAction __state)
        {
            EndIntake(__state, __result, __exception);
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(Smelter), "OnAddOre")]
        private static void Smelter_OnAddOre_Prefix(Smelter __instance, Humanoid user, ItemDrop.ItemData item,
            ZNetView ___m_nview, out SupplyAction __state)
        {
            __state = null;
            if (!Plugin.Active || !IsLocalPlayer(user) || ExplicitInput(__instance, item)) return;
            if (!ValidStation(__instance, ___m_nview)) return;
            if (Full(__instance, "input", SmelterQueueSize(__instance), __instance.m_maxOre)) return;
            var accepted = __instance.m_conversion.Select(conversion => conversion?.m_from);
            StationSupply.PullOne((Player)user, __instance, accepted, ref __state,
                StationSelection.IsKiln(__instance));
        }

        [HarmonyFinalizer]
        [HarmonyPatch(typeof(Smelter), "OnAddOre")]
        private static void Smelter_OnAddOre_Finalizer(Exception __exception, bool __result, SupplyAction __state)
        {
            EndIntake(__state, __result, __exception);
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(Smelter), "OnAddFuel")]
        private static void Smelter_OnAddFuel_Prefix(Smelter __instance, Humanoid user, ItemDrop.ItemData item,
            ZNetView ___m_nview, out SupplyAction __state)
        {
            __state = null;
            if (!Plugin.Active || !IsLocalPlayer(user) || ExplicitInput(__instance, item) || !__instance.m_fuelItem) return;
            if (!ValidStation(__instance, ___m_nview)) return;
            if (Full(__instance, "fuel", SmelterFuel(__instance), __instance.m_maxFuel)) return;
            StationSupply.PullOne((Player)user, __instance, new[] { __instance.m_fuelItem }, ref __state);
        }

        [HarmonyFinalizer]
        [HarmonyPatch(typeof(Smelter), "OnAddFuel")]
        private static void Smelter_OnAddFuel_Finalizer(Exception __exception, bool __result, SupplyAction __state)
        {
            EndIntake(__state, __result, __exception);
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(CookingStation), "OnInteract")]
        private static void CookingStation_OnInteract_Prefix(CookingStation __instance, Humanoid user,
            ZNetView ___m_nview, out SupplyAction __state)
        {
            __state = null;
            if (!Plugin.Active || !IsLocalPlayer(user)) return;
            if (!ValidStation(__instance, ___m_nview)) return;
            // Collecting a finished item comes first in vanilla; that press adds nothing.
            if (CookingStationHasDoneItem(__instance)) { Skip(__instance, "collection"); return; }
            if (__instance.m_requireFire && !CookingStationFireLit(__instance)) { Skip(__instance, "unlit"); return; }
            var slot = CookingStationFreeSlot(__instance);
            if (SessionLog.Detailed) SessionLog.Write($"station={__instance.gameObject.name} freeSlot={slot} slots={__instance.m_slots.Length}");
            if (slot == -1) { Skip(__instance, "full"); return; }
            var accepted = __instance.m_conversion.Select(conversion => conversion?.m_from);
            StationSupply.PullOne((Player)user, __instance, accepted, ref __state);
        }

        [HarmonyFinalizer]
        [HarmonyPatch(typeof(CookingStation), "OnInteract")]
        private static void CookingStation_OnInteract_Finalizer(Exception __exception, bool __result, SupplyAction __state)
        {
            EndIntake(__state, __result, __exception);
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(CookingStation), "OnAddFuelSwitch")]
        private static void CookingStation_OnAddFuelSwitch_Prefix(CookingStation __instance, Humanoid user,
            ItemDrop.ItemData item, ZNetView ___m_nview, out SupplyAction __state)
        {
            __state = null;
            if (!Plugin.Active || !IsLocalPlayer(user) || ExplicitInput(__instance, item) || !__instance.m_fuelItem) return;
            if (!ValidStation(__instance, ___m_nview)) return;
            if (Full(__instance, "fuel", CookingStationFuel(__instance), __instance.m_maxFuel)) return;
            StationSupply.PullOne((Player)user, __instance, new[] { __instance.m_fuelItem }, ref __state);
        }

        [HarmonyFinalizer]
        [HarmonyPatch(typeof(CookingStation), "OnAddFuelSwitch")]
        private static void CookingStation_OnAddFuelSwitch_Finalizer(Exception __exception, bool __result, SupplyAction __state)
        {
            EndIntake(__state, __result, __exception);
        }
        // Only borrow after vanilla checks cover, permissions, contents and carried ingredients.
        private sealed class Fermenting
        {
            internal Fermenter Station;
            internal SupplyAction Action;
            internal bool Searched;
        }

        private static Fermenting fermenting;

        [HarmonyPrefix]
        [HarmonyPatch(typeof(Fermenter), nameof(Fermenter.Interact))]
        private static void BeginFerment(Fermenter __instance, Humanoid user, bool hold, out Fermenting __state)
        {
            __state = null;
            if (Plugin.Active && !hold && IsLocalPlayer(user) && fermenting == null)
                fermenting = __state = new Fermenting { Station = __instance };
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(Fermenter), "FindCookableItem")]
        private static void SupplyFerment(Fermenter __instance, Inventory __0, ref ItemDrop.ItemData __result)
        {
            var scope = fermenting;
            if (scope == null || scope.Station != __instance ||
                scope.Action != null || !IsLocalInventory(__0)) return;
            scope.Searched = true;
            if (__result != null)
            {
                if (SessionLog.Enabled)
                    SessionLog.Write($"station={__instance.gameObject.name} source=backpack item={__result.m_shared.m_name}");
                return;
            }
            StationSupply.PullOne(Player.m_localPlayer, __instance, __instance.m_conversion.Select(c => c.m_from), ref scope.Action);
            var entry = scope.Action?.Ledger.FirstOrDefault();
            if (entry != null) __result = __0.GetItem(entry.Name, -1, false);
        }

        [HarmonyFinalizer]
        [HarmonyPatch(typeof(Fermenter), nameof(Fermenter.Interact))]
        private static void EndFerment(Exception __exception, bool __result, Fermenting __state, bool ___m_exposed)
        {
            if (__state == null) return;
            fermenting = null;
            if (!__state.Searched)
                Skip(__state.Station, ___m_exposed ? "exposed" : "occupied-or-unavailable");
            EndIntake(__state.Action, __result, __exception);
        }

        private static bool ExplicitInput(Component station, ItemDrop.ItemData item)
        {
            if (item == null) return false;
            if (SessionLog.Enabled)
                SessionLog.Write($"station={station.gameObject.name} source=explicit item={item.m_shared?.m_name}");
            return true;
        }

        private static void Skip(Component station, string reason)
        {
            if (SessionLog.Enabled) SessionLog.Write($"station={station.gameObject.name} skipped={reason}");
        }

        private static bool ValidStation(Component station, ZNetView view)
        {
            if (view && view.IsValid() && view.GetZDO() != null) return true;
            Skip(station, "invalid-view");
            return false;
        }

        private static bool Full(Component station, string input, float used, float limit)
        {
            bool full = used > limit - 1;
            if (SessionLog.Detailed || (full && SessionLog.Enabled))
                SessionLog.Write($"station={station.gameObject.name} input={input} capacity={used:F2}/{limit} full={full}");
            return full;
        }
    }
}
