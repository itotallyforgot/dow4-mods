// Places Convergences of Dominion (the Necron income building) for the local player.
//
// Unlike the other income buildings this one is not an upgrade on a resource point: the player puts it
// anywhere on the Power Matrix, and it earns by the new ground its own circle covers (added area / map area /
// players on the team; terrain does not count). So this does what
// the HUD's build cursor does: pick a spot, let the game's own placement check accept or correct it, ask
// the game what it would earn there, and send the same StartConstruction order a click sends.
// Evidence for every call and for the structure's name: dow4/docs/adr/0001-auto-economy-plugin.md, 0.3.0.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Assets.Code.Gameplay.Construction;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using KingArt.BattleLib;
using KingArt.BattleLib.Actors;
using KingArt.BattleLib.Actors.Construction;
using KingArt.BattleLib.Factions;
using KingArt.BattleLib.Navigation;
using KingArt.BattleLib.Production;
using KingArt.BattleLib.StructurePlacement;
using KingArt.Data;
using KingArt.GameLib;
using SpareKit.Regions;
using Vectrics;

namespace AutoEconomy;

static class Convergence
{
    // The game's own "Convergence construction finished" statistic and the skirmish AI's agent for this
    // building both compare against this identifier.
    internal const string Structure = "bdg_nec_production1_s1";

    const int ScanTicks = 30;          // how often the entity list is read
    const int ConfirmTicks = 90;       // an order with no new building after this was refused
    const int RetryTicks = 150;        // wait after a refusal or a failed search
    const int NothingTicks = 300;      // wait after a search that found no spot worth it
    const int LostTicks = 3600;        // how long to stay away from where one was destroyed
    const int AnswerTicks = 60;        // give up on income previews after this
    const int StaleTicks = 300;        // search again if the Dominion for a chosen spot takes this long
    const int MaxCandidates = 48, MaxLegal = 3;
    const float Spacing = 12f, MaxShift = 10f, LostRange = 35f, RefusedRange = 8f;
    const double BudgetMs = 4;         // placement checks per pass; at least one always runs

    sealed class Offer { public float X, Y, NewArea, Income, Preview = float.NaN; public int Tick; }
    sealed class Order { public float X, Y, Preview; public string Cost; public int Tick; public HashSet<int> Before; }
    struct Ban { public Disc Area; public int Until; }

    static readonly Dictionary<int, (float x, float y)> standing = new(); // own Convergences, finished or not
    static readonly List<Ban> bans = new();
    static readonly List<Disc> enemies = new(), matrix = new(), coming = new();
    static (float x, float y)? home;
    static Queue<Spot> toCheck;        // candidates the game has not judged yet
    static List<Offer> offers;         // legal spots, waiting for their income previews
    static Offer target;               // the chosen spot, waiting for its Dominion
    static Order order;
    static int nextScan, nextTry, askedAt = -1, judged;
    static double judgedMs;
    static float radius, bestRate;     // bestRate: most income per share of new ground seen this battle
    static ContinuousStructurePlacement placement;
    static Il2CppReferenceArray<AbstractStructurePlacementRule> rules;
    static StructurePlacementSettings settings;

    // Per-battle state; called on the first tick of each battle.
    internal static void Reset()
    {
        standing.Clear(); bans.Clear(); enemies.Clear(); matrix.Clear(); coming.Clear();
        home = null; order = null; nextScan = nextTry = 0; radius = bestRate = 0;
        StopSearch();
        placement = null; rules = null; settings = null;
    }

    static void StopSearch() { toCheck = null; offers = null; target = null; askedAt = -1; judged = 0; judgedMs = 0; }

    static void Wait(int now, int ticks) { StopSearch(); nextTry = now + ticks; }

    // True while a search or a chosen spot is open, so EcoTick steps it more often than a normal pass.
    internal static bool Busy => order != null || toCheck != null || offers != null;

    // One step. True: Dominion is spoken for, so the upgrades leave it alone. Convergences are the main
    // Necron income (the user's rule, 2026-12-13), so they come before every upgrade while a spot is worth it.
    internal static bool Run(BattleView bv, Game g)
    {
        if (!Plugin.BuildConvergences.Value) { StopSearch(); return false; }
        var me = bv.LocalPlayerBattleSlotId;
        int now = bv.CurrentTick;
        var opt = FindOption(bv, me);
        if (opt == null) { StopSearch(); return false; } // not Necrons, or not offered in this mission

        if (now >= nextScan || order != null) { Scan(bv, me, now); nextScan = now + ScanTicks; }
        if (order != null) { Confirm(now); return true; }
        if (now < nextTry) return false;

        string no = Unavailable(opt);
        if (no != null) { Diag.Once("conv-" + no, $"Convergence: not available now ({no})"); StopSearch(); return false; }
        if (standing.Count >= Plugin.MaxConvergences.Value) { Diag.Once("conv-max", $"Convergence: {standing.Count} standing, the maximum you set"); StopSearch(); return false; }

        if (target != null && now - target.Tick > StaleTicks) StopSearch(); // the Matrix or the enemy may have moved
        if (target != null) return Buy(bv, g, me, opt, now);
        if (offers != null && toCheck == null) Choose(now);
        else if (toCheck != null) Check(bv, now);
        else Start(bv, now);
        return now >= nextTry; // a search that found nothing has just set a wait: let the upgrades spend
    }

    static ConstructionOptionActor FindOption(BattleView bv, BattleSlotId me)
    {
        var all = new Il2CppSystem.Collections.Generic.List<ConstructionOptionActor>();
        bv.ConstructionSystemActor.GetGlobalConstructionOptions(me, all);
        foreach (var o in all)
            if (o?._model?.StructureIdentifier == Structure) return o;
        return null;
    }

    static string Unavailable(ConstructionOptionActor o)
        => o.Hidden ? "hidden"
         : o.Status != ConstructionOptionModel.ConstructionOptionStatus.Visible ? $"{o.Status}, {o.LockedReason}"
         : o.ConditionsActor != null && !o.ConditionsActor.AllValid ? "a requirement is missing"
         : null;

    // Own Convergences, the headquarters, enemies in sight and the Matrix circles. Entities are listed the
    // way Cheeky Cheats does it, which has run in many battles; the game never enumerates
    // EntitySystemActor's own dictionary, so that enumerator may not exist in the native build.
    static void Scan(BattleView bv, BattleSlotId me, int now)
    {
        var ents = bv.EntitySystemActor; var parts = bv.BattleParticipantSystemActor; var structs = bv.StructureSystemActor;
        var seen = new HashSet<int>();
        enemies.Clear();
        float range = Plugin.AvoidEnemyRange.Value;
        bool InSight(EntityInfoActor i) => range > 0 && i.Visible && i.BattleSlotId != me && parts.IsEnemy(me, i.BattleSlotId);

        foreach (var kv in structs._entityIdToStructureActorId)
        {
            int id = kv.Key;
            if (!ents.TryGetActor(id, out var info)) continue;
            string name = info.BattleSlotId == me ? info.Identifier : null;
            bool conv = name == Structure, hq = home == null && name != null && name.StartsWith("bdg_nec_hq_");
            if (conv) seen.Add(id);
            if (!conv && !hq && !InSight(info)) continue;
            if (!StructureAt(structs, id, out var p)) continue;
            if (conv) standing[id] = p;
            else if (hq) home = p;
            else enemies.Add(new Disc(p.x, p.y, range));
        }
        if (range > 0)
        {
            var units = bv.UnitSystemActor; var ids = units.GetAllUnitEntityIDs(); var sp = bv.SpatialSystemActor;
            for (int i = 0; i < ids.Count; i++)
            {
                int id = ids[i];
                if (!ents.TryGetActor(id, out var info) || !InSight(info)) continue;
                if (!sp.HasSpatialModel(id, out var sid)) { Diag.Once("conv-nomodel", $"Convergence: no position for enemy unit {info.Identifier}; it is ignored"); continue; }
                var v = sp.GetSpatialModelActor(sid).Position;
                enemies.Add(new Disc(v.X, v.Y, range));
            }
        }
        foreach (var id in standing.Keys.Where(k => !seen.Contains(k)).ToList())
        {
            var p = standing[id]; standing.Remove(id);
            bans.Add(new Ban { Area = new Disc(p.x, p.y, LostRange), Until = now + LostTicks });
            Plugin.L.LogInfo($"Convergence lost (entity {id}) at {p.x:0},{p.y:0}; not building near there for a while");
        }
        bans.RemoveAll(b => b.Until <= now);

        matrix.Clear(); coming.Clear();
        var srs = bv.ScarabifiedRealmSystemActor;
        var team = bv.LocalPlayerTeamId;
        var onMatrix = new HashSet<int>();
        for (int i = 0; i < srs._structureCount; i++)
        {
            var s = srs._structures[i];
            if (parts.GetBattleSlotTeam(s.BattleSlotId) != team || !StructureAt(structs, s.EntityId, out var p)) continue;
            float r = Math.Max(s.Radius, s.NextRadius);
            if (r <= 1f) continue;
            matrix.Add(new Disc(p.x, p.y, r)); onMatrix.Add(s.EntityId);
        }
        foreach (var kv in standing)
            if (!onMatrix.Contains(kv.Key) && radius > 0) coming.Add(new Disc(kv.Value.x, kv.Value.y, radius));
    }

    static bool StructureAt(StructureSystemActor structs, int id, out (float x, float y) p)
    {
        p = default;
        if (!structs.IsStructure(id, out var sid)) return false;
        var v = structs.GetStructureActor(sid).Position;
        p = (v.X, v.Y);
        return true;
    }

    // Ranks candidates by new ground near home and sets up the game's placement check.
    static void Start(BattleView bv, int now)
    {
        if (settings == null && !Prepare(bv)) { Wait(now, NothingTicks); return; }
        Scan(bv, bv.LocalPlayerBattleSlotId, now); // radius is known now, so unfinished ones count
        var avoid = enemies.Concat(bans.Select(b => b.Area)).ToList();
        var spots = Spots.Candidates(matrix, coming, avoid, radius, Plugin.MinNewGround.Value / 100f, Spacing, MaxCandidates, home);
        if (spots.Count == 0)
        {
            if (Diag.Fresh($"conv-none-{standing.Count}")) Plugin.L.LogInfo($"Convergence: no spot with {Plugin.MinNewGround.Value}% new ground ({matrix.Count} circles, {enemies.Count} enemies in sight, {bans.Count} areas to avoid)");
            Wait(now, NothingTicks);
            return;
        }
        toCheck = new Queue<Spot>(spots); offers = new List<Offer>();
    }

    // The same objects ConstructionPlacementInputMode builds for the HUD cursor: its settings from the
    // structure's data, its placement configuration and its twelve rules, in its order.
    static bool Prepare(BattleView bv)
    {
        if (!StructureData.TryGetData(Structure, out var data) || data?.SimulationData == null)
        { Diag.Once("conv-nodata", $"Convergence: no structure data for {Structure}"); return false; }
        var sim = data.SimulationData;
        radius = sim.ScarabifiedRealmData.BaseRadius;
        if (!(radius > 1f)) { Diag.Once("conv-noradius", $"Convergence: {Structure} has no Matrix radius ({radius})"); return false; }
        rules = new Il2CppReferenceArray<AbstractStructurePlacementRule>(new AbstractStructurePlacementRule[]
        {
            new PlayableAreaPlacementRule(), new VisionRangePlacementRule(), new ScarabifiedRealmPlacementRule(),
            new ForbidBlockPathPlacementRule(), new PreviewGhostPlacementRule(), new BlockExitPlacementRule(),
            new BlockCoverPlacementRule(), new ForbidRampsPlacementRule(), new BlockFightObstaclesPlacementRule(),
            new BlockPointColliderPlacementRule(), new BlockCratesPlacementRule(), new ScriptingBlockersPlacementRule(),
        });
        var nav = bv.NavigationSystemActor;
        placement = new ContinuousStructurePlacement("StructurePlacementData_ingame", nav.GetShapeConstraintMesh(NavMeshType.Ground),
            nav.GetRegions(NavMeshType.Ground), new MinkowskyMeshInstance(),
            new FreeStructurePlacementVisualizer().Cast<IFreeStructurePlacementVisualizer>());
        settings = new StructurePlacementSettings(Structure, sim.Colliders, sim.ColliderBounds, sim.ColliderOffset, sim.ExitPosition, sim.ExitDirection,
            data.PlacementRequirements, data.IgnorePointColliderForPlacement, data.AllowPlacingOnRamps);
        Plugin.L.LogInfo($"Convergence: {Structure}, Matrix radius {radius:0.#}, builds itself {sim.CanConstructByItself}");
        return true;
    }

    // Lets the game accept, shift or refuse candidates, best first, a few milliseconds per pass, then asks
    // for the income of the legal ones.
    static void Check(BattleView bv, int now)
    {
        var nav = bv.NavigationSystemActor; var srs = bv.ScarabifiedRealmSystemActor;
        placement.SetOriginMesh(nav.GetShapeConstraintMesh(NavMeshType.Ground), nav.GetRegions(NavMeshType.Ground));
        var sw = Stopwatch.StartNew();
        do
        {
            var s = toCheck.Dequeue(); judged++;
            bool ok = placement.LegalizeOnce(new Vector2D(s.X, s.Y), 0f, settings, rules, out Vector2D at, recordDebugInfo: false);
            if (!ok || Spots.Dist2(at.X, at.Y, s.X, s.Y) > MaxShift * MaxShift) continue;
            if (!srs.IsInsideScarabifiedRealm(bv.LocalPlayerTeamId, at)) continue;
            if (enemies.Any(d => d.Contains(at.X, at.Y)) || bans.Any(b => b.Area.Contains(at.X, at.Y))) continue;
            offers.Add(new Offer { X = at.X, Y = at.Y, NewArea = s.NewArea });
        }
        while (toCheck.Count > 0 && offers.Count < MaxLegal && sw.Elapsed.TotalMilliseconds < BudgetMs);
        judgedMs += sw.Elapsed.TotalMilliseconds;

        if (toCheck.Count > 0 && offers.Count < MaxLegal) return;
        toCheck = null;
        if (Diag.Fresh($"conv-search-{standing.Count}")) Plugin.L.LogInfo($"Convergence: {offers.Count} of {judged} spots legal, checked in {judgedMs:0.0} ms, {standing.Count} standing");
        if (offers.Count == 0)
        {
            if (Diag.Fresh($"conv-illegal-{standing.Count}")) Plugin.L.LogInfo("Convergence: the game refuses every candidate spot for now");
            Wait(now, RetryTicks);
            return;
        }
        askedAt = now;
        foreach (var o in offers)
        {
            var offer = o;
            // The HUD shows this figure times 60, as Dominion per minute.
            srs.RequestPeekAddedDominionIncome(new Vector2D(o.X, o.Y), radius, (Action<float>)(perSecond => offer.Preview = perSecond * 60f));
        }
    }

    static void Choose(int now)
    {
        if (offers.Any(o => float.IsNaN(o.Preview)))
        {
            if (now - askedAt < AnswerTicks) return;
            Diag.Once("conv-noanswer", "Convergence: the game did not answer an income preview");
        }
        // Income is added area / map area / players on the team, so on one map it ranks spots exactly as new
        // ground does, until the team's coverage reaches the curve's cap. From there new ground pays a lower
        // rate or nothing, so the rate is watched and building pauses once it has clearly dropped.
        Offer best = null; float bestScore = 0, top = 0;
        foreach (var o in offers)
        {
            if (float.IsNaN(o.Preview)) continue;
            float income = Spots.Expected(o.Preview, o.X, o.Y, radius, matrix, coming);
            float ground = Spots.NewArea(o.X, o.Y, radius, matrix), rate = ground > 0f ? o.Preview / ground : 0f;
            bestRate = Math.Max(bestRate, rate); top = Math.Max(top, income);
            if (income <= 0.01f || Spots.Capped(rate, bestRate)) continue;
            float score = Spots.Score(income, Away(o.X, o.Y));
            if (best == null || score > bestScore) { best = o; bestScore = score; o.Income = income; }
        }
        if (best == null)
        {
            if (Diag.Fresh($"conv-poor-{standing.Count}")) Plugin.L.LogInfo($"Convergence: paused, another one would add only {top:0.0}/min (income cap near); upgrades may spend, checking again every {NothingTicks} ticks");
            Wait(now, NothingTicks);
            return;
        }
        best.Tick = now;
        target = best;
    }

    static float Away(float x, float y) => home is { } h ? MathF.Sqrt(Spots.Dist2(h.x, h.y, x, y)) : 0f;

    // Orders the chosen spot, or keeps the Dominion for it until it is affordable.
    static bool Buy(BattleView bv, Game g, BattleSlotId me, ConstructionOptionActor opt, int now)
    {
        var price = opt.BuildCost;
        string cost = Eco.Cost(price);
        string what = $"Convergence at {target.X:0},{target.Y:0} for {cost}, +{target.Income:0.0}/min, {target.NewArea * 100:0}% new ground";
        if (Plugin.ProbeOnly.Value)
        {
            Plugin.L.LogInfo($"probe: would build {what}");
            Wait(now, NothingTicks);
            return false;
        }
        string shortBy = Eco.Shortfall(bv.ResourceSystemActor, me, price);
        if (shortBy != null)
        {
            if (Diag.Fresh($"conv-wait-{standing.Count}")) Plugin.L.LogInfo($"saving for {what}: {shortBy}");
            return true;
        }
        g.StartConstruction(me, opt.ModelId, new Vector2D(target.X, target.Y), 0f, false);
        order = new Order { X = target.X, Y = target.Y, Preview = target.Income, Cost = cost, Tick = now, Before = new HashSet<int>(standing.Keys) };
        if (Plugin.Verbose.Value) Plugin.L.LogInfo($"ordered {what}");
        StopSearch();
        return true;
    }

    static void Confirm(int now)
    {
        foreach (var kv in standing)
        {
            if (order.Before.Contains(kv.Key)) continue;
            Plugin.L.LogInfo($"built Convergence (entity {kv.Key}) at {kv.Value.x:0},{kv.Value.y:0} for {order.Cost}, expected +{order.Preview:0.0}/min, {standing.Count} standing");
            order = null;
            return;
        }
        if (now - order.Tick < ConfirmTicks) return;
        Plugin.L.LogInfo($"rejected Convergence at {order.X:0},{order.Y:0}; trying elsewhere in {RetryTicks} ticks");
        bans.Add(new Ban { Area = new Disc(order.X, order.Y, RefusedRange), Until = now + LostTicks });
        order = null;
        Wait(now, RetryTicks);
    }

    // For the periodic summary line: what the game says the standing Convergences earn.
    internal static string Summary(BattleView bv)
    {
        if (standing.Count == 0) return "";
        float sum = 0;
        foreach (var id in standing.Keys)
        {
            bv.ScarabifiedRealmSystemActor.GetScarabifiedStructureContribution(id, out float income, out _);
            sum += income;
        }
        return $" convergences={standing.Count} earning={sum * 60f:0.0}/min";
    }
}
