// Reads the battle's messages once per tick and counts them. BattleView.NextTick runs on the main thread,
// and the game's own views read the same log inside it, so reading right after it is as safe as what the
// game does itself.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Dow4Shared;
using HarmonyLib;
using KingArt.BattleLib;
using KingArt.BattleLib.Actors;
using KingArt.BattleLib.Entities;
using KingArt.BattleLib.Factions;
using KingArt.BattleLib.Messages.Public;
using KingArt.BattleLib.Statistic;
using KingArt.GameLib;
using MessageStream;

namespace BattleBreakdown;

[HarmonyPatch(typeof(BattleView), nameof(BattleView.NextTick))]
static partial class Collector
{
    // What an entity is, remembered from when it appeared: a killer can be gone by the time we look.
    sealed class Seen { internal string Id; internal int Slot; internal EntityType Type; internal int Unit; }

    internal static Report Now; // the running battle's, or the last one's
    static readonly Dictionary<int, Seen> seen = new();
    static readonly HashSet<int> dead = new(), unknown = new();
    static readonly Dictionary<int, int> loose = new(); // models whose squad is not known yet, and how often we asked
    static readonly Dictionary<(int, int), bool> enemies = new();
    static readonly Dictionary<int, int> gameKills = new(), gameLost = new(); // by slot, counted the way the game does
    static readonly HashSet<Type> unreadable = new(); // for the session
    static readonly LogOnce once = new();
    static readonly Stopwatch watch = new();
    static IntPtr lastView;
    static int lastTick = -1, failures, ticks, unresolved, waited;
    static double lastTime, overTime, slowest;
    static bool decided, counting;
    static string battleMap;

    internal static bool Live => Now is { Done: false } && counting;

    static void Postfix(BattleView __instance, int tick)
    {
        try
        {
            if (__instance.Pointer != lastView || tick < lastTick) NewBattle(__instance.Pointer);
            lastTick = tick;
            if (decided && !counting) return;
            if (!__instance.SystemActorsReady) return;
            if (!decided) { Decide(__instance); if (!counting) return; }
            double before = watch.Elapsed.TotalMilliseconds;
            watch.Start();
            Count(__instance);
            watch.Stop();
            slowest = Math.Max(slowest, watch.Elapsed.TotalMilliseconds - before);
            ticks++; failures = 0;
            if (__instance.GameFinished) Finish(Now.Result.Length > 0 ? Now.Result : "Finished.", __instance);
        }
        catch (Exception e)
        {
            watch.Stop();
            if (++failures == 1) Plugin.L.LogWarning($"counting failed, trying again: {e}");
            if (failures < 3) return;
            Plugin.L.LogError($"counting failed {failures} times in a row and is off for this battle: {e}");
            decided = true; counting = false;
            if (Now != null) { Now.Done = true; Now.Result = "Counting stopped early because of an error. The numbers are not complete."; }
        }
    }

    static void NewBattle(IntPtr view)
    {
        if (Live) Finish("Left before the end.", null);
        lastView = view;
        decided = counting = false;
        seen.Clear(); dead.Clear(); unknown.Clear(); loose.Clear(); enemies.Clear(); ForgetDeaths(); gameKills.Clear(); gameLost.Clear(); once.Reset();
        failures = ticks = unresolved = waited = 0; overTime = slowest = 0; watch.Reset();
    }

    static void Decide(BattleView bv)
    {
        var mode = LastStandMode(bv);
        battleMap = Scenario();
        bool lastStand = mode != null || battleMap.StartsWith("TheLastStand_", StringComparison.OrdinalIgnoreCase);
        if (lastStand && mode == null && waited++ < 50) return; // its mode can come a little later than the battle
        decided = true;
        if (!Plugin.Enabled.Value) return;
        if (!lastStand)
        {
            if (!Plugin.OtherBattles.Value) return;
            var game = Services.Get(Code.UI.com.kingart.dow.ui.DataBindingItems.InGameHud.Upgrades.UpgradeSlotUiUtil._gameReference);
            if (SinglePlayer.WhyNot(game) is { } why) { Plugin.L.LogInfo($"not counting this battle: {why}"); return; }
        }
        counting = true;
        Now = new Report { LastStand = lastStand, Map = battleMap };
        lastTime = UnityEngine.Time.unscaledTimeAsDouble;
        foreach (var slot in bv.BattleParticipantSystemActor._battleSlotsList) Describe(bv, slot);
        foreach (int unit in bv.UnitSystemActor.GetAllUnitEntityIDs()) Find(bv, unit);
        Plugin.L.LogInfo("your side: " + string.Join(", ", Now.Players.Values.Where(p => p.Ours).OrderBy(p => p.Slot)
            .Select(p => $"slot {p.Slot} {(p.Colour < 0 ? "no colour" : ChartLook.Hex(p.Colour))}, {(p.Commander == null ? "no hero yet" : Names.Of(p.Commander))}")));
        Panel.Fresh();
        Plugin.L.LogInfo($"counting {(Now.LastStand ? "Last Stand" : "battle")} on {battleMap}: {Now.Players.Count} players, {seen.Count} units on the field");
    }

    internal static LastStandModeSystemActor LastStandMode(BattleView bv) => bv.GameModeSystemActor?.ModeSystemActor?.TryCast<LastStandModeSystemActor>();

    static string Scenario()
    {
        try { return Services.Get(KingArt.Ui.Public.MVVM.Util.UiHudUtil._loadingManagerReference)?.CurrentScenarioIdentifier ?? ""; }
        catch (Exception e) { Plugin.L.LogInfo($"map name unreadable: {e.GetType().Name}: {e.Message}"); return ""; }
    }

    // The colour the game gives a player's units, as the minimap reads it. -1 when the game gives none.
    static int SlotColour(BattleSlotId slot)
    {
        try
        {
            var c = Services.Get(KingArt.UI.DataBindingItems.InGameHud.MiniMapModuleViewModel._battleManager)?.GetBattleSlotColor(slot, false);
            return c is { } k ? ChartLook.Rgb(k.r, k.g, k.b) : -1;
        }
        catch (Exception e) { if (once.Fresh("colour", Plugin.L)) Plugin.L.LogInfo($"player colours unreadable: {e.GetType().Name}: {e.Message}"); return -1; }
    }

    static void Describe(BattleView bv, BattleSlotId slot)
    {
        var p = Now.Of((int)slot);
        var all = bv.BattleParticipantSystemActor; var me = bv.LocalPlayerBattleSlotId;
        p.Me = (int)slot == (int)me;
        p.Ours = p.Me || all.IsAlly(me, slot);
        p.Colour = SlotColour(slot);
        string name = null; bool ai = false;
        try { name = all.GetOperatorName(slot); ai = all.IsAiOperated(slot); } catch { } // the waves' slot can have no operator
        // The game's own AI players only have the text key of their difficulty as a name.
        if (!string.IsNullOrWhiteSpace(name) && !ai && !name.EndsWith("_label", StringComparison.Ordinal)) { p.Name = Names.Plain(name); return; }
        p.Name = all.GetFaction(slot) switch
        {
            KingArt.BattleLib.Config.Faction.SpaceMarine => "Space Marines",
            KingArt.BattleLib.Config.Faction.Ork => "Orks",
            KingArt.BattleLib.Config.Faction.Necron => "Necrons",
            KingArt.BattleLib.Config.Faction.AdeptusMechanicus => "Adeptus Mechanicus",
            KingArt.BattleLib.Config.Faction.ImperialGuard => "Imperial Guard",
            _ => p.Ours ? "Computer ally" : Now.LastStand ? "Waves" : "Opponent",
        };
    }

    static void Each<T>(MessageLog log, Action<T> handle) where T : AbstractMessage
    {
        if (unreadable.Contains(typeof(T))) return;
        MessageSourceList<T> list;
        try { list = log.GetMessageSource<T>(); }
        catch (Exception e)
        {
            // One kind changed by a game update must not cost the others. What it feeds stays at zero.
            unreadable.Add(typeof(T));
            Plugin.L.LogWarning($"{typeof(T).Name} cannot be read in this game version, so part of the report is missing: {e.GetType().Name}: {e.Message}");
            return;
        }
        if (list == null) return;
        for (int i = 0, n = list.Count; i < n; i++) { var m = list[i]; if (m != null) handle(m); }
    }

    static void Count(BattleView bv)
    {
        double time = UnityEngine.Time.unscaledTimeAsDouble;
        var mode = Now.LastStand ? LastStandMode(bv) : null;
        if (mode != null)
        {
            int wave = mode.CurrentWave;
            if (wave != Now.Wave && Plugin.Verbose.Value) Plugin.L.LogInfo($"wave {Now.Wave} to {wave} at {Report.Clock(Now.Seconds)}, score {mode.Score:0}");
            bool next = wave > Now.Wave && Now.Wave > 0;
            Now.Wave = wave; Now.Score = mode.Score;
            if (next) Save(); // a crash late in a long run must not cost the report
        }
        Now.Time(Math.Clamp(time - lastTime, 0, 1)); // no ticks while paused; a long gap is not battle time
        lastTime = time;

        var log = bv._endOfNextTickSubs?._log;
        if (log == null) { if (once.Fresh("nolog", Plugin.L)) Plugin.L.LogWarning("no message log on this battle: nothing can be counted"); return; }

        Each<EntitySpawnedMessage>(log, m =>
        {
            unknown.Remove(m.EntityId); dead.Remove(m.EntityId); ForgetDeath(m.EntityId);
            seen[m.EntityId] = new Seen { Id = m.EntityIdentifier, Slot = (int)m.BattleSlotId, Type = m.EntityType, Unit = -1 };
            Noted(m.EntityId, m.EntityIdentifier, m.EntityType);
            if (m.EntityType == EntityType.DownedHero && Has((int)m.BattleSlotId)) Now.Down((int)m.BattleSlotId, m.EntityIdentifier);
        });
        Each<UnitMemberAttachedMessage>(log, m => { if (Find(bv, m.MemberEntityId) is { } s) Join(bv, m.MemberEntityId, s, m.UnitEntityId); });
        AskSquads(bv);
        Each<BattleSlotChangedMessage>(log, m => { if (Find(bv, m.EntityId) is { } s) s.Slot = (int)m.NewBattleSlotId; });
        Each<EntityConvertedMessage>(log, m => { if (Find(bv, m.EntityId) is { } s) { s.Id = m.EntityIdentifier; s.Slot = (int)m.BattleSlotId; s.Type = m.EntityType; } });

        Each<DamageReceivedMessage>(log, m =>
        {
            hit.Add(m.ReceiverEntityId);
            var to = Find(bv, m.ReceiverEntityId); var by = Find(bv, m.AttackerEntityId);
            if (to == null || by == null) { if (m.Damage > 0) unresolved++; return; }
            if (Enemies(bv, by.Slot, to.Slot)) Now.Damage(by.Slot, Unit(bv, by), to.Slot, Unit(bv, to), m.Damage);
        });
        // Only logged: shows whether burning and the like is already part of the damage above.
        Each<DamageOverTimeDamageTriggeredMessage>(log, m => overTime += m.Damage);

        ReadHits(bv);
        Each<EntityRemovedMessage>(log, m =>
        {
            AsTheGame(bv, m);
            if (m.RemovalType != EntityRemovalType.FatalDamage || m.EntityType is not (EntityType.Model or EntityType.Vehicle or EntityType.Structure)) return;
            if (!dead.Add(m.EntityId)) return;
            int victim = (int)m.BattleSlotId;
            if (!Has(victim)) return;
            var it = Find(bv, m.EntityId);
            string name = it != null ? Unit(bv, it) : m.Identifier?.ValueOr((string)null);
            Now.Loss(victim, name);
            var by = Find(bv, m.AttackerEntityId);
            int killer = (int)m.AttackerBattleSlotId;
            string cause = Report.Cause(m.AbilityDeathCauseIdentifier, m.AttackerWeaponIdentifierOnDeath);
            if (!Has(killer) && by != null) killer = by.Slot;
            // The message names whoever hit the squad last, which is often not the one who killed this model.
            if (m.EntityType != EntityType.Structure)
            {
                if (Killer(bv, m.EntityId, it?.Unit ?? -1, m.AttackerWeaponIdentifierOnDeath, m.AbilityDeathCauseIdentifier) is { } real)
                {
                    if (real.By != by) differ++;
                    by = real.By; killer = by.Slot; cause = real.Cause ?? cause;
                }
                else guessed++;
            }
            if (!Has(killer)) { if (!Now.Of(victim).Ours) Now.Unclaimed++; return; }
            if (Enemies(bv, killer, victim)) Now.Kill(killer, by == null ? null : Unit(bv, by), cause, name, whole: false);
        });
        Each<UnitRemovedMessage>(log, m =>
        {
            if (m.RemovalType != EntityRemovalType.FatalDamage || !dead.Add(m.EntityId)) return;
            var by = Find(bv, m.AttackerEntityId);
            string cause = Report.Cause(m.AbilityDeathCauseIdentifier, m.AttackerWeaponIdentifier);
            // A squad goes to whoever killed its last model.
            if (!lastFate.Remove(m.EntityId, out var fate)) fate = Strongest(m.EntityId, int.MaxValue, m.AttackerWeaponIdentifier, m.AbilityDeathCauseIdentifier);
            if (Known(bv, fate) is { } real) { by = real.By; cause = real.Cause ?? cause; }
            squads.Remove(m.EntityId);
            if (by == null || !Has(by.Slot) || !Has((int)m.BattleSlotId) || !Enemies(bv, by.Slot, (int)m.BattleSlotId)) return;
            Now.Kill(by.Slot, Unit(bv, by), cause, m.Identifier, whole: true);
        });
        Each<GameFinishedMessage>(log, m =>
        {
            bool us = m.AffectedTeamIds?.Any(t => (int)t == (int)bv.LocalPlayerTeamId) == true;
            Now.Result = m.GameFinishedResult switch
            {
                GameFinishedResult.Draw => "Draw.",
                GameFinishedResult.MatchVictory => us ? "Won." : "Lost.",
                _ => us ? "Lost." : "Won.",
            };
        });
    }

    // The result screen's "killed" is squads plus vehicles, by the last attacker of the squad, and not those killed
    // by buildings. Counted only for the check at the end, to prove that we see every message.
    static void AsTheGame(BattleView bv, EntityRemovedMessage m)
    {
        if (m.RemovalType != EntityRemovalType.FatalDamage || m.EntityType is not (EntityType.Unit or EntityType.Vehicle)) return;
        if (m.EntityType == EntityType.Unit) gameLost[(int)m.BattleSlotId] = gameLost.GetValueOrDefault((int)m.BattleSlotId) + 1;
        if (Find(bv, m.AttackerEntityId) is { Type: EntityType.Unit or EntityType.Model or EntityType.Vehicle } by) gameKills[by.Slot] = gameKills.GetValueOrDefault(by.Slot) + 1;
    }

    static bool Has(int slot) => Now.Players.ContainsKey(slot);

    static bool Enemies(BattleView bv, int a, int b)
    {
        if (a == b || !Has(a) || !Has(b)) return false;
        if (!enemies.TryGetValue((a, b), out bool yes)) enemies[(a, b)] = yes = bv.BattleParticipantSystemActor.IsEnemy((BattleSlotId)a, (BattleSlotId)b);
        return yes;
    }

    static Seen Find(BattleView bv, int entity)
    {
        if (entity < 0) return null;
        if (seen.TryGetValue(entity, out var s)) return s;
        if (unknown.Contains(entity)) return null;
        if (!bv.EntitySystemActor.TryGetActor(entity, out var info) || info == null) { unknown.Add(entity); return null; }
        int unit = -1;
        if (info.Type is EntityType.Model or EntityType.Vehicle && !bv.UnitSystemActor.TryGetUnitEntityId(entity, out unit)) unit = -1;
        seen[entity] = s = new Seen { Id = info.Identifier, Slot = (int)info.BattleSlotId, Type = info.Type, Unit = -1 };
        Noted(entity, s.Id, s.Type);
        if (s.Type == EntityType.Unit && Now != null && Names.KindOf(s.Id) == Kind.Hero) Now.Hero(s.Slot, s.Id);
        if (unit >= 0) Join(bv, entity, s, unit);
        return s;
    }

    static void Noted(int entity, string id, EntityType type)
    {
        if (type is EntityType.Model or EntityType.Vehicle) loose[entity] = 0;
        if (type is EntityType.Vehicle) Names.Rough(id, Kind.Vehicle);
        else if (type is EntityType.Structure) Names.Rough(id, Kind.Structure);
    }

    static void Join(BattleView bv, int entity, Seen s, int unit)
    {
        Enlist(entity, s.Unit, unit);
        s.Unit = unit; loose.Remove(entity);
        if (Find(bv, unit) is { } squad) Names.Learn(s.Id, squad.Id);
    }

    // Not every model says it joined a squad (vehicles do not). Asked while it lives, because the game forgets it at its death.
    static void AskSquads(BattleView bv)
    {
        if (loose.Count == 0) return;
        foreach (int entity in loose.Keys.ToList())
        {
            if (seen.TryGetValue(entity, out var s) && bv.UnitSystemActor.TryGetUnitEntityId(entity, out int unit) && unit >= 0) Join(bv, entity, s, unit);
            else if (++loose[entity] > 40 || dead.Contains(entity)) loose.Remove(entity);
        }
    }

    // The squad's name for one of its models: "Intercessors", not the model's own code.
    static string Unit(BattleView bv, Seen s)
    {
        if (s.Type is not (EntityType.Model or EntityType.Vehicle)) return s.Id;
        return s.Unit >= 0 && Find(bv, s.Unit) is { } unit ? unit.Id : s.Id;
    }

    // Called from a frame too: leaving a battle ends the ticks without a last message.
    internal static void CheckLeft()
    {
        if (Live && Battle.Instance == null) Finish("Left before the end.", null);
    }

    static void Finish(string result, BattleView bv)
    {
        Now.Result = result; Now.Done = true; counting = false;
        var us = Now.Ours();
        Plugin.L.LogInfo($"report done: {(Now.LastStand ? $"wave {Now.Wave}, " : "")}{us.Kills} kills, {us.Squads} squads, {us.Damage:0} damage, {us.Lost} lost. {result} "
            + $"({ticks} ticks, {(ticks == 0 ? 0 : watch.Elapsed.TotalMilliseconds / ticks):0.000} ms each, slowest {slowest:0.0}; {Now.Unclaimed} kills without a killer, {unresolved} hits by or on something unknown, {overTime:0} damage over time)");
        Plugin.L.LogInfo($"killers: {own} from the killing hit, {strongest} from the squad's strongest hit, {guessed} only from the last hit on the squad; that last hit was another's in {differ}");
        if (bv != null) Compare(bv);
        Plugin.L.LogInfo("no ability or weapon named: " + Now.Unnamed(Names.Of));
        Plugin.L.LogInfo(Names.Summary());
        Plugin.L.LogInfo(Names.Classes());
        if (Save() is { } saved) Plugin.L.LogInfo($"saved {saved}");
    }

    internal static string Folder => Path.Combine(BepInEx.Paths.BepInExRootPath, "BattleBreakdowns");

    static string Save()
    {
        if (!Plugin.SaveFile.Value || Now.Empty) return null;
        try
        {
            Directory.CreateDirectory(Folder);
            string map = string.Concat((Now.Map.Length > 0 ? Now.Map : "battle").Select(c => char.IsLetterOrDigit(c) || c is '_' or '-' ? c : '_'));
            string file = Path.Combine(Folder, $"{Now.Key}_{map}.txt");
            Store.Save(file, Now.Text(Names.Of, Names.KindOf));
            Store.Save(Path.ChangeExtension(file, Store.Extension), Store.Write(Now, Names.Of, Names.KindOf));
            return Path.GetFileName(file);
        }
        catch (Exception e) { if (once.Fresh("save", Plugin.L)) Plugin.L.LogWarning($"the report could not be saved: {e.Message}"); return null; }
    }

    // The game keeps a few totals per player for its own result screen. Ours next to them, in the log.
    static void Compare(BattleView bv)
    {
        try
        {
            foreach (var p in Now.Players.Values.Where(p => p.Ours))
            {
                float Game(StatisticType t) => (float)bv.StatisticSystemActor.GetStatistic(t, (BattleSlotId)p.Slot);
                Plugin.L.LogInfo($"check slot {p.Slot}: kills {p.Total.Kills} and {p.Total.Squads} squads, {gameKills.GetValueOrDefault(p.Slot)} by the game's rule (game {Game(StatisticType.EntityKilled):0}), "
                    + $"lost {p.Total.Lost}, {gameLost.GetValueOrDefault(p.Slot)} squads (game {Game(StatisticType.EntityLost):0}), damage {p.Total.Damage:0} (game {Game(StatisticType.DamageDealt):0}), buildings (game {Game(StatisticType.StructuresDestroyed):0})");
            }
        }
        catch (Exception e) { Plugin.L.LogInfo($"the game's own totals could not be read: {e.GetType().Name}: {e.Message}"); }
    }
}
