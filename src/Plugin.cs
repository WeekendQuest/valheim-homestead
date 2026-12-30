using System;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace Homestead
{
    [BepInPlugin(Id, "Homestead", "0.4.0")]
    [BepInIncompatibility("net.eidee.valheim.automatics")]
    public sealed partial class Plugin : BaseUnityPlugin
    {
        const string Id = "nz.homestead.chests";
        internal static ManualLogSource Log;
        static bool supply, teleporting;
        static string lastMode;
        static float teleportStart;
        internal static int Range;
        static Player player;
        static ZNet session;
        static bool ready;
        Harmony harmony;

        internal static bool Active => ready && player && player == Player.m_localPlayer &&
            session && session == ZNet.instance && supply && !teleporting && !player.IsTeleporting();

        static readonly Func<Humanoid, ItemDrop.ItemData> RightItem =
            AccessTools.MethodDelegate<Func<Humanoid, ItemDrop.ItemData>>(AccessTools.Method(typeof(Humanoid), "GetRightItem"));

        internal static bool HammerEquipped(Player owner) =>
            RightItem(owner)?.m_shared?.m_name == "$item_hammer";

        void Awake()
        {
            Log = Logger;
            ReadConfiguration();
            harmony = new Harmony(Id);
            try
            {
                harmony.CreateClassProcessor(typeof(Patches)).Patch();
                ready = true;
                SessionLog.Write($"ready version={Info.Metadata.Version} range={Range}m");
                Log.LogInfo("Homestead ready. Press F8 to enable nearby chest supply.");
            }
            catch (Exception ex)
            {
                harmony.UnpatchSelf();
                var error = $"Homestead patch failed ({ex.GetType().Name}). Check game and loader versions.";
                SessionLog.Write(error);
                Log.LogError(error);
            }
        }

        void Update()
        {
            if (!ready) return;
            UpdateSession();
            StationSelection.CheckFocus();
            ReportEligibility();
            RefreshPreview();
            if (Input.GetKeyDown(KeyCode.F8)) HandleHotkey();
        }

        private static void UpdateSession()
        {
            if (!ReferenceEquals(player, Player.m_localPlayer) || !ReferenceEquals(session, ZNet.instance))
            {
                Clear();
                SessionLog.Write("player/session changed; supply off, exclusions reset");
                player = Player.m_localPlayer;
                session = ZNet.instance;
            }
            if (player && session && player.IsTeleporting() != teleporting)
            {
                teleporting = !teleporting;
                ChestDiscovery.Reset();
                if (teleporting) teleportStart = Time.realtimeSinceStartup;
                SessionLog.Write(teleporting ? $"teleport start supply={supply}" :
                    $"teleport end supply={supply} elapsedSeconds={Time.realtimeSinceStartup - teleportStart:F2}");
            }
        }

        private static void RefreshPreview()
        {
            var mode = !Active ? "inactive" : InventoryGui.IsVisible() ? "inventory" :
                player.InPlaceMode() && HammerEquipped(player) ? "hammer" : "idle";
            if (mode != lastMode)
            {
                lastMode = mode;
                SessionLog.Write($"mode={mode}");
            }
            if (mode == "inventory" || mode == "hammer") SupplyContainers.Refresh(player, mode);
        }

        private static void HandleHotkey()
        {
            if (!player || !session || teleporting)
            {
                SessionLog.Write("F8 ignored reason=not in world or teleporting");
                return;
            }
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
            if (!supply) StockText.RestoreAll();
            Notify(supply ? $"Nearby chest supply on ({Range} m)" : "Chest supply off");
        }

        static void Notify(string message)
        {
            SessionLog.Write(message);
            player.Message(MessageHud.MessageType.Center, message);
        }

        static void Clear()
        {
            lastMode = null;
            lastEligibility = null;
            nextCheck = 0;
            supply = teleporting = false;
            ChestDiscovery.Reset(true);
            SupplyScope.Reset();
            SupplyTransfer.Abandon();
            Patches.ResetSession();
            StockText.RestoreAll();
        }

        void OnDestroy()
        {
            SessionLog.Write("shutdown");
            SessionLog.Close();
            if (!ready) return;
            ready = false;
            harmony.UnpatchSelf();
            Clear();
        }
    }
}
