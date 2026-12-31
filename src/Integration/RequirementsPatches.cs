using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;

namespace Homestead
{
    [SuppressMessage("ReSharper", "InconsistentNaming")]
    [HarmonyPatch]
    internal static partial class Patches
    {
        private static readonly FieldInfo SelectedRecipeField =
            AccessTools.Field(typeof(InventoryGui), "m_selectedRecipe");

        private static PropertyInfo _selectedRecipeProperty;

        internal static void ResetSession()
        {
            _lastDisplayedRecipe = null;
            _placementDepth = 0;
            _placementAction = null;
            _removalDepth = 0;
            _panelStockVersion = -1;
            _panelRebuildPending = false;
            _panelRebuildHeld = false;
        }

        private static bool IsLocalPlayer(Humanoid character)
        {
            return character && ReferenceEquals(character, Player.m_localPlayer);
        }

        private static bool IsLocalInventory(Inventory inventory)
        {
            var player = Player.m_localPlayer;
            return player && inventory != null && ReferenceEquals(inventory, player.GetInventory());
        }

        // -- Counting ---------------------------------------------------------------------------

        [HarmonyPrefix]
        [HarmonyPatch(typeof(Player), "HaveRequirementItems")]
        private static void Player_HaveRequirementItems_Prefix(Player __instance, Recipe piece, bool discover,
            out SupplyScope.Frame __state)
        {
            __state = default;
            if (!Plugin.Active || !CraftPanelVisible) return;
            // Recipes where the player chooses one ingredient keep the vanilla count.
            if (discover || !piece || piece.m_requireOnlyOneIngredient || SupplyScope.Suppressed) return;
            if (!IsLocalPlayer(__instance)) return;
            __state = SupplyScope.Raise(piece);
        }

        [HarmonyFinalizer]
        [HarmonyPatch(typeof(Player), "HaveRequirementItems")]
        private static void Player_HaveRequirementItems_Finalizer(SupplyScope.Frame __state)
        {
            SupplyScope.Lower(__state);
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(Player), nameof(Player.HaveRequirements), typeof(Piece), typeof(Player.RequirementMode))]
        private static void Player_HaveRequirements_Prefix(Player __instance, Piece piece,
            Player.RequirementMode mode, out SupplyScope.Frame __state)
        {
            __state = default;
            if (!Plugin.Active) return;
            if (mode != Player.RequirementMode.CanBuild && mode != Player.RequirementMode.CanAlmostBuild) return;
            if (!piece || SupplyScope.Suppressed || !IsLocalPlayer(__instance) || !__instance.InPlaceMode() || !Plugin.HammerEquipped(__instance)) return;
            __state = SupplyScope.Raise(piece);
        }

        [HarmonyFinalizer]
        [HarmonyPatch(typeof(Player), nameof(Player.HaveRequirements), typeof(Piece), typeof(Player.RequirementMode))]
        private static void Player_HaveRequirements_Finalizer(SupplyScope.Frame __state)
        {
            SupplyScope.Lower(__state);
        }

        // The crafting panel counts each requirement itself, so it follows the check: the same
        // container stock, and the same exclusion of recipes where the player chooses one
        // ingredient.
        [HarmonyPrefix]
        [HarmonyPatch(typeof(InventoryGui), "SetupRequirementList")]
        private static void InventoryGui_SetupRequirementList_Prefix(InventoryGui __instance, Player player,
            out SupplyScope.Frame __state)
        {
            __state = default;
            if (!Plugin.Active || !CraftPanelVisible) return;
            if (!IsLocalPlayer(player) || SupplyScope.Suppressed) return;
            var recipe = SelectedRecipe(__instance);
            if (SessionLog.Detailed && recipe && !ReferenceEquals(recipe, _lastDisplayedRecipe))
            {
                _lastDisplayedRecipe = recipe;
                SessionLog.Write($"recipe-display recipe={recipe.name} available={ChestStatus.Available} choice={recipe.m_requireOnlyOneIngredient}");
            }
            if (!recipe || recipe.m_requireOnlyOneIngredient) return;
            __state = SupplyScope.Raise(recipe);
        }

        [HarmonyFinalizer]
        [HarmonyPatch(typeof(InventoryGui), "SetupRequirementList")]
        private static void InventoryGui_SetupRequirementList_Finalizer(SupplyScope.Frame __state)
        {
            SupplyScope.Lower(__state);
        }

        [HarmonyPrefix]
        [HarmonyPatch(typeof(Hud), "SetupPieceInfo")]
        private static void Hud_SetupPieceInfo_Prefix(Piece piece, out SupplyScope.Frame __state)
        {
            __state = default;
            if (!Plugin.Active) return;
            if (!piece || !Player.m_localPlayer || SupplyScope.Suppressed || !Player.m_localPlayer.InPlaceMode() || !Plugin.HammerEquipped(Player.m_localPlayer)) return;
            __state = SupplyScope.Raise(piece);
        }

        [HarmonyFinalizer]
        [HarmonyPatch(typeof(Hud), "SetupPieceInfo")]
        private static void Hud_SetupPieceInfo_Finalizer(SupplyScope.Frame __state)
        {
            SupplyScope.Lower(__state);
        }

        // The build HUD shows the piece's crafting station in the row after its requirements and
        // writes the station's own text there. That row may have shown a requirement with its
        // stock for an earlier piece, so it gets its own text settings back. The requirement rows
        // before it go through SetupRequirement on every frame and need nothing.
        [HarmonyPostfix]
        [HarmonyPatch(typeof(Hud), "SetupPieceInfo")]
        private static void Hud_SetupPieceInfo_Postfix(Hud __instance, Piece piece, SupplyScope.Frame __state)
        {
            if (!__state.Raised || !piece || !piece.m_craftingStation) return;
            var rows = __instance.m_requirementItems;
            var index = piece.m_resources.Length;
            if (index >= rows.Length || !rows[index]) return;
            var amount = rows[index].transform.Find("res_amount")?.GetComponent<TMP_Text>();
            if (amount) StockText.Restore(amount);
        }

        // The requirement row shows what you carry plus what the containers hold next to the
        // needed amount: the count the game uses for the row's colour. The game writes the
        // amount again on every frame it draws the row, so the stock is appended to that fresh
        // text each time and never accumulates. The containers' part comes from the stock
        // cache, so no container is scanned here. The row's text is kept on one line, shrunk
        // only as far as the row needs; a text that fits at the row's own size is drawn at that
        // size as before. The row keeps that setting until the build HUD makes it a station row
        // or Supply stops.
        [HarmonyPostfix]
        [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.SetupRequirement), typeof(Transform),
            typeof(Piece.Requirement), typeof(Player), typeof(bool), typeof(int), typeof(int))]
        private static void InventoryGui_SetupRequirement_Postfix(Transform elementRoot, Piece.Requirement req,
            Player player, bool __result, bool __runOriginal)
        {
            if (!__runOriginal || !__result || !SupplyScope.Counting || !elementRoot || req == null || !req.m_resItem) return;
            var name = req.m_resItem.m_itemData.m_shared.m_name;
            if (!IsLocalPlayer(player) || !SupplyScope.IsRequirement(name)) return;
            var amount = elementRoot.Find("res_amount")?.GetComponent<TMP_Text>();
            if (!amount) return;
            amount.text = StockText.Compose(amount.text, player.GetInventory().CountItems(name),
                amount.richText);
            StockText.FitOnOneLine(amount);
        }

        // What a craft holds outside the inventory counts as the inventory's own in every count
        // of it, first: the craft hides the containers from its own requirement check, so the
        // check sees the held units and no container stock. Held units exist only while a craft
        // already under way runs, so that part is not gated on Running.
        [HarmonyPostfix]
        [HarmonyPatch(typeof(Inventory), nameof(Inventory.CountItems), typeof(string), typeof(int), typeof(bool))]
        private static void Inventory_CountItems_Postfix(Inventory __instance, string name, int quality,
            bool matchWorldLevel, ref int __result)
        {
            __result += CraftReservations.HeldCount(__instance, name, quality, matchWorldLevel);
            if (!SupplyScope.Counting || name == null) return;
            if (!IsLocalInventory(__instance) || !SupplyScope.IsRequirement(name)) return;
            __result += SupplyContainers.Count(Player.m_localPlayer, name, quality, matchWorldLevel, SupplyScope.Trigger);
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(Inventory), nameof(Inventory.HaveItem), typeof(string), typeof(bool))]
        private static void Inventory_HaveItem_Postfix(Inventory __instance, string name, bool matchWorldLevel,
            ref bool __result)
        {
            if (__result || !SupplyScope.Counting || name == null) return;
            if (!IsLocalInventory(__instance) || !SupplyScope.IsRequirement(name)) return;
            __result = SupplyContainers.Count(Player.m_localPlayer, name, -1, matchWorldLevel, SupplyScope.Trigger) > 0;
        }

        private static Recipe _lastDisplayedRecipe;

        private static Recipe SelectedRecipe(InventoryGui gui)
        {
            if (SelectedRecipeField == null) return null;
            var pair = SelectedRecipeField.GetValue(gui);
            if (pair == null) return null;
            if (_selectedRecipeProperty == null)
                _selectedRecipeProperty = AccessTools.Property(pair.GetType(), "Recipe");
            return _selectedRecipeProperty?.GetValue(pair, null) as Recipe;
        }
    }
}
