namespace Homestead
{
    internal static class AchievementPolicy
    {
        internal static bool EligibleForStats(bool eventCheated, bool profileCheated, bool worldCheated, bool itemCheated) =>
            !eventCheated && !profileCheated && !worldCheated && !itemCheated;
    }
}
