// Our settings in BepInEx/config/dow4.conquestcolours.cfg, laid out as in Artificial Colours: one dropdown
// per faction for Your army and AI allies, and one per army for Enemies. They hold the names in Choices.
// The names exist only once the game's Army Painter service is up, so settings are bound late (first
// main-menu frame) and re-bound when a faction's scheme list changes. Versions before 0.2.0 stored
// identifiers ("Scheme:uKshSu...") under other keys; those are carried over once and then removed.
using System;
using System.Collections.Generic;
using System.Linq;
using ArtificialColours;
using BepInEx.Configuration;
using Dow4Shared;
using UnityEngine;

namespace ConquestColours;

internal static class Settings
{
    const string You = "Your army", Allies = "AI allies", Enemies = "Enemies";
    const string OldRivals = "Rival forces", OldAlliesKey = "Allies";
    const string Common = " Random (my schemes) uses only your own saved or Advanced schemes. (preset) marks the game's built-in schemes.";
    static readonly Dictionary<string, int> CategoryOrder = new() { [You] = 30, [Allies] = 20, [Enemies] = 10 };

    sealed class Row
    {
        internal ConfigEntry<string> Entry;
        internal List<string> Labels;
        internal Dictionary<string, string> IdOf;
    }

    static Plugin plugin;
    static ConfigFile file;
    static readonly Dictionary<(string Section, int Army), Row> Rows = new();
    static readonly Dictionary<int, string> Signatures = new();
    static readonly Dictionary<ConfigDefinition, string> Old = new(); // saved by 0.1.x, not carried over yet
    static float refreshedAt = -100f;
    static bool binding;

    internal static void Init(Plugin owner)
    {
        plugin = owner;
        file = owner.Config;
        ReadOld();
        file.SettingChanged += (_, _) => Changed();
    }

    // A dropdown changed, on our page or in MCM: repaint the map if a campaign is open.
    static void Changed()
    {
        Paint.Invalidate();
        if (binding) return;
        try { if (Pc.Current() != null) Pc.ClearFigures(); }
        catch (Exception e) { if (Plugin.Fresh("repaint")) Plugin.L.LogInfo($"Map not repainted after a settings change ({e.Message})."); }
    }

    // force: an Army value, Picks.AllySlot or Picks.YouSlot. The last two follow the faction you play.
    static Row RowOf(int force)
    {
        if (file == null) return null;
        if (Rows.Count == 0) Refresh(true);
        if (force > 0) return Find(Enemies, force);
        var c = Pc.Current();
        return c == null ? null : Find(force == Picks.YouSlot ? You : Allies, Picks.FactionOf(Pc.Player(c)));
    }

    static Row Find(string section, int army) => Rows.TryGetValue((section, army), out var r) ? r : null;
    static ForceSetting Read(Row r) => r == null ? ForceSetting.Default : Choices.Parse(r.Entry.Value, r.IdOf);

    internal static ForceSetting For(int force) => Read(RowOf(force));
    internal static ForceSetting Yours(int faction) => Read(Find(You, faction));
    internal static bool Has(int force) => RowOf(force) != null;
    internal static string Label(int force) => RowOf(force)?.Entry.Value ?? Logic.Default;

    internal static void Step(int force, int by)
    {
        var r = RowOf(force);
        if (r != null) r.Entry.Value = Choices.Step(r.Labels, r.Entry.Value, by); // SettingChanged repaints
    }

    // Builds or re-binds the dropdowns. Cheap when nothing changed; checks at most every 10 s unless forced.
    internal static void Refresh(bool force)
    {
        if (file == null || binding || (!force && Time.unscaledTime - refreshedAt < 10f)) return;
        refreshedAt = Time.unscaledTime;
        bool changed = false;
        binding = true;
        try
        {
            foreach (int f in Factions())
            {
                var schemes = Paint.SchemesOf(f);
                if (schemes.Count == 0) continue; // service not up yet, or the faction has no Army Painter schemes
                string sig = string.Join("\n", schemes.Select(s => s.Id + "\t" + Logic.LabelOf(s)));
                if (Signatures.TryGetValue(f, out var had) && had == sig) continue;
                string name = Choices.FactionName(f) ?? Pc.GameName(f);
                int order = 100 - 10 * f;
                Bind(You, f, name, order, schemes,
                    $"Your army's colours when you play {name} in Planetary Conquest. Default uses its row under Your paint on Planetary Conquest's Settings > Army > Paint, or your Army Painter selection when that row is on The game's choice. Random gives a new random scheme every battle.");
                Bind(Allies, f, name, order, schemes,
                    $"Colours for the computer-controlled allies who fight beside you when you play {name} (allies are always your own faction). Default leaves them to Planetary Conquest. Army Painter selection is the scheme selected for {name} in the Army Painter. Random picks once per campaign.");
                foreach (int army in f <= 4 ? new[] { f, f + 10 } : new[] { f })
                {
                    string enemy = Choices.ArmyName(army) ?? name;
                    Bind(Enemies, army, enemy, army == f ? order : order - 1, schemes,
                        $"Colours for the {enemy} army when the computer plays it as your enemy, on the campaign map and in battles. Default leaves it to Planetary Conquest. Army Painter selection is the scheme selected for {name} in the Army Painter. Random picks once per campaign." +
                        (army == f ? "" : " This second army only joins campaigns with more than 4 forces."));
                }
                Signatures[f] = sig;
                changed = true;
            }
            if (changed) DropOld();
        }
        finally { binding = false; }
        if (!changed) return;
        Paint.Invalidate();
        McmLayout.Connect(plugin, CategoryOrder, Plugin.L);
    }

    static List<int> Factions()
    {
        var all = new List<int> { 1, 2, 3, 4 };
        foreach (object o in Pc.Available())
            if (Convert.ToInt32(o) is int a && a > 4 && a < 10 && !all.Contains(a)) all.Add(a);
        return all;
    }

    static void Bind(string section, int army, string name, int order, List<SchemeInfo> schemes, string what)
    {
        var old = Find(section, army);
        var r = new Row { IdOf = new Dictionary<string, string>(StringComparer.Ordinal) };
        r.Labels = Choices.Labels(section == You, schemes, r.IdOf);
        string key = Choices.ArmyName(army) ?? Pc.ArmyName(army);
        r.Entry = SchemeDropdown.Bind(file, new ConfigDefinition(section, key), old?.Entry, Logic.Default, r.Labels, _ => null,
            list => McmLayout.Desc(what + Common, section, order, name, list));
        Rows[(section, army)] = r;
        if (old == null && r.Entry.Value == Logic.Default && OldValue(section, army, r.IdOf) is string carried) r.Entry.Value = carried;
    }

    // ---- Settings saved by 0.1.x ----

    static void ReadOld()
    {
        var keys = new List<ConfigDefinition> { new(Allies, OldAlliesKey) };
        foreach (int a in new[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 11, 12, 13, 14 })
        {
            keys.Add(new ConfigDefinition(OldRivals, Pc.ArmyName(a)));
            keys.Add(new ConfigDefinition(You, Pc.ArmyName(a) + "Random"));
        }
        foreach (var k in keys)
        {
            string saved = file.Bind(k, "").Value;
            if (saved == "") file.Remove(k); // not in the file
            else Old[k] = saved;             // stays in the file until every faction's dropdowns exist
        }
    }

    static string OldValue(string section, int army, Dictionary<string, string> idOf)
    {
        string Saved(string s, string k) => Old.TryGetValue(new ConfigDefinition(s, k), out var v) ? v : null;
        if (section == You) // Random each battle counted only while Planetary Conquest's row was empty
            return Saved(You, Pc.ArmyName(army) + "Random") == "true" && string.IsNullOrEmpty(Pc.PaintEntry(army)?.Value) ? Logic.Random : null;
        string saved = section == Allies ? Saved(Allies, OldAlliesKey) : Saved(OldRivals, Pc.ArmyName(army));
        if (saved == null) return null;
        string label = section == Allies ? Choices.OldAllies(saved, idOf) : Choices.Format(ForceSetting.Parse(saved), idOf);
        if (label == null && section == Enemies)
            Plugin.L.LogInfo($"{Choices.ArmyName(army)}: the scheme saved by an older version ({saved}) no longer exists; set to Default.");
        return label;
    }

    static void DropOld()
    {
        if (Old.Count == 0 || !new[] { 1, 2, 3, 4 }.All(Signatures.ContainsKey)) return;
        if (Old.TryGetValue(new ConfigDefinition(Allies, OldAlliesKey), out var allies)
            && ForceSetting.Parse(allies).Mode == PaintMode.Scheme
            && !Rows.Any(r => r.Key.Section == Allies && r.Value.IdOf.ContainsValue(ForceSetting.Parse(allies).SchemeId)))
            Plugin.L.LogInfo($"AI allies: the scheme saved by an older version ({allies}) no longer exists; set to Default.");
        foreach (var k in Old.Keys) file.Remove(k);
        Old.Clear();
        file.Save();
        Plugin.L.LogInfo("Settings from an older version carried over to the new scheme name lists.");
    }
}
