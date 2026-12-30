using HarmonyLib;
using UnityEngine;

namespace Homestead
{
    internal static partial class Patches
    {
        [HarmonyPostfix]
        [HarmonyPatch(typeof(Container), nameof(Container.GetHoverText))]
        private static void AppendChestStatus(Container __instance, ref string __result)
        {
            if (Plugin.Active && !string.IsNullOrEmpty(__result) && ChestDiscovery.Supported(__instance))
            {
                var distance = Vector3.Distance(Player.m_localPlayer.transform.position, __instance.transform.position);
                __result += ChestStatus.Hover(distance, ChestStatus.Assess(Player.m_localPlayer, __instance, distance));
            }
        }
    }

    public sealed partial class Plugin
    {
        private GUIStyle chestLabel;

        // A non-interactive label above the inventory and build menu. Keep input with Valheim.
        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || !Active || ChestStatus.Summary == null ||
                !Hud.instance || Hud.IsUserHidden()) return;
            if (!InventoryGui.IsVisible() && !(player.InPlaceMode() && HammerEquipped(player))) return;

            if (chestLabel == null)
                chestLabel = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter };
            var scale = Mathf.Clamp(Screen.height / 1080f, 0.8f, 2f);
            chestLabel.fontSize = Mathf.RoundToInt(16 * scale);
            chestLabel.normal.textColor = ChestStatus.Available > 0
                ? new Color32(184, 242, 172, 255) : new Color32(255, 198, 120, 255);
            var width = Mathf.Min(Screen.width, 460 * scale);
            GUI.Label(new Rect((Screen.width - width) / 2, 8 * scale, width, 52 * scale),
                ChestStatus.Summary, chestLabel);
        }
    }
}
