using System;
using HarmonyLib;

namespace Homestead
{
    internal static partial class Patches
    {
        [HarmonyPrefix]
        [HarmonyPatch(typeof(InventoryGui), "OnCraftPressed")]
        private static void CraftPressed(InventoryGui __instance)
        {
            if (!SessionLog.Enabled || !Plugin.Active) return;
            var recipe = SelectedRecipe(__instance);
            SessionLog.CraftRequest(recipe ? recipe.name : "none", ChestStatus.Available);
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(InventoryGui), "OnCraftCancelPressed")]
        private static void CraftCancelled()
        {
            if (SessionLog.Enabled && Plugin.Active) SessionLog.Write("craft-cancel pressed");
        }

        internal readonly struct CraftFrame
        {
            public CraftFrame(bool suppressed, SupplyAction action)
            {
                Suppressed = suppressed;
                Action = action;
            }

            public bool Suppressed { get; }
            public SupplyAction Action { get; }
        }

        // Takes what the inventory is missing before vanilla checks the requirements again, into
        // the craft's held set rather than the inventory, so the materials need no room there, and
        // hides the containers from that check, which counts the held units as the inventory's
        // own. When the containers cannot make up what is missing, the held units go back at once
        // and vanilla's own check refuses the craft. Vanilla consumes the requirements after it
        // creates the item; what the inventory does not supply is charged to the held units, and
        // the finalizer returns the rest.
        [HarmonyPrefix]
        [HarmonyPatch(typeof(InventoryGui), "DoCrafting")]
        private static void InventoryGui_DoCrafting_Prefix(Player player, Recipe ___m_craftRecipe,
            ItemDrop.ItemData ___m_craftUpgradeItem, bool ___m_multiCrafting, int ___m_multiCraftAmount,
            out CraftFrame __state)
        {
            __state = default;
            if (!Plugin.Active || !IsLocalPlayer(player)) return;
            SupplyScope.Suppress();
            __state = new CraftFrame(true, null);

            var recipe = ___m_craftRecipe;
            if (!recipe || !recipe.m_item || recipe.m_requireOnlyOneIngredient)
            {
                SessionLog.Write("craft vanilla reason=missing recipe or choice of ingredient");
                return;
            }
            if (player.NoCostCheat() ||
                (ZoneSystem.instance && ZoneSystem.instance.GetGlobalKey(GlobalKeys.NoCraftCost)))
            {
                SessionLog.Write("craft vanilla reason=no cost");
                return;
            }

            var quality = ___m_craftUpgradeItem == null ? 1 : ___m_craftUpgradeItem.m_quality + 1;
            var station = player.GetCurrentCraftingStation();
            if (quality > recipe.m_item.m_itemData.m_shared.m_maxQuality && !(station && station.m_upgrader))
            {
                SessionLog.Write("craft vanilla reason=quality limit");
                return;
            }
            var multiplier = ___m_multiCrafting ? ___m_multiCraftAmount : 1;
            var plan = CraftPlanner.PlanCraft(player, recipe, quality, multiplier);
            var description = SessionLog.Enabled ? $"craft recipe={recipe.name} quality={quality} quantity={multiplier}" : null;
            if (plan == null || plan.Count == 0)
            {
                if (SessionLog.Enabled)
                    SessionLog.Write($"{description} supply={(plan == null ? "insufficient" : "backpack")}");
                return;
            }

            var action = SupplyTransfer.Begin(player, description, "craft-payment");
            if (action == null)
            {
                if (SessionLog.Enabled)
                    SessionLog.Write($"{description} supply=busy");
                return;
            }
            __state = new CraftFrame(true, action);
            if (SessionLog.Enabled) action.ObserveOutput(recipe.m_item.m_itemData.m_shared.m_name, quality);

            var complete = true;
            foreach (var take in plan)
            {
                if (CraftReservations.Hold(action, take.Name, take.Quality, take.Amount) >= take.Amount) continue;
                if (SessionLog.Enabled)
                    SessionLog.Write($"action={action.TraceId} shortage item={take.Name} requested={take.Amount}");
                complete = false;
                break;
            }
            if (complete) return;
            // A container changed or refused since its stock was read: with the held units back,
            // vanilla's check counts the inventory alone and nothing is crafted.
            CraftReservations.ReturnHeld(action);
            SupplyTransfer.ShowShortage(action);
        }

        // An exception after vanilla created the item and before it consumed the requirements
        // leaves the item unpaid, exactly as it would without this module: that window is
        // vanilla's own. What the craft held and was not charged goes back after an exception
        // too, so nothing is lost either.
        [HarmonyFinalizer]
        [HarmonyPatch(typeof(InventoryGui), "DoCrafting")]
        private static void InventoryGui_DoCrafting_Finalizer(InventoryGui __instance, Exception __exception,
            CraftFrame __state)
        {
            if (SessionLog.Enabled && __state.Suppressed && __exception != null) SessionLog.Write($"craft-error {__exception.GetType().Name}");
            if (__state.Suppressed) SupplyScope.Unsuppress();
            var moved = __state.Action != null && (__state.Action.Ledger.Count > 0 || __state.Action.Held.Count > 0);
            SupplyTransfer.End(__state.Action, __exception == null);
            // The rebuild vanilla asked for inside the craft was held back while the containers
            // were hidden from its check; the recipe list is rebuilt once now that they count
            // again, after what the craft did not use went back.
            var held = _panelRebuildHeld;
            _panelRebuildHeld = false;
            if (__state.Suppressed && (held || moved)) RefreshCraftingPanel(__instance);
        }
    }
}
