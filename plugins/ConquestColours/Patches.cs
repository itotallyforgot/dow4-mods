// Harmony patches. Every postfix keeps the original result on any exception or failed lookup: an
// exception escaping into Planetary Conquest's wrapped calls can switch its features off for the session,
// and an invalid map scheme makes its troop stacks vanish.
using System;
using System.Collections.Generic;
using Assets.Code.ArmyPainter;
using Assets.Code.ArmyPainter.Serialization;
using BepInEx.Configuration;
using Dow4Shared;
using HarmonyLib;
using KingArt.BattleLib.Config;
using KingArt.BattleLib;
using KingArt.BattleLib.Factions;

namespace ConquestColours;

internal static class Boot
{
    internal static void Start(Plugin plugin)
    {
        string missing = Pc.Resolve();
        if (missing != null)
        {
            Plugin.L.LogWarning($"Conquest Colours {Plugin.Version} inactive, nothing patched: Planetary Conquest {Plugin.ConquestVersion} lacks {missing}.");
            return;
        }
        Settings.Init(plugin);
        Paint.LoadPicks();

        var harmony = new Harmony(Plugin.Id);
        var battle = AccessTools.Method(typeof(ArmyPainterSchemeService), nameof(ArmyPainterSchemeService.GetSchemeFromBattleSlotConfig));
        try
        {
            if (battle == null) throw new MissingMethodException("ArmyPainterSchemeService.GetSchemeFromBattleSlotConfig");
            harmony.Patch(Pc.Colours, postfix: Hm(nameof(MapPatches.Colours), typeof(MapPatches)));
            harmony.Patch(Pc.StackScheme, postfix: Hm(nameof(MapPatches.StackScheme), typeof(MapPatches)));
            harmony.Patch(Pc.OnStarting, postfix: Hm(nameof(BattlePatches.Starting), typeof(BattlePatches)));
            // Runs after Campaign Colours' postfix on the same method (Priority.Low + after), so for the
            // AI slots we map our choice is the last word; slots we leave alone keep whatever ran before.
            var resolve = Hm(nameof(BattlePatches.Resolve), typeof(BattlePatches));
            resolve.priority = Priority.Low;
            resolve.after = new[] { "dow4.campaignarmypainter" };
            harmony.Patch(battle, postfix: resolve);
            harmony.Patch(Pc.NamesPaintM, postfix: Hm(nameof(OwnPaint.Postfix), typeof(OwnPaint)));
            var menu = AccessTools.Method(typeof(Assets.Code.UI.com.kingart.dow.ui.ViewModels.MainMenuNavigationViewModel), "OnUpdate");
            if (menu != null) harmony.Patch(menu, postfix: Hm(nameof(MenuPatches.Tick), typeof(MenuPatches)));
            if (Pc.NamesSchemes != null) harmony.Patch(Pc.NamesSchemes, postfix: Hm(nameof(MenuPatches.PlainNames), typeof(MenuPatches)));
            if (Pc.ForcePaints != null)
                harmony.Patch(Pc.ForcePaints, prefix: Hm(nameof(SettingsUi.Prefix), typeof(SettingsUi)), postfix: Hm(nameof(SettingsUi.Postfix), typeof(SettingsUi)));
        }
        catch (Exception e)
        {
            harmony.UnpatchSelf();
            Plugin.L.LogWarning($"Conquest Colours {Plugin.Version} inactive, nothing patched: a patch failed ({e.GetType().Name}: {e.Message}).");
            return;
        }
        if (Pc.ForcePaints == null)
            Plugin.L.LogWarning($"Planetary Conquest {Plugin.ConquestVersion} has no Screens.DrawForcePaints; no settings rows there. Map and battle colours still work; set them in MODS > Conquest Colours.");
        if (Pc.NamesSchemes == null) Plugin.L.LogInfo("Planetary Conquest's Names.SchemesOf not found; its own paint rows keep showing codes for built-in schemes.");
        if (!Pc.HasPaintEntries) Plugin.L.LogInfo("Planetary Conquest's Names.Paints not found; Same as your paint uses your Army Painter selection.");
        if (!Pc.HasCampaignPaints) Plugin.L.LogInfo("Planetary Conquest's Campaign.Paints not found; its own rival paint is not shown on our page.");
        if (!Pc.HasAllyPaint) Plugin.L.LogInfo("Planetary Conquest's Tuning.AllyPaint not found; its allies' paint setting is not shown on our page.");
        Plugin.L.LogInfo($"Conquest Colours {Plugin.Version} loaded for Planetary Conquest {Plugin.ConquestVersion}: map, battle{(Pc.ForcePaints != null ? " and settings" : "")} hooks in place. Choose colours in MODS > Conquest Colours (lists fill in at the main menu) or CONQUEST, Settings > Army > Paint.");
    }

    static HarmonyMethod Hm(string name, Type t) => new(AccessTools.Method(t, name));
}

internal static class MenuPatches
{
    // Main menu: keep the dropdowns' scheme lists current (rate-limited inside).
    internal static void Tick()
    {
        try { Settings.Refresh(false); }
        catch (Exception e) { if (Plugin.Fresh("menu:" + e.Message)) Plugin.L.LogWarning($"Settings refresh failed: {e}"); }
    }

    // Names.SchemesOf(Army): Planetary Conquest shows the identifier for built-in schemes ("bloodravens");
    // give those their names, so its own paint rows read like ours. The identifiers stay as they are.
    internal static void PlainNames(object[] __args, List<(string Id, string Name)> __result)
    {
        try
        {
            if (__result == null || __args == null || __args.Length == 0) return;
            int faction = 0;
            for (int i = 0; i < __result.Count; i++)
            {
                var (id, name) = __result[i];
                if (string.IsNullOrEmpty(id) || id != name) continue;
                if (faction == 0) faction = Picks.FactionOf(Convert.ToInt32(__args[0]));
                if (Paint.TitleOf(faction, id) is string title) __result[i] = (id, title);
            }
        }
        catch (Exception e) { if (Plugin.Fresh("names:" + e.Message)) Plugin.L.LogInfo($"Planetary Conquest's scheme names left as they are ({e.Message})."); }
    }
}

internal static class MapPatches
{
    // Figures.Colours(Figure): commander figures, and troop stacks / buildings via StackScheme.
    internal static void Colours(object __0, ref FactionSchemeID __result)
    {
        try
        {
            if (__0 == null || Pc.FigureMine(__0)) return;
            if (Paint.MapScheme(Pc.FigureArmy(__0), out var id)) __result = id;
        }
        catch (Exception e)
        {
            if (Plugin.Fresh("map-error:" + e.Message)) Plugin.L.LogWarning($"Map colour override failed; keeping Planetary Conquest's: {e}");
        }
    }

    // Figures.StackScheme(Army, bool mine, string heroId): only when Planetary Conquest found no paint
    // (hero without a portrait gives Invalid and the stack would not be drawn). The Army argument is
    // taken as int: HarmonyX passes it with a plain ldarg, no boxing.
    internal static void StackScheme(int __0, bool __1, ref FactionSchemeID __result)
    {
        try
        {
            if (__1 || __result.Index >= 0) return;
            if (Paint.MapScheme(__0, out var id)) __result = id;
        }
        catch (Exception e)
        {
            if (Plugin.Fresh("stack-error:" + e.Message)) Plugin.L.LogWarning($"Stack colour override failed; keeping Planetary Conquest's: {e}");
        }
    }
}

internal static class BattlePatches
{
    readonly struct Slot
    {
        internal readonly BattleSlotId Id;
        internal readonly int Force, Faction;
        internal Slot(BattleSlotId id, int force, int faction) { Id = id; Force = force; Faction = faction; }
    }

    static readonly List<Slot> Slots = new();
    static string slotsSave, slotsLand;
    static BattleSlotId localSlot;
    static bool haveLocal;
    static string localId; // your Paint choice for this battle, worn by your slot (null: leave it alone)

    // Skirmish.OnStarting (Planetary Conquest's ScenarioSetupViewModel.StartGame prefix) has just armed
    // the battle: record which force each AI slot plays.
    internal static void Starting()
    {
        try
        {
            Record();
        }
        catch (Exception e)
        {
            Slots.Clear();
            if (Plugin.Fresh("record-error:" + e.Message)) Plugin.L.LogWarning($"Could not map battle slots; AI slots keep their schemes: {e}");
        }
    }

    static void Record()
    {
        Slots.Clear();
        slotsSave = slotsLand = null;
        haveLocal = false;
        localId = null;
        var c = Pc.Current();
        var battle = Pc.BattleOf(c);
        if (battle == null || !Pc.Armed(battle)) return;
        Plugin.Reported.Reset(); // each battle logs its own lines
        var setupSlots = Pc.LobbyNow()?._gameSetupService?.CurrentSetupSlots;
        if (setupSlots == null) return;
        int localTeam = int.MinValue;
        for (int i = 0; i < setupSlots.Count; i++)
        {
            var s = setupSlots[i];
            if (Playable(s) && s.IsOccupiedByLocalPlayer) { localTeam = (int)s.BattleSetup.ChosenTeam; localSlot = s.BattleSetup.BattleSlotId; haveLocal = true; break; }
        }
        if (localTeam == int.MinValue) { Plugin.L.LogInfo("Battle slots: no local player slot found; AI slots keep their schemes."); return; }
        int third = Picks.NoForce;
        try { third = Pc.ThirdParty(c); }
        catch (Exception e) { Plugin.L.LogInfo($"Battle slots: third party unknown ({e.Message}); every other AI counts as the enemy."); }
        var parts = new List<string>();
        for (int i = 0; i < setupSlots.Count; i++)
        {
            var s = setupSlots[i];
            if (!Playable(s)) continue;
            var b = s.BattleSetup;
            int force = Picks.ClassifySlot(s.IsOccupiedByLocalPlayer, s.IsOccupiedByAI, (int)b.ChosenTeam, localTeam,
                (int)b.ChosenFaction, Pc.Enemy(battle), third);
            if (force == Picks.NoForce) continue;
            int faction = Paint.FactionOfForce(c, force);
            Slots.Add(new Slot(b.BattleSlotId, force, faction));
            parts.Add($"slot={b.BattleSlotId} {Who(force)} ({b.ChosenFaction}, team={b.ChosenTeam}): {Settings.For(force)}");
        }
        // Your own slot: the game prefers the human operator's own scheme (OperatorsConfig, set by the
        // lobby) over the slot scheme Planetary Conquest sets, so wear Planetary Conquest's Paint choice
        // (or, when it is empty, your Army Painter selection or Random each battle) explicitly.
        if (haveLocal)
        {
            int you = Pc.Player(c);
            localId = Pc.NamesPaint(you);
            if (localId != null)
            {
                Slots.Add(new Slot(localSlot, Picks.YouSlot, Picks.FactionOf(you)));
                parts.Add($"slot={localSlot} you: {localId}");
            }
        }
        slotsSave = Pc.SaveId(c);
        slotsLand = Pc.Land(battle);
        Plugin.L.LogInfo($"Conquest battle at {slotsLand}: " + (parts.Count == 0 ? "no AI slots." : string.Join("; ", parts)));
    }

    static string Who(int force) => force == Picks.AllySlot ? "AI ally" : force == Picks.YouSlot ? "you" : Pc.ArmyName(force);

    static bool Playable(Assets.Code.GameSetup.GameSetupSlot s)
    {
        var cfg = s?.DefaultConfig;
        return s?.BattleSetup != null && cfg != null && cfg.IsPlayable && !cfg.HideInScenarioSetUpWindow;
    }

    // ArmyPainterSchemeService.GetSchemeFromBattleSlotConfig: the game's per-slot, per-archetype scheme
    // lookup (model prewarm during loading and in battle). Acts only for slots recorded above, only in
    // Planetary Conquest's armed battle for the same campaign and land, and only in single player.
    internal static void Resolve(ArmyPainterSchemeService __instance, BattleSlotId battleSlot, string archetype, ref ArmyPainterSchemeData __result)
    {
        if (Slots.Count == 0) return;
        try
        {
            int at = -1;
            for (int i = 0; i < Slots.Count; i++) if (Slots[i].Id == battleSlot) { at = i; break; }
            if (at < 0 || string.IsNullOrEmpty(archetype)) return;
            var slot = Slots[at];
            var c = Pc.Current();
            var battle = Pc.BattleOf(c);
            if (battle == null || !Pc.Armed(battle) || Pc.SaveId(c) != slotsSave || Pc.Land(battle) != slotsLand)
            {
                if (Plugin.Fresh("battle-gone")) Plugin.L.LogInfo("Recorded slots belong to a battle that is no longer armed; leaving schemes alone.");
                Slots.Clear();
                return;
            }
            if (Pc.Scope(c) == Pc.ScopeNotOurs) return;
            string mp = SinglePlayer.WhyNot(__instance._game, __instance._loadingManager, simAfterBattleStarts: true);
            if (mp != null)
            {
                if (Plugin.Fresh("battle-mp:" + mp)) Plugin.L.LogInfo($"Not single player ({mp}); leaving schemes alone.");
                return;
            }
            if (!__instance.TryGetArchetypeFaction(archetype, out var faction) || (int)faction != slot.Faction) return;
            var selected = slot.Force == Picks.YouSlot
                ? Paint.SchemeById(__instance, localId, slot.Faction)
                : Paint.BattleScheme(__instance, c, slot.Force, slot.Faction);
            if (selected == null) return;
            if (Plugin.Fresh($"battle:{battleSlot}:{selected._Identifier_k__BackingField}"))
                Plugin.L.LogInfo($"Battle slot {battleSlot} ({Who(slot.Force)}) wears {selected._Identifier_k__BackingField} ({selected._Title_k__BackingField}); was {__result?._Identifier_k__BackingField}.");
            __result = selected;
        }
        catch (Exception e)
        {
            if (Plugin.Fresh("battle-error:" + e.Message)) Plugin.L.LogWarning($"Battle scheme override failed; keeping the game's: {e}");
        }
    }
}
