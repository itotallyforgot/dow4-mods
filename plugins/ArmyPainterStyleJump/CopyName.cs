// Pure logic for "Duplicate scheme" (SchemeCopy.cs): the copy's name and when the duplicate is offered.
// No game or Unity types, so ArmyPainterStyleJump.Checks compiles and tests it.
using System;
using System.Collections.Generic;
using System.Linq;

namespace ArmyPainterStyleJump;

static class CopyName
{
    // The game sets no length on a scheme name in code (the rename field's limit, if any, is in the UI
    // asset). 32 is our cap; a longer original keeps its own length so it is never cut harder than needed.
    internal const int MaxLength = 32;
    const string Word = "copy";

    // "Ultramarines copy 3" -> "Ultramarines", so a copy of a copy is "Ultramarines copy 2", not "... copy copy".
    internal static string Base(string name)
    {
        var s = (name ?? "").Trim();
        var parts = s.Split(' ');
        int n = parts.Length;
        if (n >= 3 && parts[n - 2].Equals(Word, StringComparison.OrdinalIgnoreCase) && int.TryParse(parts[n - 1], out var k) && k >= 2)
            n -= 2;
        else if (n >= 2 && parts[n - 1].Equals(Word, StringComparison.OrdinalIgnoreCase))
            n -= 1;
        return string.Join(" ", parts, 0, n).Trim();
    }

    // "<name> copy", then "<name> copy 2", 3, ... skipping names a saved scheme already has (any case).
    // The name part is shortened so the result fits max(MaxLength, original length).
    internal static string Next(string name, IEnumerable<string> taken)
    {
        var b = Base(name);
        if (b.Length == 0) b = "Scheme";
        int limit = Math.Max(MaxLength, (name ?? "").Trim().Length);
        var used = new HashSet<string>((taken ?? Enumerable.Empty<string>()).Where(t => t != null).Select(t => t.Trim()), StringComparer.OrdinalIgnoreCase);
        for (int i = 1; ; i++)
        {
            var tail = i == 1 ? " " + Word : $" {Word} {i}";
            var head = b.Length + tail.Length <= limit ? b : b.Substring(0, Math.Max(1, limit - tail.Length)).TrimEnd();
            var c = head + tail;
            if (!used.Contains(c)) return c;
        }
    }

    // Offered exactly where the game shows its own Edit Scheme button: not while editing, in the Base (0)
    // or Advanced (1) editor, on one of the player's own schemes (official ones already get a copy).
    internal static bool Offered(bool editing, int editorMode, bool official, bool gameShowsEdit)
        => !editing && (editorMode == 0 || editorMode == 1) && !official && gameShowsEdit;
}
