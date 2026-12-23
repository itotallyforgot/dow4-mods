// The setting that picks what a mod shows during a battle: a strip, a button or nothing.
using System;
using System.IO;
using System.Text.RegularExpressions;
using BepInEx.Configuration;

namespace Dow4Shared
{
    internal static class DockChoice
    {
        internal const string Strip = "Strip", Button = "Button", Hidden = "Hidden";
        internal static readonly string[] All = { Strip, Button, Hidden };

        internal static string Next(string now) => All[(Array.IndexOf(All, now) + 1) % All.Length];

        // was: the on/off setting this replaces. Switched off there and not chosen here yet means Hidden.
        internal static ConfigEntry<string> Bind(ConfigFile file, string section, string key, string otherwise, ConfigDescription text, string was = null)
        {
            string old = was != null && File.Exists(file.ConfigFilePath) ? File.ReadAllText(file.ConfigFilePath) : "";
            bool off = Regex.IsMatch(old, $@"(?mi)^{was}\s*=\s*false") && !Regex.IsMatch(old, $@"(?m)^{key}\s*=");
            var entry = file.Bind(section, key, otherwise, text);
            if (off) entry.Value = Hidden;
            return entry;
        }
    }
}
