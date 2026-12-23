// The words a colour setting is stored and shown as, and what each one means. The list is Artificial
// Colours' own (Logic.Labels), so both mods read the same; enemies and allies have two choices more.
// Pure, covered by ConquestColours.Checks.
using System;
using System.Collections.Generic;
using ArtificialColours;

namespace ConquestColours
{
    internal static class Choices
    {
        internal const string SamePaint = "Same as your paint";

        // mine: your own army. idOf maps every scheme name in the list to its identifier.
        internal static List<string> Labels(bool mine, IReadOnlyList<SchemeInfo> schemes, Dictionary<string, string> idOf)
            => mine ? Logic.Labels(Role.You, schemes, idOf)
                    : Logic.Labels(Role.Enemy, schemes, idOf, Logic.Painter, SamePaint);

        // Unknown names (renamed or deleted schemes) read as Default.
        internal static ForceSetting Parse(string label, IReadOnlyDictionary<string, string> idOf) => label switch
        {
            Logic.Painter => new ForceSetting(PaintMode.Selection, null),
            SamePaint => new ForceSetting(PaintMode.YourPaint, null),
            _ => Logic.Parse(label, Role.Enemy, idOf).Setting,
        };

        // The name for a setting, or null when its scheme is not in the list.
        internal static string Format(ForceSetting s, IReadOnlyDictionary<string, string> idOf)
        {
            switch (s.Mode)
            {
                case PaintMode.Selection: return Logic.Painter;
                case PaintMode.YourPaint: return SamePaint;
                case PaintMode.Random: return Logic.Random;
                case PaintMode.RandomCustom: return Logic.RandomMine;
                case PaintMode.Default: return Logic.Default;
            }
            foreach (var kv in idOf) if (kv.Value == s.SchemeId) return kv.Key;
            return null;
        }

        // The next or previous name in the list, wrapping both ways.
        internal static string Step(IReadOnlyList<string> labels, string current, int by)
        {
            int at = 0;
            for (int i = 0; i < labels.Count; i++) if (labels[i] == current) { at = i; break; }
            return labels[((at + by) % labels.Count + labels.Count) % labels.Count];
        }

        // 0.1.x kept one setting for AI allies, whatever faction they were. A scheme belongs to one faction,
        // so it goes to the faction that has it (null for the others); the other choices go to all.
        internal static string OldAllies(string saved, IReadOnlyDictionary<string, string> idOf)
            => Format(ForceSetting.Parse(saved), idOf);

        internal static string FactionName(int faction) => Logic.FactionName(faction);

        // Names of Planetary Conquest's stock armies; null for armies added by faction mods.
        internal static string ArmyName(int army) => army switch
        {
            11 => "Space Marines (Second Company)",
            12 => "Orks (Freebooterz)",
            13 => "Necrons (Rival Dynasty)",
            14 => "Adeptus Mechanicus (Rogue Forge)",
            >= 1 and <= 4 => Logic.FactionName(army),
            _ => null,
        };
    }
}
