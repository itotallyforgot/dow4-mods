// The strongest hits one squad took, oldest first. A model that dies without a killing hit of its own gets the squad's
// strongest hit of that moment as its death, weapon and all, so the killer is the one who dealt that hit.
using System.Collections.Generic;

namespace BattleBreakdown;

sealed class Blows
{
    internal sealed record Blow(int Tick, int By, string Weapon, string Ability, string Cause);

    const int Most = 256; // a hero under fire all match must not grow without end
    readonly List<Blow> all = new();

    internal void Add(int tick, int by, string weapon, string ability, string cause)
    {
        if (all.Count >= Most) all.RemoveRange(0, Most / 2);
        all.Add(new Blow(tick, by, Plain(weapon), Plain(ability), cause));
    }

    // The latest one up to that tick with the weapon and ability of the death. A death that names neither takes the latest.
    internal Blow Behind(int tick, string weapon, string ability)
    {
        weapon = Plain(weapon); ability = Plain(ability);
        Blow latest = null;
        for (int i = all.Count - 1; i >= 0; i--)
        {
            var b = all[i];
            if (b.Tick > tick) continue;
            if (b.Weapon == weapon && b.Ability == ability) return b;
            latest ??= b;
        }
        return weapon == null && ability == null ? latest : null;
    }

    static string Plain(string s) => string.IsNullOrEmpty(s) ? null : s;
}
