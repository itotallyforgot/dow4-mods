// Your own army's paint, on top of Planetary Conquest's Your paint rows (Settings > Army > Paint):
// - Default: the scheme on Planetary Conquest's row. When that row is on "The game's choice" (empty), the
//   scheme you selected for the faction in Army Painter, the one skirmish uses; Planetary Conquest alone
//   falls back to the faction's stock root scheme.
// - Any other choice under Your army wins over Planetary Conquest's row. Random gives a scheme that is new
//   for every conquest battle and kept on the map until the next one.
// Postfix on Names.Paint, so the map figures, halos, your battle slot (Skirmish.PaintLocal) and allies
// on "Your paint" (Skirmish.PaintAi) all see it. Planetary Conquest's DLL is unchanged and its row is
// drawn by Planetary Conquest.
using System;
using System.Collections.Generic;
using KingArt.BattleLib.Config;
using KingArt.BattleLib.Factions;

namespace ConquestColours;

internal static class OwnPaint
{
    [ThreadStatic] static bool busy;
    static readonly Dictionary<int, string> Checked = new(); // faction -> active id already validated

    internal static void Postfix(object[] __args, ref string __result)
    {
        if (busy || __args == null || __args.Length == 0) return;
        busy = true;
        try
        {
            int army = Convert.ToInt32(__args[0]);
            int faction = Picks.FactionOf(army);
            if (faction < 1 || faction > 4) return; // stock factions; mod factions keep Planetary Conquest's choice
            var c = Pc.Current();
            if (c == null || Pc.Player(c) != army) return; // only your own army
            var setting = Settings.For(Picks.YouSlot);
            bool random = setting.Mode == PaintMode.Random || setting.Mode == PaintMode.RandomCustom;
            string id = random ? RandomFor(c, army, faction, setting.Mode) : setting.SchemeId;
            string why = random ? "a random scheme each battle" : "your choice in Conquest Colours";
            if (id == null)
            {
                if (setting.Mode != PaintMode.Selection && !string.IsNullOrEmpty(__result)) return; // Planetary Conquest's row
                id = Active(faction);
                why = "Army Painter selection";
            }
            if (id == null) return;
            __result = id;
            if (Plugin.Fresh($"own-paint:{army}:{id}"))
                Plugin.L.LogInfo($"Your {Pc.ArmyName(army)} wear {id} ({Paint.TitleOf(faction, id) ?? "?"}): {why}.");
        }
        catch (Exception e)
        {
            if (Plugin.Fresh("own-paint-error:" + e.Message)) Plugin.L.LogWarning($"Could not work out your own paint; keeping Planetary Conquest's choice: {e}");
        }
        finally { busy = false; }
    }

    // The scheme selected for this faction in Army Painter, or null if none or it no longer exists.
    internal static string Active(int faction)
    {
        var svc = Paint.Service();
        var active = svc?._userProfileManager?.ActiveArmyPainterSchemes;
        if (active == null || !active.TryGetValue((Faction)faction, out string id) || string.IsNullOrEmpty(id)) return null;
        if (Checked.TryGetValue(faction, out var ok) && ok == id) return id;
        var s = svc.GetScheme(id, (Faction)faction);
        if (s == null || (int)s._Faction_k__BackingField != faction || s._Identifier_k__BackingField != id) return null;
        Checked[faction] = id;
        return id;
    }

    // Random: one pick per battle (land and turn), stored per campaign so the map keeps
    // showing it until the next battle. Avoids the previous pick and your AI allies' scheme when it can.
    static string RandomFor(object c, int army, int faction, PaintMode mode)
    {
        string saveId = Pc.SaveId(c);
        if (string.IsNullOrEmpty(saveId)) return null;
        var battle = Pc.BattleOf(c);
        string battleKey = battle == null ? null : Picks.BattleKey(Pc.Land(battle), Pc.Turn(c));
        string key = "You:" + Pc.ArmyName(army), keyBattle = key + "@battle";
        var ids = Picks.Pool(Paint.SchemesOf(faction), mode);
        if (ids.Count == 0) return null;
        string cur = Paint.Store.Get(saveId, key);
        bool curValid = cur != null && ids.Contains(cur);
        if (curValid && (battleKey == null || battleKey == Paint.Store.Get(saveId, keyBattle))) return cur;

        string ally = Paint.IdFor(c, Picks.AllySlot);
        var pool = new List<string>(ids);
        if (ally != null && pool.Count > 1) pool.Remove(ally);
        string pick = Picks.Pick(pool, saveId, Pc.Seed(c), key + "|" + (battleKey ?? "map"), Paint.Store.RerollOf(saveId), cur);
        Paint.Store.Set(saveId, key, pick);
        Paint.Store.Set(saveId, keyBattle, battleKey ?? "");
        Paint.SavePicks();
        Paint.Invalidate();
        Plugin.L.LogInfo($"Your {Pc.ArmyName(army)}: random paint for {(battleKey == null ? "the map" : "battle " + battleKey)} is {pick} ({Paint.TitleOf(faction, pick) ?? "?"}).");
        return pick;
    }
}
