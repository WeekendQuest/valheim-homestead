using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace Homestead
{
    public sealed partial class Plugin
    {
        private static bool allowAchievements;
        private static bool? lastEligibility;
        private static float nextCheck;

        internal static bool OnlyHomestead => ready && allowAchievements &&
            Chainloader.PluginInfos.Count == 1 && Chainloader.PluginInfos.ContainsKey(Id);

        private static void ReportEligibility()
        {
            if (!player || !session || !Game.instance || Time.unscaledTime < nextCheck) return;
            if (Game.instance.GetPlayerProfile() == null || player.GetInventory() == null) return;
            nextCheck = Time.unscaledTime + 2;
            bool eligible = Achievements.CanGetAchievements(false);
            if (eligible == lastEligibility) return;
            lastEligibility = eligible;
            var message = $"achievements eligible={eligible} modded={Game.isModded} homesteadOnly={OnlyHomestead}";
            SessionLog.Write(message);
            Log.LogInfo(message);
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
            if (__result || !__runOriginal || __0 || !Game.isModded || !Plugin.OnlyHomestead) return;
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
