// Rules of the style import: what counts as already here, what gets ticked, how many fit, which styles
// are unused and when an import can still be undone. No Unity types, so ArmyPainterStyleJump.Checks can run it.
using System;
using System.Collections.Generic;

namespace ArmyPainterStyleJump;

enum StyleState { New, Same, Differs }

static class ImportMath
{
    internal const int MaxStyles = 128; // the game's New Style button greys out here; the list itself has no check

    // Colours and sliders are saved as they are, so this only has to absorb rounding in scheme codes.
    const float Near = 0.0025f;

    internal static bool SameLook(float[] a, string detailA, float[] b, string detailB)
    {
        if (a.Length != b.Length || (detailA ?? "") != (detailB ?? "")) return false;
        for (int i = 0; i < a.Length; i++) if (!(MathF.Abs(a[i] - b[i]) <= Near)) return false;
        return true;
    }

    internal static StyleState State(bool here, bool sameLook) => !here ? StyleState.New : sameLook ? StyleState.Same : StyleState.Differs;

    // A style that is here but differs was probably changed on purpose, so replacing it takes a tick.
    internal static bool TickedAtFirst(StyleState s) => s == StyleState.New;

    internal static string Describe(StyleState s) => s switch
    {
        StyleState.Same => "already here",
        StyleState.Differs => "already here, differs",
        _ => "not in this scheme",
    };

    // Own faction first, then by faction, then by name, then in the order found.
    internal static int CompareSources((bool own, string faction, string name, int index) a, (bool own, string faction, string name, int index) b)
    {
        int c = b.own.CompareTo(a.own);
        if (c == 0) c = string.Compare(a.faction, b.faction, StringComparison.OrdinalIgnoreCase);
        if (c == 0) c = string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase);
        return c != 0 ? c : a.index.CompareTo(b.index);
    }

    // The scheme being edited is a copy, so it is recognised by its identifier as well.
    internal static bool CanBeSource(bool sameObject, string id, string editedId, int styles)
        => !sameObject && styles > 0 && (string.IsNullOrEmpty(id) || id != editedId);

    internal static int Turn(int at, int by, int count) => count < 1 ? 0 : ((at + by) % count + count) % count;

    // What pressing Add does with the ticked rows, in their order. Updates need no room.
    internal static (List<int> add, List<int> update, int over) Plan(IReadOnlyList<StyleState> states, Func<int, bool> ticked, int stylesHere)
    {
        var add = new List<int>();
        var update = new List<int>();
        int over = 0, room = Math.Max(0, MaxStyles - stylesHere);
        for (int i = 0; i < states.Count; i++)
        {
            if (!ticked(i) || states[i] == StyleState.Same) continue;
            if (states[i] == StyleState.Differs) update.Add(i);
            else if (add.Count < room) add.Add(i);
            else over++;
        }
        return (add, update, over);
    }

    // First row of every id: one scheme listing an id twice must not become two styles here.
    internal static List<int> FirstOfEach(IReadOnlyList<string> ids)
    {
        var seen = new HashSet<string>();
        var rows = new List<int>();
        for (int i = 0; i < ids.Count; i++) if (!string.IsNullOrEmpty(ids[i]) && seen.Add(ids[i])) rows.Add(i);
        return rows;
    }

    internal static List<int> Unused(IReadOnlyList<string> ids, ICollection<string> used)
    {
        var rows = new List<int>();
        for (int i = 0; i < ids.Count; i++) if (!string.IsNullOrEmpty(ids[i]) && !used.Contains(ids[i])) rows.Add(i);
        return rows;
    }

    // Once any of these fails the undo is dropped for good, so coming back to a unit does not revive it.
    internal static bool CanUndo(bool editing, bool sameScheme, bool sameUnit, bool stylesStillThere)
        => editing && sameScheme && sameUnit && stylesStillThere;

    static string Count(int n, string one) => n == 1 ? $"1 {one}" : $"{n} {one}s";

    internal static string AddLabel(int add, int update, bool colours)
    {
        string what = add > 0 && update > 0 ? $"Add {add}, update {update}" : update > 0 ? $"Update {Count(update, "style")}" : add > 0 ? $"Add {Count(add, "style")}" : "";
        if (!colours) return what == "" ? "Nothing ticked" : what;
        return what == "" ? "Bring main colours" : what + " + colours";
    }

    internal static string Report(int add, int update, int colours, int over)
    {
        var parts = new List<string>();
        if (add > 0) parts.Add($"Added {Count(add, "style")}");
        if (update > 0) parts.Add($"Updated {Count(update, "style")}");
        if (colours > 0) parts.Add($"Changed {Count(colours, "main colour")}");
        if (over > 0) parts.Add($"{over} did not fit (a scheme holds {MaxStyles})");
        return parts.Count == 0 ? "Nothing to bring over" : string.Join(". ", parts);
    }

    internal static string FactionName(string id) => id switch
    {
        "SpaceMarine" => "Space Marines",
        "Ork" => "Orks",
        "Necron" => "Necrons",
        "AdeptusMechanicus" => "Adeptus Mechanicus",
        "ImperialGuard" => "Imperial Guard",
        _ => id ?? "",
    };
}
