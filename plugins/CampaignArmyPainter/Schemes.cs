using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using Assets.Code.ArmyPainter;
using Assets.Code.ArmyPainter.Serialization;
using BepInEx;
using ConquestColours;
using Dow4Shared;
using KingArt.BattleLib.Config;
using KingArt.GameCore;

namespace CampaignArmyPainter;

static class Schemes
{
    static readonly string PickPath = Path.Combine(Paths.ConfigPath, Plugin.Id + ".picks.json");
    static readonly object PickLock = new();
    static readonly Stopwatch ListClock = Stopwatch.StartNew();
    static readonly ConcurrentDictionary<int, (IntPtr Service, long Time, List<SchemeInfo> List)> Lists = new();
    static PickStore picks;
    internal static string LastScope { get; private set; } = "offline";

    internal static string Scope(string scenario)
    {
        string story = Forces.Campaign(scenario);
        return scenario?.StartsWith("TheLastStand_", StringComparison.Ordinal) == true ? "laststand"
            : story != null ? "story:" + story : "offline";
    }

    internal static ArmyPainterSchemeService Service() =>
        ServiceLocator.GetService<IArmyPainterSchemeService>()?.TryCast<ArmyPainterSchemeService>();

    internal static List<SchemeInfo> List(ArmyPainterSchemeService svc, int faction, bool refresh = false)
    {
        var schemes = new List<SchemeInfo>();
        if (svc == null) return schemes;
        long now = ListClock.ElapsedMilliseconds;
        if (!refresh && Lists.TryGetValue(faction, out var cached) && cached.Service == svc.Pointer
            && now - cached.Time < 5000) return cached.List;
        var fill = new Il2CppSystem.Collections.Generic.List<ArmyPainterSchemeData>();
        svc.GetAllSchemesSorted((Faction)faction, fill);
        for (int i = 0; i < fill.Count; i++)
        {
            var scheme = fill[i];
            string id = scheme?._Identifier_k__BackingField;
            if (string.IsNullOrEmpty(id)) continue;
            bool builtIn = svc.IsBuiltInScheme(id);
            bool advanced = false;
            try { advanced = scheme.SchemeType == ArmyPainterSchemeType.Advanced; }
            catch (Exception) { }
            schemes.Add(new SchemeInfo(id, SchemeNames.Plain(id, scheme._Title_k__BackingField, builtIn),
                builtIn, advanced, scheme._EditedInAdvancedMode_k__BackingField));
        }
        if (schemes.Count > 0) Lists[faction] = (svc.Pointer, now, schemes);
        return schemes;
    }

    internal static ArmyPainterSchemeData ById(ArmyPainterSchemeService svc, string id, int faction)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        var selected = svc.GetScheme(id, (Faction)faction);
        return selected != null && (int)selected._Faction_k__BackingField == faction
            && selected._Identifier_k__BackingField == id ? selected : null;
    }

    internal static (string Choice, string Id) Resolve(ArmyPainterSchemeService svc, RuleKey key, string scope, string own)
    {
        var (effective, choice) = Rules.Effective(key, k => Settings.Row(k).Value);
        LastScope = scope;
        if (choice == Rules.Selection)
        {
            var active = svc._userProfileManager?.ActiveArmyPainterSchemes;
            return (choice, active != null && active.TryGetValue((Faction)key.Faction, out var id) ? id : null);
        }
        if (choice != Rules.RandomAll && choice != Rules.RandomMine) return (choice, Rules.SchemeId(choice));
        lock (PickLock)
        {
            picks ??= Load();
            string id = Rules.Resolve(choice, null, List(svc, key.Faction),
                own == null ? null : new[] { own }, picks, scope, effective);
            Save();
            return (choice, id);
        }
    }

    internal static void Reroll() => Reroll(LastScope);

    // RandomEachBattle: called as each battle loads, before any lookup, so the whole battle shares one new pick.
    internal static void Reroll(string scope)
    {
        lock (PickLock)
        {
            picks ??= Load();
            picks.Reroll(scope);
            Save();
        }
    }

    static PickStore Load()
    {
        try
        {
            var value = PickStore.Deserialize(File.Exists(PickPath) ? File.ReadAllText(PickPath) : "", out var error);
            if (error != null) Plugin.L.LogWarning($"Could not read saved random choices: {error}");
            return value;
        }
        catch (IOException e)
        {
            Plugin.L.LogWarning($"Could not read saved random choices: {e.Message}");
            return new PickStore();
        }
    }

    static void Save()
    {
        if (!picks.Dirty) return;
        try
        {
            string tmp = PickPath + ".tmp";
            File.WriteAllText(tmp, picks.Serialize());
            File.Move(tmp, PickPath, true);
            picks.Dirty = false;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            if (Plugin.Reported.Fresh("picks-write", Plugin.L))
                Plugin.L.LogWarning($"Random choices could not be saved: {e.Message}");
        }
    }
}
