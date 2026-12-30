using BepInEx;
using UnityEngine;

namespace Homestead
{
    public sealed partial class Plugin
    {
        private void ReadConfiguration()
        {
            SessionLog.Verbose = Config.Bind("Diagnostics", "Verbose", true,
                "Include discovery, preview and station details for in-game testing").Value;
            if (Config.Bind("Diagnostics", "SessionLogs", false, "Local transfer log per launch").Value)
                SessionLog.Open(System.IO.Path.Combine(Paths.BepInExRootPath, "HomesteadLogs"), s => Log.LogWarning(s));
            Range = Mathf.Clamp(Config.Bind("Supply", "RangeMetres", 10, "Chest range from player, 1–20 m").Value, 1, 20);
            allowAchievements = Config.Bind("Achievements", "AllowHomesteadOnly", true,
                "Allow clean achievement progress with Homestead as the only BepInEx plugin").Value;
        }
    }
}
