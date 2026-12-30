using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Homestead
{
    internal static partial class Patches
    {
        private static readonly Action<InventoryGui, bool> UpdateCraftingPanel =
            AccessTools.MethodDelegate<Action<InventoryGui, bool>>(
                AccessTools.Method(typeof(InventoryGui), "UpdateCraftingPanel"));

        private static readonly FieldInfo RecipeRowsField =
            AccessTools.Field(typeof(InventoryGui), "m_availableRecipes");

        private static readonly Type RecipeRowType = AccessTools.Inner(typeof(InventoryGui), "RecipeDataPair");
        private static readonly PropertyInfo RowRecipe = AccessTools.Property(RecipeRowType, "Recipe");
        private static readonly PropertyInfo RowItem = AccessTools.Property(RecipeRowType, "ItemData");
        private static readonly PropertyInfo RowCanCraft = AccessTools.Property(RecipeRowType, "CanCraft");

        private static int _panelStockVersion = -1;
        private static bool _panelRebuildHeld;

        // Whether a listed recipe's craftable state differs from the one its row was built with,
        // by the rule InventoryGui.UpdateRecipeList builds the rows with. Nothing else in the
        // list, its order included, depends on the stock.
        private static bool IsRecipeListOutdated(InventoryGui gui)
        {
            var player = Player.m_localPlayer;
            var station = player.GetCurrentCraftingStation();
            var noCost = ZoneSystem.instance.GetGlobalKey(GlobalKeys.NoCraftCost);
            var beyondMaxQuality = noCost || (station && station.m_upgrader);
            foreach (var row in (IEnumerable)RecipeRowsField.GetValue(gui))
            {
                // Only the rows of the upgrade tab have an item.
                var item = (ItemDrop.ItemData)RowItem.GetValue(row, null);
                var canCraft = (item == null || beyondMaxQuality || item.m_quality < item.m_shared.m_maxQuality) &&
                               (noCost || player.HaveRequirements((Recipe)RowRecipe.GetValue(row, null), false,
                                   item == null ? 1 : item.m_quality + 1));
                if (canCraft != (bool)RowCanCraft.GetValue(row, null)) return true;
            }
            return false;
        }

        private static void RefreshCraftingPanel(InventoryGui gui, bool onlyIfOutdated = false)
        {
            if (!gui || !CraftPanelVisible || !Player.m_localPlayer) return;
            try
            {
                // Taken before the rebuild too, so one that throws is not tried again until the
                // stock changes.
                _panelStockVersion = SupplyContainers.Version;
                if (onlyIfOutdated && !IsRecipeListOutdated(gui)) return;
                UpdateCraftingPanel(gui, false);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Homestead could not refresh the crafting panel ({e.GetType().Name})");
            }
        }

        // Inside a craft the containers are hidden from its requirement check, and vanilla
        // rebuilds the recipe list there; that rebuild is held back for the craft's finalizer.
        // Not gated on Running: it is part of a craft already under way.
        [HarmonyPrefix]
        [HarmonyPatch(typeof(InventoryGui), "UpdateCraftingPanel")]
        private static bool InventoryGui_UpdateCraftingPanel_Prefix()
        {
            if (!SupplyScope.Suppressed) return true;
            _panelRebuildHeld = true;
            return false;
        }

        // Every rebuild, vanilla's own included (opening the inventory, a tab, a drag), shows
        // the stock it read, so the stock version is taken after it. A rebuild in which no recipe
        // counts the containers reads none; the stock is read here then, at most every half
        // second like any read. A call a prefix skipped, this module's or another mod's, rebuilt
        // nothing and records nothing.
        [HarmonyPostfix]
        [HarmonyPatch(typeof(InventoryGui), "UpdateCraftingPanel")]
        private static void InventoryGui_UpdateCraftingPanel_Postfix(bool __runOriginal)
        {
            if (!__runOriginal || !Plugin.Active || !CraftPanelVisible || SupplyScope.Suppressed) return;
            var player = Player.m_localPlayer;
            if (!player) return;
            SupplyContainers.Refresh(player);
            _panelStockVersion = SupplyContainers.Version;
            _panelRebuildPending = false;
        }

        // The recipe list is built when the panel opens and after a craft, so it would keep a
        // container change until then. UpdateRecipe runs while the panel is shown; the stock is
        // refreshed here at most every half second, whichever recipe is selected (one where the
        // player chooses one ingredient counts nothing from the containers). When that refresh
        // found the stock changed, the list is checked one tick later, so a rebuild never shares
        // a frame with the refresh or with the panel opening. It is rebuilt only when a recipe's
        // craftable state changed: a rebuild replaces every row and loses a click on one.
        [HarmonyPostfix]
        [HarmonyPatch(typeof(InventoryGui), "UpdateRecipe")]
        private static void InventoryGui_UpdateRecipe_Postfix(InventoryGui __instance, Player player)
        {
            if (!Plugin.Active || !CraftPanelVisible || !IsLocalPlayer(player) || SupplyScope.Suppressed) return;
            SupplyContainers.Refresh(player);
            if (_panelStockVersion == SupplyContainers.Version)
            {
                _panelRebuildPending = false;
                return;
            }
            if (!_panelRebuildPending)
            {
                _panelRebuildPending = true;
                return;
            }
            _panelRebuildPending = false;
            RefreshCraftingPanel(__instance, true);
        }

        private static bool _panelRebuildPending;

        // Show builds the recipe list before Valheim resets its hidden-frame counter.
        private static int openingPanel;
        private static bool CraftPanelVisible => openingPanel > 0 || InventoryGui.IsVisible();

        [HarmonyPrefix]
        [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.Show), typeof(Container), typeof(int))]
        private static void BeginShow(out bool __state)
        {
            __state = true;
            openingPanel++;
        }

        [HarmonyFinalizer]
        [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.Show), typeof(Container), typeof(int))]
        private static void FinishShow(bool __state)
        {
            if (__state) openingPanel--;
        }

        // Vanilla leaves the container panel of the last chest active after Hide, so it can fade
        // out with the inventory, and only hides it in the Update after the next Show, so opening
        // the inventory alone draws that stale panel for a frame or more. With no container shown
        // the panel is hidden at Show; Hide and a real container are left entirely to vanilla.
        // The recipe list Show builds is recorded by the UpdateCraftingPanel postfix.
        [HarmonyPostfix]
        [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.Show), typeof(Container), typeof(int))]
        private static void InventoryGui_Show_Postfix(InventoryGui __instance, Container container)
        {
            if (!Plugin.Active) return;
            _lastDisplayedRecipe = null;
            if (container == null) HideStaleContainerPanel(__instance);
        }

        private static void HideStaleContainerPanel(InventoryGui gui)
        {
            if (gui && gui.m_container && gui.m_container.gameObject.activeSelf)
                gui.m_container.gameObject.SetActive(false);
        }
    }
}
