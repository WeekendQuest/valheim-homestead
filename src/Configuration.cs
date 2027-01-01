using BepInEx;
using BepInEx.Configuration;
using UnityEngine;

namespace Homestead
{
    public sealed partial class Plugin
    {
        private void ReadConfiguration()
        {
            var detailed = Config.Bind("Diagnostics", "Verbose", false,
                "Include discovery, preview and station details for in-game testing").Value;
            if (Config.Bind("Diagnostics", "SessionLogs", false, "Local transfer log per launch").Value)
                SessionLog.Open(System.IO.Path.Combine(Paths.BepInExRootPath, "HomesteadLogs"), s => Log.LogWarning(s), detailed);
            Range = Mathf.Clamp(Config.Bind("Supply", "RangeMetres", 10, "Storage range from player, 1–20 m").Value, 1, 20);
            compatibility = AchievementSettings.Read(Config);
        }
    }

    internal static class AchievementSettings
    {
        internal static AchievementCompatibility Read(ConfigFile config)
        {
            // BepInEx exposes saved values when bound. Consume the old key without
            // writing it to fresh configs. An explicit Compatibility always wins.
            var autoSave = config.SaveOnConfigSet;
            config.SaveOnConfigSet = false;
            bool legacyEnabled;
            try
            {
                var legacy = config.Bind("Achievements", "AllowHomesteadOnly", true, "");
                legacyEnabled = legacy.Value;
                config.Remove(legacy.Definition);
            }
            finally { config.SaveOnConfigSet = autoSave; }

            var fallback = legacyEnabled ? AchievementCompatibility.HomesteadOnly : AchievementCompatibility.Vanilla;
            return config.Bind("Achievements", "Compatibility", fallback,
                "Vanilla leaves eligibility to Valheim. HomesteadOnly ignores the modded flag only when Homestead is the sole plugin. AllowOtherMods extends this to other plugins. Cheat checks still apply.").Value;
        }
    }
}
