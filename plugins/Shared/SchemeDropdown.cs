// Binds a cfg setting as a dropdown of scheme names. BepInEx fixes a setting's allowed values when it is
// bound and resets anything else, so a changed scheme list needs a re-bind that carries the choice over.
using System;
using System.Collections.Generic;
using BepInEx.Configuration;

namespace Dow4Shared
{
    internal static class SchemeDropdown
    {
        // Choices whose scheme was not in the list; put back if it returns in the same session.
        static readonly Dictionary<ConfigDefinition, string> Missing = new();

        // upgrade: turns a value saved by an older version into one of labels, or null.
        internal static ConfigEntry<string> Bind(ConfigFile file, ConfigDefinition def, ConfigEntry<string> old, string fallback,
            List<string> labels, Func<string, string> upgrade, Func<AcceptableValueBase, ConfigDescription> describe)
        {
            // First bind of the session: read what is saved without a list, so nothing is reset yet.
            string keep = (old ?? file.Bind(def, fallback)).Value;
            file.Remove(def);
            if (keep == fallback && Missing.TryGetValue(def, out var earlier)) keep = earlier;
            string use = labels.Contains(keep) ? keep : upgrade(keep);
            if (use == null) Missing[def] = keep; else Missing.Remove(def);
            var e = file.Bind(def, fallback, describe(new AcceptableValueList<string>(labels.ToArray())));
            if (use != null && e.Value != use) e.Value = use;
            return e;
        }
    }
}
