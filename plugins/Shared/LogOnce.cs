// Log-once set for our plugins, compiled into each one that links it (linked source, no shared DLL).
// Each key logs once until Reset, which the owner calls per battle so a later battle logs its own
// lines. Bounded: past Max keys it says so once and drops new keys until the next Reset, instead of
// clearing everything and re-logging lines that were already written.
using System.Collections.Generic;
using BepInEx.Logging;

namespace Dow4Shared
{
    internal sealed class LogOnce
    {
        readonly HashSet<string> seen = new();
        readonly int max;
        bool full;

        internal LogOnce(int max = 1024) { this.max = max; }

        // True the first time a key is seen since Reset. Callers build the message only when true.
        internal bool Fresh(string key, ManualLogSource log)
        {
            if (seen.Contains(key)) return false;
            if (seen.Count >= max)
            {
                if (!full) { full = true; log?.LogInfo($"log-once limit ({max}) reached; further one-time lines are dropped until the next battle"); }
                return false;
            }
            seen.Add(key);
            return true;
        }

        internal void Info(ManualLogSource log, string key, string message)
        {
            if (Fresh(key, log)) log.LogInfo(message);
        }

        internal void Reset() { seen.Clear(); full = false; }
    }
}
