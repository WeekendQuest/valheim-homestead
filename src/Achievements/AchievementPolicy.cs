namespace Homestead
{
    internal enum AchievementCompatibility
    {
        HomesteadOnly,
        Vanilla,
        AllowOtherMods
    }

    internal static class AchievementPolicy
    {
        internal static bool CanIgnoreModdedFlag(AchievementCompatibility mode, int pluginCount, bool homesteadLoaded) =>
            homesteadLoaded && pluginCount > 0 &&
            (mode == AchievementCompatibility.AllowOtherMods ||
             (mode == AchievementCompatibility.HomesteadOnly && pluginCount == 1));

        internal static bool EligibleForStats(bool eventCheated, bool profileCheated, bool worldCheated, bool itemCheated) =>
            !eventCheated && !profileCheated && !worldCheated && !itemCheated;
    }
}
