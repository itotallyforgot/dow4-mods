// Game-facing scheme access: lists a faction's saved schemes from the Army Painter service, reads the
// Army Painter selection, resolves a choice to a scheme identifier, and keeps the random-pick file.
// Every path returns null ("no override") when anything is missing.
using System;
using System.Collections.Generic;
using System.IO;
using Assets.Code.ArmyPainter;
using Assets.Code.ArmyPainter.Serialization;
using BepInEx;
using ConquestColours;
using Dow4Shared;
using KingArt.BattleLib.Config;
using KingArt.GameCore;
using UnityEngine;

namespace ArtificialColours;

internal static class Schemes
{
    static readonly string PicksPath = Path.Combine(Paths.ConfigPath, Plugin.Id + ".picks.json");
    static PickStore store;
    static readonly Dictionary<int, List<SchemeInfo>> Pools = new();
    static float poolsAt = -100f;

    internal static ArmyPainterSchemeService Service()
    {
        try { return ServiceLocator.GetService<IArmyPainterSchemeService>()?.TryCast<ArmyPainterSchemeService>(); }
        catch { return null; }
    }

    // Every scheme of a faction in the game's sorted order. Cached, refreshed after 10 s so a scheme
    // saved in Army Painter mid-session shows up. Empty when the service is not up yet.
    internal static List<SchemeInfo> Of(int faction)
    {
        if (Time.unscaledTime - poolsAt > 10f) { Pools.Clear(); poolsAt = Time.unscaledTime; }
        if (Pools.TryGetValue(faction, out var list)) return list;
        list = new List<SchemeInfo>();
        try
        {
            var svc = Service();
            if (svc == null) return list; // not cached: try again next call
            var fill = new Il2CppSystem.Collections.Generic.List<ArmyPainterSchemeData>();
            svc.GetAllSchemesSorted((Faction)faction, fill);
            for (int i = 0; i < fill.Count; i++)
            {
                var s = fill[i];
                string id = s?._Identifier_k__BackingField;
                if (string.IsNullOrEmpty(id)) continue;
                bool builtIn = svc.IsBuiltInScheme(id);
                string title = SchemeNames.Plain(id, s._Title_k__BackingField, builtIn);
                bool advType = false;
                try { advType = s.SchemeType == ArmyPainterSchemeType.Advanced; } catch { }
                list.Add(new SchemeInfo(id, title, builtIn, advType, s._EditedInAdvancedMode_k__BackingField));
            }
        }
        catch (Exception e)
        {
            if (Plugin.Fresh($"pool-error:{faction}")) Plugin.L.LogWarning($"Could not list the {(Faction)faction} schemes ({e.GetType().Name}: {e.Message}).");
            list.Clear();
        }
        if (list.Count > 0) Pools[faction] = list;
        return list;
    }

    internal static string TitleOf(int faction, string id)
    {
        foreach (var s in Of(faction)) if (s.Id == id) return s.Title;
        return null;
    }

    // The scheme selected for this faction in Army Painter, or null.
    internal static string Active(int faction)
    {
        try
        {
            var active = Service()?._userProfileManager?.ActiveArmyPainterSchemes;
            if (active != null && active.TryGetValue((Faction)faction, out string id) && !string.IsNullOrEmpty(id)) return id;
        }
        catch (Exception e) { if (Plugin.Fresh("active-error")) Plugin.L.LogInfo($"Army Painter selection unreadable ({e.Message})."); }
        return null;
    }

    // The scheme identifier a slot should wear, or null to leave it alone.
    internal static string IdFor(Role role, int faction, OrderInfo order, string campaignId, int playerFaction)
    {
        var choice = Logic.Parse(Settings.Value(role, faction), role, Settings.IdsOf(faction));
        if (choice.Kind == ChoiceKind.Default) return null;
        if (choice.Kind == ChoiceKind.Painter) return Active(faction);
        var all = Of(faction);
        var setting = choice.Setting;
        if (setting.Mode == PaintMode.Scheme)
        {
            foreach (var s in all) if (s.Id == setting.SchemeId) return s.Id;
            return null;
        }
        if (role == Role.You) return Logic.EachBattle(all, setting.Mode, order.Key, faction);
        // Enemies and allies: locked per campaign; an enemy of your own faction avoids your selection.
        var own = new List<string>(1);
        if (playerFaction == faction && Active(faction) is string mine) own.Add(mine);
        store ??= Load();
        string id = Picks.Resolve(setting, all, own, store, campaignId ?? "no-campaign", 0, Logic.PickKey(role, faction));
        Save();
        return id;
    }

    // The game's scheme for an identifier, checked to belong to the faction; null if missing.
    internal static ArmyPainterSchemeData ById(ArmyPainterSchemeService svc, string id, int faction)
    {
        if (id == null) return null;
        var s = svc.GetScheme(id, (Faction)faction);
        return s != null && (int)s._Faction_k__BackingField == faction && s._Identifier_k__BackingField == id ? s : null;
    }

    static PickStore Load()
    {
        try
        {
            var p = PickStore.Deserialize(File.Exists(PicksPath) ? File.ReadAllText(PicksPath) : "", out string error);
            if (error != null) Plugin.L.LogWarning($"Picks file unreadable, starting fresh: {error}");
            return p;
        }
        catch (Exception e)
        {
            Plugin.L.LogWarning($"Picks file could not be read ({e.GetType().Name}: {e.Message}); random picks start fresh.");
            return new PickStore();
        }
    }

    static void Save()
    {
        if (store == null || !store.Dirty) return;
        store.Dirty = false;
        try
        {
            string tmp = PicksPath + ".tmp";
            File.WriteAllText(tmp, store.Serialize());
            File.Move(tmp, PicksPath, true);
        }
        catch (Exception e)
        {
            if (Plugin.Fresh("picks-write")) Plugin.L.LogWarning($"Could not write {PicksPath} ({e.GetType().Name}: {e.Message}); picks hold for this session only.");
        }
    }
}
