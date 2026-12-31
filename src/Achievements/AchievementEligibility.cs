using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace Homestead
{
    public sealed partial class Plugin
    {
        private static AchievementCompatibility compatibility;
        private static bool? lastEligibility;
        private static float nextCheck;

        internal static bool CanIgnoreModdedFlag => ready && compatibility != AchievementCompatibility.Vanilla &&
            AchievementPolicy.CanIgnoreModdedFlag(compatibility, Chainloader.PluginInfos.Count,
                Chainloader.PluginInfos.ContainsKey(Id));

        private static void ResetEligibilityReport()
        {
            lastEligibility = null;
            nextCheck = 0;
        }

        private static void ReportEligibility()
        {
            var now = Time.unscaledTime;
            if (now < nextCheck) return;
            nextCheck = now + 2;
            if (!Game.instance) return;
            if (Game.instance.GetPlayerProfile() == null || player.GetInventory() == null) return;
            bool eligible = Achievements.CanGetAchievements(false);
            if (eligible == lastEligibility) return;
            lastEligibility = eligible;
            var message = $"achievements eligible={eligible} modded={Game.isModded} compatibility={compatibility} canIgnoreModdedFlag={CanIgnoreModdedFlag}";
            SessionLog.Write(message);
        }
    }

    internal static partial class Patches
    {
        private static World checkedWorld;
        private static int checkedFrame = -1;
        private static bool worldCheated;

        // IsWorldCheated reads server options. Match vanilla's per-frame cache for this check only.
        private static bool BlockedWorld()
        {
            var world = ZNet.World;
            if (world == null) return true;
            if (checkedFrame != Time.frameCount || !ReferenceEquals(checkedWorld, world))
            {
                worldCheated = Achievements.IsWorldCheated();
                checkedWorld = world;
                checkedFrame = Time.frameCount;
            }
            return worldCheated;
        }

        // Scope the exception to the stat gate. Leave the loader flag and all other cheat checks intact.
        [HarmonyPostfix]
        [HarmonyPatch(typeof(Achievements), nameof(Achievements.CanGetAchievements), typeof(bool))]
        private static void CheckEligibility(bool __0, bool __runOriginal, ref bool __result)
        {
            if (__result || !__runOriginal || __0 || !Game.isModded || !Plugin.CanIgnoreModdedFlag) return;
            var local = Player.m_localPlayer;
            if (!local || !Game.instance || !ZNet.instance) return;
            var profile = Game.instance.GetPlayerProfile();
            var pack = local.GetInventory();
            if (profile == null || pack == null) return;
            __result = AchievementPolicy.EligibleForStats(__0, profile.m_usedCheats,
                BlockedWorld(), pack.AnyCheatedItem());
        }
    }
}
