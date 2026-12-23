using System;
using System.Text.RegularExpressions;

namespace CampaignArmyPainter;

// Named armies in the story campaigns. A force is its 1-based position in Names; the last is everyone else.
internal static partial class Forces
{
    static readonly string[] None = Array.Empty<string>();
    static readonly string[] Orks = { "Guzcutta", "Gorgutz", "Other Orks" };
    static readonly string[] Mechanicus = { "Potentia-Delta-9", "Sek-Ix-23", "Nulpherus-1", "Other" };

    // One mission is spelled c01m_05 in the game's own data.
    static readonly Regex Story = new(@"_(c\d+)m_?\d+_", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    internal static string[] Names(int faction) => faction switch { 2 => Orks, 4 => Mechanicus, _ => None };

    // "c01" for a story mission, else null.
    internal static string Campaign(string scenario)
    {
        var match = Story.Match(scenario ?? "");
        return match.Success ? match.Groups[1].Value.ToLowerInvariant() : null;
    }

    // 0 when the battle or faction has no named forces.
    internal static int Of(string scenario, int slot, int faction)
    {
        int other = Names(faction).Length;
        if (other == 0 || Campaign(scenario) == null) return 0;
        return Armies.TryGetValue(scenario, out var slots) && slots.TryGetValue(slot, out int force) ? force : other;
    }
}
