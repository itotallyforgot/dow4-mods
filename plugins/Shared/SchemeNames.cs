// Readable names for Army Painter schemes. The game gives its built-in schemes a text key as title, so
// showing the title or the identifier prints codes such as "szarekandynasty". Pure: no game types.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Dow4Shared
{
    internal static class SchemeNames
    {
        internal const string Unnamed = "Unnamed scheme";

        static readonly Dictionary<string, string> BuiltIn = new(StringComparer.OrdinalIgnoreCase)
        {
            ["bloodravens"] = "Blood Ravens", ["darkangels"] = "Dark Angels", ["ultramarines"] = "Ultramarines",
            ["blacktemplars"] = "Black Templars", ["whitescars"] = "White Scars", ["imperialfists"] = "Imperial Fists",
            ["ravenguard"] = "Raven Guard", ["bloodangels"] = "Blood Angels",
            ["badmoons"] = "Bad Moons", ["snakebites"] = "Snakebites", ["evilsunz"] = "Evil Sunz",
            ["goffs"] = "Goffs", ["bloodaxes"] = "Blood Axes", ["deathskulls"] = "Deathskulls",
            ["szarekandynasty"] = "Szarekhan Dynasty", ["sautekhdynasty"] = "Sautekh Dynasty",
            ["mephritdynasty"] = "Mephrit Dynasty", ["nephrekhdynasty"] = "Nephrekh Dynasty",
            ["nihilakhdynasty"] = "Nihilakh Dynasty", ["novokhdynasty"] = "Novokh Dynasty",
            ["mars"] = "Mars", ["metalica"] = "Metalica", ["ryza"] = "Ryza", ["agripinaa"] = "Agripinaa",
            ["lucius"] = "Lucius", ["graia"] = "Graia", ["stygies8"] = "Stygies VIII",
        };

        // The name to show: the player's own title, else the built-in scheme's real name, else a tidied
        // identifier for built-ins we do not know. Never a random identifier. Trimmed, because BepInEx trims
        // values when it reads a cfg, so a title with a space at the end would not be found again.
        internal static string Plain(string id, string title, bool builtIn)
        {
            title = title?.Trim();
            if (!string.IsNullOrEmpty(title) && title != id && !title.Contains('_')) return title;
            if (id != null && BuiltIn.TryGetValue(id, out var name)) return name;
            if (builtIn) return string.IsNullOrEmpty(id) ? Unnamed : Tidy(id);
            return string.IsNullOrEmpty(title) || title == id || IsTextKey(title) ? Unnamed : title.Replace('_', ' ').Trim();
        }

        // "SOME_TEXT_KEY": capitals, digits and underscores only.
        static bool IsTextKey(string s) => s.All(c => c == '_' || char.IsDigit(c) || (c >= 'A' && c <= 'Z'));

        static string Tidy(string id)
        {
            string s = id.Replace('_', ' ').Trim();
            return s.Length == 0 ? Unnamed : char.ToUpperInvariant(s[0]) + s.Substring(1);
        }
    }
}
