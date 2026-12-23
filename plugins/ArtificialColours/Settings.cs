// Our settings in BepInEx/config/dow4.artificialcolours.cfg: one dropdown per role (Your army, AI allies,
// Enemies) and faction. The dropdown values are scheme titles, which exist only once the game's Army
// Painter service is up, so entries are bound late (first main-menu frame) and re-bound when a
// faction's scheme list changes. MCM re-reads a plugin's config each time its page opens.
using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;
using ConquestColours;
using Dow4Shared;
using UnityEngine;

namespace ArtificialColours;

internal static class Settings
{
    static ConfigFile file;
    static readonly Dictionary<(Role, int), ConfigEntry<string>> Entries = new();
    static readonly Dictionary<int, Dictionary<string, string>> Ids = new();
    static readonly Dictionary<int, string> Signatures = new();
    static float refreshedAt = -100f;
    static Func<object, ConfigEntryBase, IReadOnlyDictionary<string, object>, bool> present;
    static bool presentLooked;

    static readonly (Role Role, string Section, string Category, int Order)[] Roles =
    {
        (Role.You, "Your army", "Your army", 30),
        (Role.Ally, "AI allies", "AI allies", 20),
        (Role.Enemy, "Enemies", "Enemies", 10),
    };

    internal static void Init(ConfigFile config) => file = config;

    // The stored label for a role and faction; Default while the entry cannot be bound yet (no schemes).
    internal static string Value(Role role, int faction)
    {
        Refresh(Entries.Count == 0);
        if (Entries.TryGetValue((role, faction), out var e)) return e.Value;
        return Logic.Default;
    }

    internal static IReadOnlyDictionary<string, string> IdsOf(int faction)
        => Ids.TryGetValue(faction, out var d) ? d : null;

    // Builds or re-binds the dropdowns. Cheap when nothing changed; checks at most every 10 s unless forced.
    internal static void Refresh(bool force)
    {
        if (file == null || (!force && Time.unscaledTime - refreshedAt < 10f)) return;
        refreshedAt = Time.unscaledTime;
        bool changed = false;
        foreach (var f in Logic.Factions)
        {
            var schemes = Schemes.Of(f.Id);
            if (schemes.Count == 0) continue; // service not up yet, or the faction is unavailable
            string sig = string.Join("\n", schemes.Select(s => s.Id + "\t" + Logic.LabelOf(s)));
            if (Signatures.TryGetValue(f.Id, out var old) && old == sig) continue;
            Signatures[f.Id] = sig;
            foreach (var r in Roles)
            {
                var idOf = new Dictionary<string, string>(StringComparer.Ordinal);
                var labels = Logic.Labels(r.Role, schemes, idOf);
                Ids[f.Id] = idOf; // same for every role: only the keywords differ
                Bind(r, f.Id, f.Name, labels, idOf);
            }
            changed = true;
        }
        if (changed) Present();
    }

    static void Bind((Role Role, string Section, string Category, int Order) r, int faction, string name, List<string> labels, Dictionary<string, string> idOf)
    {
        Entries.TryGetValue((r.Role, faction), out var existing);
        string what = r.Role switch
        {
            Role.You => $"Your army's colours when you play {name} in an Artificial Conquest battle. Default leaves it to Artificial Conquest (your subfaction's scheme, or its Use painter preset setting). Army Painter selection is the scheme selected for {name} in the Army Painter. Random gives a new random scheme every battle.",
            Role.Ally => $"Colours for computer-controlled {name} allies on your team in Artificial Conquest battles. Default leaves them to Artificial Conquest. Random picks once per campaign.",
            _ => $"Colours for the {name} when the computer fights you in an Artificial Conquest battle. Default leaves them to Artificial Conquest (their subfaction's scheme). Random picks once per campaign.",
        };
        Entries[(r.Role, faction)] = SchemeDropdown.Bind(file, new ConfigDefinition(r.Section, name), existing, Logic.Default, labels,
            saved => Logic.FromOldLabel(saved, idOf), list => McmLayout.Desc(
            what + " Random (my schemes) uses only your own saved or Advanced schemes. (preset) marks the game's built-in schemes.",
            r.Category, 100 - Array.FindIndex(Logic.Factions, x => x.Id == faction), name, list));
    }

    // Category order in MCM (Your army, AI allies, Enemies), through MCM's optional presentation offer.
    static void Present()
    {
        try
        {
            if (!presentLooked)
            {
                presentLooked = true;
                var plugins = IL2CPPChainloader.Instance?.Plugins;
                if (plugins != null && plugins.TryGetValue("com.cowboyjohn21.dow4.modmanager", out var info) && info?.Instance != null)
                    present = info.Instance.GetType().GetMethod("GetMcmPresentationRegistration", new[] { typeof(int), typeof(int) })
                        ?.Invoke(info.Instance, new object[] { 1, 1 }) as Func<object, ConfigEntryBase, IReadOnlyDictionary<string, object>, bool>;
            }
            if (present == null) return;
            foreach (var kv in Entries)
            {
                int order = Array.Find(Roles, r => r.Role == kv.Key.Item1).Order;
                present(Plugin.Instance, kv.Value, new Dictionary<string, object> { { "CategoryOrder", order } });
            }
        }
        catch (Exception e)
        {
            if (Plugin.Fresh("mcm-present")) Plugin.L.LogInfo($"MCM category order skipped ({e.GetType().Name}: {e.Message}).");
        }
    }
}
