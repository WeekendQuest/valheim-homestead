using System;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace Homestead
{
    [BepInPlugin(Id, "Homestead", "0.4.1")]
    [BepInIncompatibility("net.eidee.valheim.automatics")]
    public sealed partial class Plugin : BaseUnityPlugin
    {
        const string Id = "nz.homestead.chests";
        internal static ManualLogSource Log;
        internal static int Range;
        static bool ready;
        Harmony harmony;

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
                if (SessionLog.Enabled)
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

        void OnDestroy()
        {
            SessionLog.Write("shutdown");
            SessionLog.Close();
            if (!ready) return;
            ready = false;
            harmony.UnpatchSelf();
            Clear();
            if (overlay) Destroy(overlay);
        }
    }
}
