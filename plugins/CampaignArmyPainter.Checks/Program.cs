using System;
using System.Collections.Generic;
using CampaignArmyPainter;
using ConquestColours;

int checks = 0, failed = 0;
void Eq<T>(string description, T actual, T expected)
{
    checks++;
    if (EqualityComparer<T>.Default.Equals(actual, expected)) return;
    failed++;
    Console.Error.WriteLine($"{description}: expected {expected}; got {actual}");
}

var ranks = Rules.Assign(new BattleMember[] { new(9, 2, 2), new(0, 1, 1), new(6, 1, 2),
    new(3, 2, 2), new(5, 2, 3), new(12, 2, 2), new(10, 2, 1) }, 0);
Eq("player", ranks[0], new RuleKey(Role.YourArmy, 1, 1));
Eq("Ork ally", ranks[6], new RuleKey(Role.Ally, 2, 1));
Eq("first Ork enemy", ranks[3], new RuleKey(Role.Enemy, 2, 1));
Eq("second Ork enemy", ranks[9], new RuleKey(Role.Enemy, 2, 2));
Eq("third Ork enemy", ranks[12], new RuleKey(Role.Enemy, 2, 3));
Eq("enemy of another faction", ranks[5], new RuleKey(Role.Enemy, 3, 1));
Eq("mirror enemy", ranks[10], new RuleKey(Role.Enemy, 1, 1));
Eq("only enemy uses primary", Rules.Assign(new BattleMember[] { new(0, 1, 1), new(9, 2, 2) }, 0)[9].Rank, 1);
Eq("unknown player leaves slots alone", Rules.Assign(new BattleMember[] { new(2, 1, 1) }, 0).Count, 0);

var primary = ranks[3];
var secondary = ranks[9];
var tertiary = ranks[12];
string Read(RuleKey key) => key.Rank == 1 ? "Goffs [goffs]" : key.Rank == 2 ? "Bad Moons [badmoons]" : Rules.Primary;
Eq("explicit secondary", Rules.Effective(secondary, Read), (secondary, "Bad Moons [badmoons]"));
Eq("tertiary inherits primary", Rules.Effective(tertiary, Read), (primary, "Goffs [goffs]"));
Eq("unset secondary inherits primary", Rules.Effective(secondary, k => k.Rank == 1 ? Rules.Selection : null),
    (primary, Rules.Selection));
Eq("stock secondary is explicit", Rules.Effective(secondary, _ => Rules.Stock), (secondary, Rules.Stock));
Eq("no distinct rule for ranks beyond tertiary", Rules.Effective(tertiary with { Rank = 4 }, Read),
    (primary, "Goffs [goffs]"));
Eq("label with brackets", Rules.SchemeId("Blood [Cave] Boyz [scheme-id]"), "scheme-id");
Eq("legacy own choice still defaults to selection", Rules.Default(ranks[0], false), Rules.Selection);
Eq("new allies start stock", Rules.Default(ranks[6], false), Rules.Stock);
Eq("legacy all factions keeps painting", Rules.Default(primary, true), Rules.Selection);
Eq("inherited secondary starts unset", Rules.Default(secondary, true), Rules.Primary);

var pool = new SchemeInfo[] { new("goffs", "Goffs", true, false, false),
    new("badmoons", "Bad Moons", true, false, false), new("mine", "My scheme", false, false, false) };
var store = new PickStore();
string Pick(PickStore s, string mode = Rules.RandomAll) => Rules.Resolve(mode, null, pool, new[] { "mine" }, s, "story:c01", primary);
var first = Pick(store);
Eq("random avoids own scheme", first == "mine", false);
Eq("random is stable", Pick(store), first);
Eq("saved random survives reload", Pick(PickStore.Deserialize(store.Serialize(), out _)), first);
store.Reroll("story:c01");
Eq("reroll changes when possible", Pick(store) == first, false);
Eq("only custom candidate can be used even if it is own", Pick(store, Rules.RandomMine), "mine");
// RandomEachBattle rerolls the battle's scope as it loads: every battle differs from the one before,
// and other scopes keep their picks.
var battles = new PickStore();
string NextBattle(string scope) { battles.Reroll(scope); return Rules.Resolve(Rules.RandomAll, null, pool, new[] { "mine" }, battles, scope, primary); }
var lastStand = Rules.Resolve(Rules.RandomAll, null, pool, new[] { "mine" }, battles, "laststand", primary);
string before = NextBattle("story:c01");
bool everyBattleNew = true;
for (int i = 0; i < 6; i++) { string next = NextBattle("story:c01"); everyBattleNew &= next != before && next != "mine"; before = next; }
Eq("each battle gets a new random scheme", everyBattleNew, true);
Eq("other scopes keep their pick", Rules.Resolve(Rules.RandomAll, null, pool, new[] { "mine" }, battles, "laststand", primary), lastStand);

var enemyOrk = new RuleKey(Role.Enemy, 2, 2);
var gorgutz = new RuleKey(Role.Story, 2, 2);
Func<RuleKey, string> Only(RuleKey set, string choice) => k => k == set ? choice : Rules.Default(k, false);
Eq("named force beats its rank", Rules.WithForce(enemyOrk, 2, Only(gorgutz, "Goffs [goffs]")), gorgutz);
Eq("named force applies to an ally", Rules.WithForce(ranks[6], 2, Only(gorgutz, "Goffs [goffs]")), gorgutz);
Eq("unset force keeps its rank", Rules.WithForce(enemyOrk, 2, Only(gorgutz, Rules.FromRole)), enemyOrk);
Eq("blank force keeps its rank", Rules.WithForce(enemyOrk, 2, Only(gorgutz, " ")), enemyOrk);
Eq("force can be stock", Rules.WithForce(enemyOrk, 2, Only(gorgutz, Rules.Stock)), gorgutz);
Eq("unknown force keeps its rank", Rules.WithForce(enemyOrk, 0, _ => "Goffs [goffs]"), enemyOrk);
Eq("your army ignores forces", Rules.WithForce(ranks[0], 1, _ => "Goffs [goffs]"), ranks[0]);
Eq("force choice does not inherit", Rules.Effective(gorgutz, Only(gorgutz, "Goffs [goffs]")), (gorgutz, "Goffs [goffs]"));
Eq("forces start unset", Rules.Default(new RuleKey(Role.Story, 2, 1), true), Rules.FromRole);
Eq("force names", string.Join(",", Forces.Names(2)), "Guzcutta,Gorgutz,Other Orks");
Eq("Mechanicus force names", string.Join(",", Forces.Names(4)), "Potentia-Delta-9,Sek-Ix-23,Nulpherus-1,Other");
Eq("no forces for Necrons", Forces.Names(3).Length, 0);
Eq("no force outside story missions", Forces.Of("DesertWasteland_Skirmish", 2, 2), 0);
Eq("unlisted story army is other", Forces.Of("Highlands_X_c99m01_New", 2, 2), 3);
Eq("no force for a faction without names", Forces.Of("Highlands_X_c99m01_New", 2, 3), 0);

string Force(string scenario, int slot, int faction)
{
    int force = Forces.Of(scenario, slot, faction);
    return force == 0 ? "none" : Forces.Names(faction)[force - 1];
}
Eq("Gorgutz races Guzcutta", Force("Highlands_Scrapyard_c01m03_DaRace", 2, 2), "Gorgutz");
Eq("Gorgutz as ally", Force("Highlands_Scrapyard_c01m02_TooManyBosses_Big", 3, 2), "Gorgutz");
Eq("both Gorgutz camps match", Force("DesertWasteland_BarrenFrontline_c01m13_DaBiggestBoss", 4, 2), "Gorgutz");
Eq("Guzcutta on the Gorgutz route", Force("DesertWasteland_BarrenFrontline_c01m18_BossBrawl", 2, 2), "Guzcutta");
Eq("wild squigs", Force("DesertWasteland_DeepDesert_c01m07_DaAlphaSquig", 2, 2), "Other Orks");
Eq("Sek fights Potentia", Force("GreenHell_JungleEdge_c02m07_BreakthroughAlpha", 2, 4), "Sek-Ix-23");
Eq("Potentia fights Sek", Force("GreenHell_JungleEdge_c02m07_ContainmentImperative", 2, 4), "Potentia-Delta-9");
Eq("Nulpherus against Potentia", Force("HiveCity_Manufactorum_c02m11_Betrayal_Magos", 2, 4), "Nulpherus-1");
Eq("Sek as ally in the finale", Force("DesertWasteland_NecronRuins_c02m12_TheAnnihilith", 3, 4), "Sek-Ix-23");
Eq("Potentia helps the Marines", Force("GreenHell_JungleEdge_c04m03_IronAllies", 3, 4), "Potentia-Delta-9");

// The game sets Game.IsMultiplayerGame when a battle is set up and never clears it. Units are painted before that.
string WhyNot(bool battle, bool game, bool sim, bool loader, bool loading = true)
{
    KingArt.BattleLib.Battle.Instance = battle ? new() : null;
    KingArt.BattleLib.Battle.IsMultiplayerGame = sim;
    return Dow4Shared.SinglePlayer.WhyNot(new() { IsMultiplayerGame = game }, new FakeLoader { IsMultiplayer = loader }, loading);
}
Eq("mission loading after Last Stand", WhyNot(false, true, true, false), null);
Eq("first mission loading", WhyNot(false, false, false, false), null);
Eq("online match loading", WhyNot(false, false, false, true), "ILoadingManager.IsMultiplayer");
Eq("second online match loading", WhyNot(false, true, true, true), "ILoadingManager.IsMultiplayer");
Eq("online match running", WhyNot(true, true, true, true), "Game.IsMultiplayerGame");
Eq("running battle still asks the game", WhyNot(true, true, false, false), "Game.IsMultiplayerGame");
Eq("running battle still asks the simulation", WhyNot(true, false, true, false), "Battle.IsMultiplayerGame");
Eq("other callers always ask the game", WhyNot(false, true, false, false, loading: false), "Game.IsMultiplayerGame");
Eq("other callers always ask the simulation", WhyNot(false, false, true, false, loading: false), "Battle.IsMultiplayerGame");

// Real Harmony, with the companions' own settings: the aggressive hook must have the last word, the normal one the first.
void Companions()
{
    var target = typeof(Paint).GetMethod("Get");
    new HarmonyLib.Harmony("dow4.conquestcolours").Patch(target, postfix: new HarmonyLib.HarmonyMethod(typeof(Paint), "Conquest")
        { priority = HarmonyLib.Priority.Low, after = new[] { "dow4.campaignarmypainter" } });
    new HarmonyLib.Harmony("dow4.artificialcolours").Patch(target, postfix: new HarmonyLib.HarmonyMethod(typeof(Paint), "Artificial"));
}
foreach (bool campaignFirst in new[] { true, false })
{
    var target = typeof(Paint).GetMethod("Get");
    if (!campaignFirst) Companions();
    HookOrder.Install("dow4.campaignarmypainter", target, null, typeof(Paint).GetMethod("Normal"), typeof(Paint).GetMethod("Aggressive"));
    if (campaignFirst) Companions();
    Eq($"hook order, Campaign Colours loads first: {campaignFirst}", Paint.Get(), "game normal artificial conquest aggressive");
    new HarmonyLib.Harmony("checks").Unpatch(target, HarmonyLib.HarmonyPatchType.All, "*");
}

Console.WriteLine($"{checks} checks, {failed} failed");
return failed == 0 ? 0 : 1;

static class Paint
{
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    public static string Get() => "game";
    public static void Normal(ref string __result) => __result += " normal";
    public static void Aggressive(ref string __result) => __result += " aggressive";
    public static void Conquest(ref string __result) => __result += " conquest";
    public static void Artificial(ref string __result) => __result += " artificial";
}
