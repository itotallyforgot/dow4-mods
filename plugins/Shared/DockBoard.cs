// Where each of our mods puts its strip or button, so they never lie on each other. Compiled into every mod
// that links it. The mods share no DLL, so they meet on a dictionary of plain types kept by the process: each
// writes what it shows, and each works out its own place from the same list. No game types.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Dow4Shared
{
    internal static class DockBoard
    {
        // The contract between the mods. A change of meaning needs a new name.
        const string Name = "dow4.mod-dock.v1";

        // Each mod's number is also its place in line: lower is nearer the game's menu button, and higher up.
        internal const int Automations = 10, Cheats = 20, Breakdown = 30;
        internal const int Nothing = 0, Button = 1, Strip = 2;

        // Units of a 1920 x 1080 screen. The game's menu button is about 36 wide, with its frame from 45 off the edge.
        internal const float Size = 36, Pitch = 42, FirstX = 69, FirstY = 25, StripGap = 4;
        internal const int PerRow = 4;
        const long StaleMs = 5000; // a mod that stopped updating frees its place

        // mod -> { what it shows, height, last written }. Key 0 -> { changes so far, mod with its panel open }.
        static Dictionary<int, long[]> Board
        {
            get
            {
                if (AppDomain.CurrentDomain.GetData(Name) is Dictionary<int, long[]> all) return all;
                all = new Dictionary<int, long[]> { [0] = new long[2] };
                AppDomain.CurrentDomain.SetData(Name, all);
                return all;
            }
        }

        // Called on every update while the mod's interface exists, also to say that it shows nothing.
        internal static void Put(int mod, int shows, float height, long now)
        {
            var all = Board;
            long tall = (long)Math.Ceiling(height);
            if (!all.TryGetValue(mod, out var mine)) all[mod] = mine = new long[3];
            if (mine[0] != shows || mine[1] != tall || now - mine[2] > StaleMs) all[0][0]++;
            mine[0] = shows; mine[1] = tall; mine[2] = now;
        }

        // Centre of a button, from the top right corner.
        internal static (float X, float Y) ButtonAt(int mod, long now)
        {
            int n = Before(mod, Button, now).Count();
            return (-FirstX - Pitch * (n % PerRow), -FirstY - Pitch * (n / PerRow));
        }

        // Upper edge of a strip, below the top of the screen.
        internal static float StripTop(int mod, long now) => StripGap + Before(mod, Strip, now).Sum(h => h + StripGap);

        // Where a panel can start: below every strip.
        internal static float BelowStrips(long now) => StripTop(int.MaxValue, now);

        static IEnumerable<long> Before(int mod, int kind, long now)
            => Board.Where(e => e.Key != 0 && e.Key < mod && e.Value[0] == kind && now - e.Value[2] <= StaleMs).Select(e => e.Value[1]);

        // True once after another mod changed the line, so places are right at once instead of at the next update.
        internal static bool Moved(ref long seen)
        {
            long now = Board[0][0];
            if (now == seen) return false;
            seen = now;
            return true;
        }

        // One panel at a time: opening one closes the others.
        internal static void Opened(int mod) { Board[0][1] = mod; Board[0][0]++; }
        internal static bool Replaced(int mod) => Board[0][1] != mod;
    }
}
