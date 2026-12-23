// Game-facing side of the pick logic: lists a faction's saved schemes from the Army Painter service,
// resolves a force's scheme through Picks.Resolve, keeps the per-campaign picks file, and turns the
// result into the map's FactionSchemeID or the battle's ArmyPainterSchemeData. Every path returns
// "no override" when anything is missing, so callers keep Planetary Conquest's own result.
using System;
using System.Collections.Generic;
using System.IO;
using Assets.Code.ArmyPainter;
using Assets.Code.ArmyPainter.Serialization;
using BepInEx;
using KingArt.BattleLib.Config;
using KingArt.BattleLib.Factions;
using KingArt.GameCore;
using Dow4Shared;
using UnityEngine;

namespace ConquestColours;

internal static class Paint
{
    static readonly string PicksPath = Path.Combine(Paths.ConfigPath, Plugin.Id + ".picks.json");
    internal static PickStore Store = new();

    static readonly Dictionary<int, List<SchemeInfo>> Pools = new();
    static float poolsAt = -100f;
    static readonly List<string> Own = new(2);
    internal static int Version; // bumped on every change the settings rows should show

    internal static ArmyPainterSchemeService Service()
        => ServiceLocator.GetService<IArmyPainterSchemeService>()?.TryCast<ArmyPainterSchemeService>();

    internal static void Invalidate()
    {
        Pools.Clear();
        Version++;
    }

    internal static void LoadPicks()
    {
        try
        {
            string text = File.Exists(PicksPath) ? File.ReadAllText(PicksPath) : "";
            Store = PickStore.Deserialize(text, out string error);
            if (error != null) Plugin.L.LogWarning($"Picks file unreadable, starting fresh (the old file is kept until the next pick): {error}");
        }
        catch (Exception e)
        {
            Store = new PickStore();
            Plugin.L.LogWarning($"Picks file could not be read ({e.GetType().Name}: {e.Message}); random picks start fresh.");
        }
    }

    internal static void SavePicks()
    {
        if (!Store.Dirty) return;
        Store.Dirty = false;
        try
        {
            string tmp = PicksPath + ".tmp";
            File.WriteAllText(tmp, Store.Serialize());
            File.Move(tmp, PicksPath, true);
        }
        catch (Exception e)
        {
            if (Plugin.Fresh("picks-write")) Plugin.L.LogWarning($"Could not write {PicksPath} ({e.GetType().Name}: {e.Message}); picks hold for this session only.");
        }
    }

    internal static void Reroll(object c)
    {
        string saveId = c == null ? null : Pc.SaveId(c);
        if (string.IsNullOrEmpty(saveId)) return;
        Store.Reroll(saveId);
        SavePicks();
        Invalidate();
        Plugin.L.LogInfo($"Random colours rerolled for campaign {saveId} (reroll {Store.RerollOf(saveId)}).");
    }

    // Every saved scheme of a faction, in the game's sorted order. Cached; refreshed after 10 s so a
    // scheme saved in Army Painter mid-session shows up.
    internal static List<SchemeInfo> SchemesOf(int faction)
    {
        if (Time.unscaledTime - poolsAt > 10f) { Pools.Clear(); poolsAt = Time.unscaledTime; }
        if (Pools.TryGetValue(faction, out var list)) return list;
        list = new List<SchemeInfo>();
        try
        {
            var svc = Service();
            if (svc != null)
            {
                var fill = new Il2CppSystem.Collections.Generic.List<ArmyPainterSchemeData>();
                svc.GetAllSchemesSorted((Faction)faction, fill);
                int custom = 0;
                for (int i = 0; i < fill.Count; i++)
                {
                    var s = fill[i];
                    string id = s?._Identifier_k__BackingField;
                    if (string.IsNullOrEmpty(id)) continue;
                    bool builtIn = svc.IsBuiltInScheme(id);
                    string title = SchemeNames.Plain(id, s._Title_k__BackingField, builtIn);
                    bool advType = false;
                    try { advType = s.SchemeType == ArmyPainterSchemeType.Advanced; }
                    catch (Exception e) { if (Plugin.Fresh("schemetype")) Plugin.L.LogInfo($"SchemeType unreadable, using the other flags: {e.Message}"); }
                    var info = new SchemeInfo(id, title, builtIn, advType, s._EditedInAdvancedMode_k__BackingField);
                    if (info.Custom) custom++;
                    list.Add(info);
                }
                if (Plugin.Fresh($"pool:{faction}:{list.Count}:{custom}"))
                    Plugin.L.LogInfo($"Faction {(Faction)faction}: {list.Count} scheme(s), {custom} counted as custom/Advanced.");
            }
        }
        catch (Exception e)
        {
            if (Plugin.Fresh($"pool-error:{faction}")) Plugin.L.LogWarning($"Could not list the {(Faction)faction} schemes ({e.GetType().Name}: {e.Message}); its forces keep the default.");
            list.Clear();
        }
        Pools[faction] = list;
        return list;
    }

    internal static string TitleOf(int faction, string id)
    {
        foreach (var s in SchemesOf(faction)) if (s.Id == id) return s.Title;
        return null;
    }

    internal static int FactionOfForce(object c, int force)
        => force == Picks.AllySlot || force == Picks.YouSlot ? (c == null ? 0 : Picks.FactionOf(Pc.Player(c))) : Picks.FactionOf(force);

    // The player's own schemes for their faction: the Your paint choice and the Army Painter's active scheme.
    static List<string> OwnSchemes(object c, int faction)
    {
        Own.Clear();
        if (c == null || Picks.FactionOf(Pc.Player(c)) != faction) return Own;
        try
        {
            string named = Pc.NamesPaint(Pc.Player(c));
            if (!string.IsNullOrEmpty(named)) Own.Add(named);
            var active = Service()?._userProfileManager?.ActiveArmyPainterSchemes;
            if (active != null && active.TryGetValue((Faction)faction, out string id) && !string.IsNullOrEmpty(id)) Own.Add(id);
        }
        catch (Exception e)
        {
            if (Plugin.Fresh("own-error")) Plugin.L.LogInfo($"Could not read your own scheme ({e.Message}); random picks may match it.");
        }
        return Own;
    }

    // Scheme identifier for a force (Army value or Picks.AllySlot) in this campaign, or null for default.
    internal static string IdFor(object c, int force)
    {
        if (c == null) return null;
        var setting = Settings.For(force);
        if (setting.Mode == PaintMode.Default) return null;
        int faction = FactionOfForce(c, force);
        if (faction <= 0) return null;
        string key = force == Picks.AllySlot ? Picks.AlliesKey : Pc.ArmyName(force);
        string saveId = Pc.SaveId(c);
        if (setting.Mode == PaintMode.Selection || setting.Mode == PaintMode.YourPaint) return LiveId(setting, faction, key);
        string id = Picks.Resolve(setting, SchemesOf(faction), OwnSchemes(c, faction), Store, saveId, Pc.Seed(c), key);
        SavePicks();
        if (Plugin.Fresh($"pick:{saveId}:{key}:{setting}:{id}"))
            Plugin.L.LogInfo(id == null
                ? $"{key}: {setting} has no usable scheme; keeping Planetary Conquest's default."
                : $"{key}: {setting} -> {id} ({TitleOf(faction, id)}).");
        return id;
    }

    // Selection and YourPaint: looked up live on every call (no picks file, no reroll). Your paint is the
    // scheme chosen under Your army for the faction, else Planetary Conquest's stored row value, read raw so
    // a random pick never leaks into a rival; with neither it is the Army Painter selection (Picks.Live).
    static string LiveId(ForceSetting setting, int faction, string key)
    {
        string yours = setting.Mode == PaintMode.YourPaint ? Settings.Yours(faction).SchemeId ?? Pc.PaintEntry(faction)?.Value : null;
        string selection = OwnPaint.Active(faction);
        string id = Picks.Live(setting.Mode, yours, selection, SchemesOf(faction));
        if (Plugin.Fresh($"live:{key}:{setting}:{id}"))
        {
            string why = Service() == null ? "the Army Painter service is not available"
                : selection == null ? $"no Army Painter selection for {(Faction)faction}"
                : "the selected scheme is not in the faction's list";
            Plugin.L.LogInfo(id == null
                ? $"{key}: {setting} resolves to nothing ({why}); keeping Planetary Conquest's colours."
                : $"{key}: {setting} -> {id} ({TitleOf(faction, id)}){(setting.Mode == PaintMode.YourPaint && id != yours ? ", from the Army Painter selection because Your paint is empty or its scheme is gone" : "")}.");
        }
        return id;
    }

    // Map: a rival force's FactionSchemeID, false to keep Planetary Conquest's result. Called only on
    // Planetary Conquest's own cache misses (Figures.All, StackSchemes), so nothing is cached here.
    internal static bool MapScheme(int army, out FactionSchemeID result)
    {
        result = FactionSchemeID.Invalid;
        var c = Pc.Current();
        if (c == null || army <= 0 || army == Pc.Player(c)) return false;
        string id = IdFor(c, army);
        if (id == null) return false;
        var found = Service()?.GetSchemeIdentifier(id) ?? FactionSchemeID.Invalid;
        if (found.Index < 0)
        {
            if (Plugin.Fresh($"map-noid:{id}")) Plugin.L.LogInfo($"The game gives no map paint id for {id}; {Pc.ArmyName(army)} keeps the default.");
            return false;
        }
        if (Plugin.Fresh($"map:{Pc.SaveId(c)}:{army}:{id}:{found.Index}"))
            Plugin.L.LogInfo($"{Pc.ArmyName(army)} (rival) wears {id} on the map ({found.Index}).");
        result = found;
        return true;
    }

    // Battle: the scheme data for a mapped slot's force, null to keep the game's result.
    internal static ArmyPainterSchemeData BattleScheme(ArmyPainterSchemeService svc, object c, int force, int faction)
    {
        return SchemeById(svc, IdFor(c, force), faction);
    }

    // The game's scheme for an identifier, checked to belong to the faction; null if missing.
    internal static ArmyPainterSchemeData SchemeById(ArmyPainterSchemeService svc, string id, int faction)
    {
        if (id == null) return null;
        var selected = svc.GetScheme(id, (Faction)faction);
        if (selected == null || (int)selected._Faction_k__BackingField != faction || selected._Identifier_k__BackingField != id)
        {
            if (Plugin.Fresh($"battle-noscheme:{id}")) Plugin.L.LogInfo($"The game returned no {(Faction)faction} scheme for {id}; the slot keeps its scheme.");
            return null;
        }
        return selected;
    }
}
