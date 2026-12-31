using UnityEngine;

namespace Homestead
{
    public sealed partial class Plugin
    {
        static bool supply, teleporting;
        string lastMode;
        ChestOverlay overlay;
        static float teleportStart;
        static Player player;
        static ZNet session;

        internal static bool Active => supply && ready && !teleporting && player && player == Player.m_localPlayer &&
            session && session == ZNet.instance && !player.IsTeleporting();

        void Update()
        {
            if (!ready) return;
            // Track session boundaries even while off so exclusions never cross worlds.
            if (!ReferenceEquals(player, Player.m_localPlayer) || !ReferenceEquals(session, ZNet.instance))
            {
                Clear();
                SessionLog.Write("player/session changed; supply off, exclusions reset");
                player = Player.m_localPlayer;
                session = ZNet.instance;
            }
            var pressed = Input.GetKeyDown(KeyCode.F8);
            if (!supply && !pressed) return;
            if (!player || !session)
            {
                SetMode("inactive");
                return;
            }
            var travelling = player.IsTeleporting();
            if (supply && travelling != teleporting) UpdateTravel(travelling);
            if (travelling)
            {
                SetMode("inactive");
                return;
            }
            if (pressed) HandleHotkey();
            if (!supply) return;
            StationSelection.CheckFocus();
            if (SessionLog.Enabled) ReportEligibility();
            var mode = InventoryGui.IsVisible() ? "inventory" :
                player.InPlaceMode() && HammerEquipped(player) ? "hammer" : "idle";
            SetMode(mode);
            if (mode != "idle") SupplyContainers.Refresh(player, mode);
        }

        private static void UpdateTravel(bool travelling)
        {
            teleporting = travelling;
            ChestDiscovery.Reset();
            if (!SessionLog.Enabled) return;
            if (teleporting) teleportStart = Time.realtimeSinceStartup;
            SessionLog.Write(teleporting ? "teleport start supply=True" :
                $"teleport end supply=True elapsedSeconds={Time.realtimeSinceStartup - teleportStart:F2}", flush: true);
        }

        private void SetMode(string mode)
        {
            if (mode == lastMode) return;
            lastMode = mode;
            if (SessionLog.Enabled) SessionLog.Write($"mode={mode}");
            // Unity only needs to dispatch GUI events while a preview can be seen.
            var visible = mode == "inventory" || mode == "hammer";
            if (visible && !overlay) overlay = gameObject.AddComponent<ChestOverlay>();
            if (overlay) overlay.enabled = visible;
        }

        private void HandleHotkey()
        {
            if (InventoryGui.IsVisible())
            {
                Notify("F8 ignored. Close the inventory or chest first.");
                return;
            }

            if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
            {
                ChestDiscovery.Reset(true);
                Notify("Chest exclusions cleared");
                return;
            }
            if (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl))
            {
                var hover = player.GetHoverObject();
                var chest = hover ? hover.GetComponentInParent<Container>() : null;
                Notify(ChestDiscovery.Toggle(chest));
                return;
            }
            supply = !supply;
            ChestDiscovery.Reset();
            if (!supply)
            {
                SetMode("inactive");
                StockText.RestoreAll();
            }
            Notify(supply ? $"Nearby chest supply on ({Range} m)" : "Chest supply off");
        }

        static void Notify(string message)
        {
            SessionLog.Write(message, flush: true);
            player.Message(MessageHud.MessageType.Center, message);
        }

        void Clear()
        {
            SetMode("inactive");
            ResetEligibilityReport();
            supply = teleporting = false;
            ChestDiscovery.Reset(true);
            SupplyScope.Reset();
            SupplyTransfer.Abandon();
            Patches.ResetSession();
            StockText.RestoreAll();
        }
    }
}
