using HarmonyLib;
using UnityEngine;

namespace Homestead
{
    internal static partial class Patches
    {
        // Player.Interact is the common entry point for switches, racks and fermenters.
        // Block repeats until the next fresh press even when Shift is released first.
        [HarmonyPrefix]
        [HarmonyPatch(typeof(Player), "Interact", typeof(GameObject), typeof(bool), typeof(bool))]
        private static bool CycleIngredient(Player __instance, GameObject go, bool hold)
        {
            if (!IsLocalPlayer(__instance)) return true;
            bool shift = Plugin.Active && go &&
                (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
            var target = shift ? go.GetComponentInParent<Interactable>() as Component : null;
            return StationSelection.AllowUse(__instance, target, hold);
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(Switch), nameof(Switch.GetHoverText))]
        private static void SwitchHover(Switch __instance, ref string __result) =>
            IngredientHover(__instance, ref __result);

        [HarmonyPostfix]
        [HarmonyPatch(typeof(CookingStation), nameof(CookingStation.GetHoverText))]
        private static void RackHover(CookingStation __instance, ref string __result) =>
            IngredientHover(__instance, ref __result);

        [HarmonyPostfix]
        [HarmonyPatch(typeof(Fermenter), nameof(Fermenter.GetHoverText))]
        private static void FermenterHover(Fermenter __instance, ref string __result) =>
            IngredientHover(__instance, ref __result);

        private static void IngredientHover(Component __instance, ref string __result)
        {
            if (!Plugin.Active || string.IsNullOrEmpty(__result)) return;
            var station = StationSelection.Resolve(__instance);
            if (station) __result += "\n" + StationSelection.Hover(station);
        }
    }
}
