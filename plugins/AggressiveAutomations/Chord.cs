// A key with its modifiers, as written in the settings: "Ctrl+F10". No game types, so the checks can run it.
using System;

namespace AggressiveAutomations;

sealed class Chord
{
    internal string Key;
    internal bool Ctrl, Shift, Alt;

    // Null when no key is meant or it cannot be read. Whether the key itself exists is for the caller.
    internal static Chord Read(string text)
    {
        var parts = (text ?? "").Split('+', StringSplitOptions.TrimEntries);
        var c = new Chord { Key = parts[^1] };
        if (c.Key.Length == 0 || Is(c.Key, "None") || c.Modifier(c.Key)) return null;
        for (int i = 0; i < parts.Length - 1; i++) if (!c.Modifier(parts[i])) return null;
        return c;
    }

    // Exactly these modifiers: Ctrl+F10 must not answer to Ctrl+Shift+F10, which another mod may use.
    internal bool Held(bool ctrl, bool shift, bool alt) => ctrl == Ctrl && shift == Shift && alt == Alt;

    bool Modifier(string s)
    {
        if (Is(s, "Ctrl")) return Ctrl = true;
        if (Is(s, "Shift")) return Shift = true;
        return Is(s, "Alt") && (Alt = true);
    }

    static bool Is(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
