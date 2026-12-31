using System;
using HarmonyLib;
using UnityEngine;

namespace Homestead
{
    internal static partial class Patches
    {
        // Placement: UpdatePlacement is the only caller of TryPlacePiece, and it pays after
        // TryPlacePiece returns without checking again, so the placement's action is opened in
        // the TryPlacePiece prefix and closed when UpdatePlacement returns.
        private static int _placementDepth;
        private static SupplyAction _placementAction;

        // Each move in or out of the inventory makes the game build the placement ghost again, and
        // for a piece placed at a random rotation (crops, saplings) that rolls a new rotation step,
        // so the step the player chose is put back after every move the placement makes.
        private static readonly AccessTools.FieldRef<Player, int> PlaceRotation =
            AccessTools.FieldRefAccess<Player, int>("m_placeRotation");

        private static readonly AccessTools.FieldRef<Player, GameObject> PlacementGhost =
            AccessTools.FieldRefAccess<Player, GameObject>("m_placementGhost");

        [HarmonyPrefix]
        [HarmonyPatch(typeof(Player), "UpdatePlacement")]
        private static void Player_UpdatePlacement_Prefix(Player __instance, out bool __state)
        {
            __state = false;
            if (!Plugin.Active || !IsLocalPlayer(__instance)) return;
            if (!__instance.InPlaceMode() || !Plugin.HammerEquipped(__instance)) return;
            _placementDepth++;
            __state = true;
        }

        [HarmonyFinalizer]
        [HarmonyPatch(typeof(Player), "UpdatePlacement")]
        private static void Player_UpdatePlacement_Finalizer(Exception __exception, bool __state)
        {
            // As with crafting, an exception between the placement and vanilla's payment is
            // vanilla's own window; the items taken stay in the inventory.
            if (!__state) return;
            if (SessionLog.Enabled && __exception != null) SessionLog.Write($"placement-error {__exception.GetType().Name}");
            if (_placementDepth > 0) _placementDepth--;
            if (_placementDepth > 0) return;
            var action = _placementAction;
            _placementAction = null;
            // Read as vanilla left it, after it placed and paid when it did, so a step vanilla
            // rolled for the next piece stays.
            var player = action?.Player;
            var rotation = player ? PlaceRotation(player) : 0;
            try
            {
                SupplyTransfer.End(action, __exception == null);
            }
            finally
            {
                if (player) PlaceRotation(player) = rotation;
            }
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(Player), nameof(Player.TryPlacePiece))]
        private static void Player_TryPlacePiece_Postfix(Player __instance, bool __result)
        {
            if (_placementAction != null && IsLocalPlayer(__instance))
                SessionLog.Placement(_placementAction.TraceId, __result);
        }

        // The piece is placed inside TryPlacePiece and paid for after it returns, with no second
        // check, so the whole cost is secured here: take what the inventory is missing, and refuse
        // the placement when anything is still missing.
        [HarmonyPrefix]
        [HarmonyPatch(typeof(Player), nameof(Player.TryPlacePiece))]
        private static bool Player_TryPlacePiece_Prefix(Player __instance, Piece piece, ref bool __result,
            bool ___m_noPlacementCost)
        {
            if (!Plugin.Active || _placementDepth == 0 || _placementAction != null) return true;
            if (!piece || !IsLocalPlayer(__instance) || ___m_noPlacementCost) return true;
            if (ZoneSystem.instance && ZoneSystem.instance.GetGlobalKey(piece.FreeBuildKey())) return true;

            var inventory = __instance.GetInventory();
            var missing = false;
            foreach (var requirement in piece.m_resources)
            {
                if (!requirement.m_resItem || requirement.GetAmount(0) <= 0) continue;
                if (SupplyTransfer.CountRaw(inventory, requirement.m_resItem.m_itemData.m_shared.m_name, -1) <
                    requirement.GetAmount(0)) missing = true;
            }
            if (!missing) return true;

            // Vanilla poses the ghost from the rotation step after this prefix, so the step the
            // player chose is put back before then, whether the cost is secured or not. A ghost
            // built again stands at the player, and vanilla measures the distance to other
            // station extensions and required connections from the ghost before it moves it to the
            // aimed spot, so the ghost gets its pose back too.
            var rotation = PlaceRotation(__instance);
            var ghost = PlacementGhost(__instance);
            var pose = ghost ? new Pose(ghost.transform.position, ghost.transform.rotation) : (Pose?)null;
            try
            {
                var action = SupplyTransfer.Begin(__instance, SessionLog.Enabled ? $"build piece={piece.name}" : null);
                if (action == null)
                {
                    __result = false;
                    return false;
                }
                // Published before anything moves, so an exception still reaches the finalizer.
                _placementAction = action;
                if (BuildingSupply.EnsurePieceRequirements(action, piece)) return true;

                SessionLog.Placement(action.TraceId, false);
                SupplyTransfer.ShowShortage(action);
                _placementAction = null;
                SupplyTransfer.End(action, true);
                __result = false;
                return false;
            }
            finally
            {
                PlaceRotation(__instance) = rotation;
                var current = PlacementGhost(__instance);
                if (pose.HasValue && current)
                    current.transform.SetPositionAndRotation(pose.Value.position, pose.Value.rotation);
            }
        }
    }
}
