using System;
using System.Collections.Generic;

namespace Homestead
{
    internal static class StationInputs
    {
        internal static int Next(IList<string> available, string selected)
        {
            if (available.Count == 0) return -1;
            return (available.IndexOf(selected) + 1) % available.Count;
        }

        internal static string Choose(IEnumerable<string> accepted, Func<string, bool> carried,
            Func<string, bool> stocked, bool kiln, out string reason, string selected = null)
        {
            reason = "backpack";
            foreach (var name in accepted)
                if (carried(name)) return null;

            // A depleted choice stays pinned until the player cycles or leaves the input.
            if (selected != null && !kiln)
            {
                foreach (var name in accepted)
                {
                    if (name != selected || !stocked(name)) continue;
                    reason = "selected";
                    return name;
                }
                reason = "depleted";
                return null;
            }

            string chosen = null;
            foreach (var name in accepted)
            {
                if (kiln && name != "$item_wood") continue;
                if (chosen == name || !stocked(name)) continue;
                if (chosen != null)
                {
                    reason = "ambiguous";
                    return null;
                }
                chosen = name;
            }
            reason = chosen == null ? "no-stock" : "chest";
            return chosen;
        }
    }
}
