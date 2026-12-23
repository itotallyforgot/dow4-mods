using System;
using System.Linq;
using BattleBreakdown;

int n = 0, bad = 0;
void Check(string what, bool ok) { n++; if (!ok) { bad++; Console.WriteLine("FAIL: " + what); } }
string Id(string s) => s;

var r = new Report { LastStand = true, Map = "Test", Wave = 1 };
r.Of(1).Ours = true; r.Of(1).Name = "Me"; r.Of(2).Ours = true; r.Of(2).Name = "Friend"; r.Of(3).Name = "Waves";
r.Time(30);
r.Kill(1, "hero", "a1", "boy", false); r.Kill(1, "hero", "a1", "boy", false); r.Kill(1, "hero", "a1", "boy", true);
r.Kill(1, "squad", "w1", "nob", false); r.Kill(2, "squad", null, "boy", false);
r.Damage(1, "hero", 3, "boy", 100); r.Damage(3, "boy", 2, "squad", 40);
r.Wave = 2; r.Time(90);
r.Kill(2, "squad", "w1", "boy", false); r.Loss(2, "squad"); r.Down(1, "hero");

Check("totals add up over our side", r.Ours() is { Kills: 5, Squads: 1, Damage: 100, Taken: 40, Lost: 1, Downs: 1 });
Check("cause: ability first, then the weapon, a blast last", Report.Cause(null, "gun", "x", null) == "gun" && Report.Cause("", "", "launcher", "blast") == "launcher" && Report.Cause("smite", "gun") == "smite" && Report.Cause(null, "") == null);
Check("a wiped squad is no extra kill", r.Of(1).Total.Kills == 3 && r.Of(1).Total.Squads == 1);
Check("damage lands on both sides", r.Of(3).Total is { Taken: 100, Damage: 40 });

var players = r.Table(View.Players, null, Id);
Check("players: ours first, enemies marked", players.Rows.Select(x => x[0]).SequenceEqual(new[] { "Me", "Friend", "Waves (enemy)" }));
var units = r.Table(View.Units, null, Id);
r.Of(7).Name = "Neutral"; r.Of(8).Ours = true;
Check("players: an idle enemy is left out, an idle ally is not", r.Table(View.Players, null, Id).Rows.Select(x => x[0]).SequenceEqual(new[] { "Me", "Friend", "Player 8", "Waves (enemy)" }));
Check("units: most kills first, ties by damage", units.Rows.Select(x => $"{x[0]} {x[1]} {x[2]}").SequenceEqual(new[] { "squad Friend 2", "hero Me 2", "squad Me 1" }) || units.Rows.Select(x => $"{x[0]} {x[1]} {x[2]}").SequenceEqual(new[] { "hero Me 2", "squad Friend 2", "squad Me 1" }));
Check("units: one player only", r.Table(View.Units, 2, Id).Rows.Single().SequenceEqual(new[] { "squad", "2", "0", "0", "", "40", "1", "0", "1.3", "0" }));
var causes = r.Table(View.Abilities, null, Id);
Check("abilities: shares make 100%", causes.Rows.Select(x => x[4]).SequenceEqual(new[] { "40.0%", "20.0%", "20.0%", "20.0%" }));
Check("whose: one row per player", causes.Heads[1] == "Player" && causes.Owners && causes.Rows.Where(x => x[0] == "w1").Select(x => x[1]).OrderBy(x => x).SequenceEqual(new[] { "Friend", "Me" }));
Check("whose: not for one player, nor for enemies", !r.Table(View.Units, 2, Id).Owners && r.Table(View.Enemies, null, Id).Heads[1] == "Killed");
string Whose(Look l) => string.Join(",", r.Table(View.Units, null, Id, _ => Kind.Infantry, l).Rows.Select(x => x[1]));
Check("whose: sort from A, then turned", Whose(new Look { Column = 1 }) == "Friend,Me,Me" && Whose(new Look { Column = 1, Flip = true }) == "Me,Me,Friend");
Check("whose: a group of several players names none", Whose(new Look { Group = Group.Class }).StartsWith(","));
var byUser = r.Table(View.Abilities, null, Id, null, new Look { Group = Group.Unit });
Check("whose: a group of one player names that player", byUser.Rows.Single(x => x[0] == "hero")[1] == "Me" && byUser.Rows.Single(x => x[0] == "squad")[1] == "");
var twins = new Report(); foreach (int i in new[] { 1, 2 }) { twins.Of(i).Ours = true; twins.Of(i).Name = "Computer ally"; twins.Kill(i, "squad", "w1", "boy", false); } twins.Of(3); twins.Kill(1, "squad", "w1", "boy", false); twins.Kill(2, "squad", "w1", "boy", false);
Check("whose: allies of one name stay apart", twins.Table(View.Units, null, Id).Rows.Select(x => x[1]).OrderBy(x => x).SequenceEqual(new[] { "Computer ally 1", "Computer ally 2" }));
var move = new Look { Column = 3 }; move.Moved(true, false); int there = move.Column; move.Moved(false, true); int back1 = move.Column; move.Column = 1; move.Moved(true, false);
Check("whose: the sort follows its column", there == 2 && back1 == 3 && move.Column == -1);
Check("a kill without a cause has a row", causes.Rows.Any(x => x[0] == "squad (cause not named)" && x[1] == "Friend" && x[2] == "1"));
Check("enemies: both directions", r.Table(View.Enemies, null, Id).Rows.Single(x => x[0] == "boy").SequenceEqual(new[] { "boy", "4", "1", "100", "40" }));
var waves = r.Table(View.Waves, null, Id);
Check("waves: each wave's total, then each player's part", waves.Rows.Count == 8 && waves.Groups.SetEquals(new[] { 0, 4 }) && waves.Total == 2
    && waves.Rows[0].SequenceEqual(new[] { "1", "0:30", "4", "1", "100", "", "40", "0", "0" }) && waves.Rows[1].SequenceEqual(new[] { "    Me", "", "3", "1", "100", "100.0%", "0", "0", "0" })
    && waves.Rows[2].SequenceEqual(new[] { "    Friend", "", "1", "0", "0", "0.0%", "40", "0", "0" }) && waves.Rows[4].SequenceEqual(new[] { "2", "1:30", "1", "0", "0", "", "0", "1", "1" })
    && waves.Rows[6].SequenceEqual(new[] { "    Friend", "", "1", "0", "0", "", "0", "1", "0" }));
Check("waves: one player, with their share of the team", r.Table(View.Waves, 2, Id).Rows.Count == 2 && r.Table(View.Waves, 2, Id).Rows[0].SequenceEqual(new[] { "1", "0:30", "1", "0", "0", "0.0%", "40", "0", "0" }));
Check("waves: sorted by a column, the parts stay under their wave", Col(r.Table(View.Waves, null, Id, null, new Look { Column = 3 }), 0).StartsWith("1,Me,Friend,Player 8,2,"));
Check("waves: the parts add up to the wave", Enumerable.Range(1, 2).All(w => r.Side(null).Sum(p => p.Waves.TryGetValue(w, out var l) ? l.Kills : 0) == r.Sum(null, p => p.Waves)[w].Kills));
Check("players: players only, AI only, both", Col(r.Table(View.Players, Report.Humans, Id), 0) == "Me,Friend,Player 8" && Col(r.Table(View.Players, Report.Ai, Id), 0) == "Waves (enemy)" && r.Table(View.Players, null, Id).Rows.Count == 4);
Check("AI only: the waves' units and what they did", r.Table(View.Units, Report.Ai, Id).Rows.Single(x => x[0] == "boy") is { } boy && boy[0] == "boy" && boy[3] == "40" && r.Table(View.Waves, Report.Ai, Id).Rows[0][4] == "40");
var lead = new Report(); lead.Of(1).Ours = lead.Of(2).Ours = true; lead.Of(1).Name = "Me"; lead.Of(2).Name = "Friend"; lead.Hero(1, "cap"); lead.Hero(1, "chaplain"); lead.Hero(3, "boss"); lead.Of(3).Name = "Orks";
lead.Kill(1, "cap", "a", "boy", false); lead.Kill(2, "sq", "a", "boy", false); lead.Damage(3, "boss", 1, "cap", 5);
Check("commander: the first hero, in brackets after the player", lead.Of(1).Commander == "cap" && Col(lead.Table(View.Players, null, s => s.ToUpperInvariant()), 0) == "Me (CAP),Friend,Orks (enemy)");
Check("commander: not in the narrow column that says whose", lead.Table(View.Units, null, s => s.ToUpperInvariant()).Rows.Any(x => x[1] == "Me"));
Check("every table's rows fit its heads", Enum.GetValues<View>().All(v => { var t = r.Table(v, null, Id); return t.Rows.All(x => x.Length == t.Heads.Length); }));
Check("same display name, one row", r.Table(View.Abilities, 1, _ => "Bolter").Rows.Single()[1] == "3");
Check("unknown player has an empty table", r.Table(View.Units, 9, Id).Rows.Count == 0);

r.Damage(1, "hero", 3, "boy", float.NaN); r.Damage(1, "hero", 3, "boy", -5); r.Damage(1, "hero", 3, "boy", float.PositiveInfinity); r.Damage(1, "hero", 3, "boy", 0);
Check("odd damage is ignored", r.Of(1).Total.Damage == 100);
var hurt = new Report(); hurt.Of(1).Ours = true; hurt.Of(3);
hurt.Kill(1, "squad", Report.Way(2), "boy", false); hurt.Kill(1, "squad", Report.Way(8), "boy", false); hurt.Kill(1, "squad", Report.Way(0), "boy", false);
Check("no name, but how it was done", hurt.Table(View.Abilities, null, Id).Rows.Select(x => x[0]).OrderBy(x => x).SequenceEqual(new[] { "squad (cause not named)", "squad (damage over time)", "squad (melee)" }) && hurt.Unnamed(Id) == "squad 1");
Check("how it was done is no id to look up", !Store.Write(hurt, Id, _ => Kind.None).Split('\n').Any(l => l.StartsWith("N\t~")));
Check("how: burning before the weapon, a mixed hit has none", Report.Way(9) == "~time" && Report.Way(6) == "~area" && Report.Way(1) == "~ranged" && Report.Way(3) == null);
var took = new Blows();
took.Add(10, 1, "gun", null, "gun"); took.Add(11, 2, "claw", "", "claw"); took.Add(12, 3, "gun", null, "gun"); took.Add(20, 4, "", "charge", "charge");
Check("killer: the weapon of the death picks the hit, not the last hitter", took.Behind(12, "claw", null).By == 2 && took.Behind(99, null, "charge").By == 4);
Check("killer: the same weapon of two, by the tick of the death", took.Behind(11, "gun", "").By == 1 && took.Behind(12, "gun", null).By == 3);
Check("killer: no weapon named takes the latest up to then", took.Behind(15, null, null).By == 3 && took.Behind(9, null, null) == null);
Check("killer: a weapon nobody used is no answer", took.Behind(99, "axe", null) == null);
for (int i = 0; i < 1000; i++) took.Add(100 + i, 5, "gun", null, "gun");
Check("killer: long fights keep the latest hits", took.Behind(1099, "gun", null).Tick == 1099 && took.Behind(1000, "gun", null).Tick == 1000 && took.Behind(50, "gun", null) == null);
Check("kills without a cause are traced to the unit", r.Unnamed(Id) == "squad 1" && new Report().Unnamed(Id) == "none");
Check("missing names do not throw", Try(() => { r.Kill(1, null, null, null, false); r.Damage(1, null, 3, null, 1); r.Loss(1, null); r.Down(1, null); }));

var text = r.Text(Id);
Check("the file has each player's part", text.Contains("Units: everyone") && text.Contains("Units: Me") && text.Contains("Units: Friend") && text.Contains("Waves"));
Check("one player gets one set", !Solo().Text(Id).Contains("everyone") && Solo().Text(Id).Contains("Units"));
Check("no wave table outside Last Stand", !Solo().Text(Id).Contains("Waves"));
Check("empty report is empty", new Report().Empty && !Solo().Empty && Try(() => new Report().Text(Id)));

Check("clock", Report.Clock(5) == "0:05" && Report.Clock(75) == "1:15" && Report.Clock(3725) == "1:02:05");
Check("numbers do not follow Windows' language", Report.N(1234567.4) == "1,234,567");
Check("pretty names", Pretty.Name("abi_spm_general_unit_heal") == "General Unit Heal" && Pretty.Name("uni_ork_warbossuniq") == "Warboss" && Pretty.Name("x") == "X" && Pretty.Name("") == "?" && Pretty.Name("___") == "___");

// Classes, filters, groups and sorting.
var k = new Report(); k.Of(1).Ours = true; k.Of(1).Name = "Me";
Kind Class(string id) => id switch { "gaunt" => Kind.LightInfantry, "warrior" => Kind.Infantry, "nob" => Kind.HeavyInfantry, "trukk" => Kind.LightVehicle, "tank" => Kind.HeavyVehicle, "carnifex" => Kind.Monster, "tower" => Kind.Structure, _ => Kind.None };
for (int i = 0; i < 5; i++) k.Kill(1, "marine", "bolter", "gaunt", false);
for (int i = 0; i < 3; i++) k.Kill(1, "dread", "cannon", "nob", false);
k.Kill(1, "dread", "cannon", "tank", false); k.Kill(1, "marine", "grenade", "nob", false); k.Kill(1, "marine", "grenade", "mystery", false);
Table E(Look l) => k.Table(View.Enemies, null, Id, Class, l);
Table A(Look l) => k.Table(View.Abilities, null, Id, Class, l);
string Col(Table t, int c) => string.Join(",", t.Rows.Select(x => x[c].Trim()));
Check("the game's nine classes line up", Kinds.From(3) == Kind.HeavyInfantry && Kinds.From(9) == Kind.Structure && Kinds.From(42) == Kind.None);
Check("filter by type", Col(E(new Look { Type = Broad.Infantry }), 0) == "gaunt,nob" && Col(E(new Look { Type = Broad.Vehicles }), 0) == "tank");
Check("classes from the unit's tags", Kinds.From(new[] { "Role_Tank", "Type_Infantry", "Type_HeavyInfantry" }) == Kind.HeavyInfantry && Kinds.From(new[] { "Type_Vehicle", "Type_Walker" }) == Kind.Walker
    && Kinds.From(new[] { "Type_Flying", "Type_Infantry" }) == Kind.Infantry && Kinds.From(new[] { "Type_Infantry", "Type_Hero" }) == Kind.Hero && Kinds.From(new[] { "TLS_Unit" }) == Kind.None);
Check("tag names from the game's type references", Kinds.Tag("KingArt.BattleLib.Public.Tag+Type_Bike, KingArt.BattleLib.Public") == "Type_Bike" && Kinds.Tag(null) == "");
Check("every class keeps its number in saved reports", (int)Kind.Structure == 9 && (int)Kind.Bike == 10 && (int)Kind.Flyer == 13);
Check("filter by weight crosses types", Col(E(new Look { Weight = Weight.Heavy }), 0) == "nob,tank");
Check("both filters", Col(E(new Look { Type = Broad.Vehicles, Weight = Weight.Heavy }), 0) == "tank" && E(new Look { Type = Broad.Monsters, Weight = Weight.Heavy }).Rows.Count == 0);
Check("no class shows only without a filter", Col(E(new Look()), 0).Contains("mystery") && !Col(E(new Look { Type = Broad.Infantry }), 0).Contains("mystery"));
Check("a filtered table knows its whole size", E(new Look { Type = Broad.Vehicles }).Total == 4);
var byType = E(new Look { Group = Group.Type });
Check("groups: totals with their members below", Col(byType, 0) == "Infantry,gaunt,nob,No class,mystery,Vehicles,tank" || Col(byType, 0) == "Infantry,gaunt,nob,Vehicles,tank,No class,mystery");
Check("groups: total row adds up and is marked", byType.Rows[0][1] == "9" && byType.Groups.Contains(0) && byType.Groups.Count == 3);
Check("groups by class", Col(E(new Look { Group = Group.Class }), 0).StartsWith("Light infantry,gaunt,Heavy infantry,nob"));
Check("abilities filter by what they killed", Col(A(new Look { Weight = Weight.Heavy }), 0) == "cannon,grenade" && Col(A(new Look { Weight = Weight.Heavy }), 3) == "80.0%,20.0%");
Check("abilities grouped by who used them", Col(A(new Look { Group = Group.Unit }), 0) == "marine,bolter,grenade,dread,cannon");
Check("a name can be in two groups", Col(A(new Look { Group = Group.Type }), 0).Split(',').Count(x => x == "cannon") == 2);
var look = new Look(); look.Click(1);
Check("sort: numbers from the highest, then turned", Col(E(look), 1) == "5,4,1,1");
look.Click(1); Check("sort: second click turns it", Col(E(look), 1) == "1,1,4,5");
look.Click(1); Check("sort: third click goes back", look.Column == -1);
look.Click(0); Check("sort: names from A", Col(E(look), 0) == "gaunt,mystery,nob,tank");
look.Group = Group.Type; Check("sort: groups and members", Col(E(look), 0) == "Infantry,gaunt,nob,No class,mystery,Vehicles,tank");
look.Column = 7; Check("sort: a column this table lacks is ignored", E(look).Rows.Count == 7);
var byWave = new Report { LastStand = true }; byWave.Of(1).Ours = true;
for (int w = 1; w <= 11; w++) { byWave.Wave = w; byWave.Time(w); }
Check("sort: waves by number, not by text", Col(byWave.Table(View.Waves, null, Id, null, new Look { Column = 0, Flip = true }), 0).StartsWith("11,10,9"));
Check("group choices per table", Kinds.Next(Group.Class, View.Abilities) == Group.Unit && Kinds.Next(Group.Class, View.Units) == Group.Off && Kinds.Next(Group.Unit, View.Units) == Group.Off);
Check("left over group from another table still works", Col(E(new Look { Group = Group.Unit }), 0).Contains("gaunt"));

Check("shares of damage: each side on its own", r.Table(View.Players, null, Id).Rows.Single(x => x[0] == "Me")[4] == "100.0%" && r.Table(View.Players, null, Id).Rows.Single(x => x[0] == "Waves (enemy)")[4] == "100.0%");
Check("a running battle says so, a finished one has its result", k.Text(Id).Contains("Not finished yet.") && Finished().Text(Id).Contains("Won."));
Check("one table as text", k.Text(E(new Look())).Contains("Enemy") && !k.Text(E(new Look())).Contains("Units"));
Check("the file has the classes", k.Text(Id, Class).Contains("Light infantry") && k.Text(Id, Class).Contains("    bolter"));

// The strip.
var em = new[] { 3.5f, 5.5f, 8.5f, 3.5f }; // about what the game's font measures
Fit S(float w, float h, float line = 1.57f) => StripFit.Of(w, h, em, line);
Check("strip: wide is one line, block two, column four", S(460, 32).Lines == 1 && S(290, 58).Lines == 2 && S(170, 104).Lines == 4);
bool ok = true;
for (int w = 0; w <= 1000; w += 10) for (int h = 0; h <= 200; h += 4)
{
    var f = S(w, h);
    float widest = f.Lines == 1 ? 21 + 3 * StripFit.Gap : f.Lines == 2 ? 12 + StripFit.Gap : 8.5f;
    ok &= f.Font >= StripFit.MinFont && f.Font <= StripFit.MaxFont && f.Font * widest <= f.Width && f.Font * f.Lines * 1.57f <= f.Height;
}
Check("strip: at every size the text fits and is readable", ok);
Check("strip: a bigger box has a bigger font", S(700, 48).Font > S(460, 32).Font);
Check("strip: a box that fits is not changed", S(700, 60) is { Width: 700, Height: 60 });
Check("strip: parts spread over the lines", StripFit.Join(new[] { "a", "b", "c", "d" }, 2) == "a   b\nc   d" && StripFit.Join(new[] { "a", "b", "c" }, 3) == "a\nb\nc" && StripFit.Join(new[] { "a" }, 1) == "a");
Check("strip: shapes go round", StripFit.NextShape(560, 32).Name == "Block" && StripFit.NextShape(170, 130).Name == "Line" && StripFit.NextShape(1, 1).Name == "Line" && StripFit.Shape(5, 5) == "Custom");
Check("strip: text never fades away", StripFit.TextAlpha(0) == StripFit.MinTextAlpha && StripFit.TextAlpha(100) == 1);
Check("strip: as many parts as measured", new Report { LastStand = true }.Parts().Length == Report.Widest(true).Length && new Report().Parts().Length == Report.Widest(false).Length);
Check("enemy names are numbered when they repeat", Report.Number(new[] { "Orks", "Waves", "Orks" }).SequenceEqual(new[] { "Orks 1", "Waves", "Orks 2" }));
Check("a code in camel case gets its spaces", Pretty.Name("com_garrisonTower_base") == "Garrison Tower" && Pretty.Name("wpn_adm_knight_cannonR") == "Knight Cannon R");
Check("the game's placeholder name is only right for squigs", Pretty.Placeholder("unit_adm_infoslaveskull_ability") && !Pretty.Placeholder(Pretty.Squig) && !Pretty.Placeholder("unit_ork_bombsquig_squighut") && !Pretty.Placeholder("wpn_x"));
var going = new Entry { Started = new DateTime(2026, 1, 2), LastStand = true };
Check("list: the battle still going on is not cut short", Store.Table(new() { going }, going.Key).Rows[0][0].EndsWith("(this battle)") && Store.Table(new() { going }).Rows[0][0].EndsWith("(cut short)"));
Check("codes seen in the first match", Pretty.Name("unit_spm_chaplain_tls") == "Chaplain" && Pretty.Name("unit_imp_guardsman_lasgun_default") == "Guardsman Lasgun" && Pretty.Name("str_spm_base") == "Base");

// Rates.
var pace = new Report { LastStand = true }; pace.Of(1).Ours = pace.Of(1).Me = true; pace.Of(2).Ours = true;
pace.Time(60); pace.Damage(1, "early", 3, "boy", 600); pace.Time(240); pace.Damage(2, "late", 3, "boy", 600); pace.Time(60);
Check("per minute counts from the first act", pace.PerMinute(600, pace.Of(1).Total) == 120 && pace.PerMinute(600, pace.Of(2).Total) == 600);
pace.Damage(2, "newborn", 3, "boy", 100);
Check("per minute: a first hit is no record", pace.PerMinute(100, pace.Of(2).Units["newborn"]) == 200);
Check("per minute: nothing done is zero", pace.PerMinute(0, pace.Of(3).Total) == 0 && pace.Table(View.Players, null, Id).Rows.Single(x => x[0] == "Player 3 (enemy)")[9] == "0");

// Live damage.
Report Fight() { var f = new Report { LastStand = true, Wave = 1 }; f.Of(1).Ours = f.Of(1).Me = true; f.Of(2).Ours = true; f.Of(3); return f; }
void Run(Report f, double seconds, float each = 0, string unit = "gun", int slot = 1) { for (int i = 0; i < Math.Round(seconds * 10); i++) { f.Time(.1); if (each > 0) f.Damage(slot, unit, 3, "boy", each); } }
bool Near(double a, double b) => Math.Abs(a - b) < .5 + b * .02;
var f1 = Fight(); Run(f1, 60, 10);
Check("live: steady damage reads as its rate", Near(f1.Dps, 100));
Run(f1, 5); double half = f1.Dps; Run(f1, 6.2);
Check("live: it falls with a lull and ends at zero", Near(half, 50) && f1.Dps == 0);
Run(f1, 600); Run(f1, 10, 30);
Check("live: an old fight leaves nothing behind", Near(f1.Dps, 300));
Check("live: a lull does not lower the average", Near(f1.Average(f1.Of(1)), (6000 + 3000) / 80.0));
Check("live: above and below the average while fighting", f1.Trend == 1);
var f2 = Fight(); Run(f2, 60, 30); Run(f2, 20, 5); Check("live: weaker than your average points down", f2.Trend == -1);
var f3 = Fight(); Run(f3, 60, 10); Check("live: close to the average points nowhere", f3.Trend == 0);
var f4 = Fight(); Run(f4, 9, 1); Run(f4, 5, 90); Check("live: no direction in the first half minute", f4.Trend == 0);
Run(f3, 30); Check("live: no direction in a lull", f3.Trend == 0 && f3.Dps == 0);
var f5 = Fight(); Run(f5, 60, 10); Run(f5, 60, 90, "friend gun", 2); Check("live: only the player at this computer", f5.Dps == 0 && new Report().Dps == 0);
var f6 = Fight(); Run(f6, 30, 10); f6.Wave = 2; Run(f6, 15, 40, "tank"); Run(f6, 5); f6.Wave = 3; Run(f6, 30, 10);
Check("best: the strongest ten seconds, its wave and unit", f6.Of(1).Best is { Wave: 2, Unit: "tank" } b6 && Near(b6.Dps, 400));
var f7 = Fight(); Run(f7, 30.5); f7.Damage(1, "bomb", 3, "boy", 5000); Run(f7, 30);
Check("best: one blow counts once, over ten seconds", f7.Of(1).Best is { Dps: 500, Unit: "bomb" });
Check("best: nothing done, no best", Fight().Of(1).Best == null && f6.Of(2).Best == null);
Table Live(Report f, bool live, Look l = null) { l ??= new Look(); l.Live = live; return f.Table(View.Units, null, Id, _ => Kind.Infantry, l); }
var f8 = Fight(); Run(f8, 100, 10); Run(f8, 30, 20, "tank");
string Cell(Table t, string unit) => t.Rows.First(x => x[0].Trim() == unit)[^1];
double Num(string s) => double.Parse(s.Replace(",", ""));
Look M(bool group = false) => new() { Rate = Rate.Minute, Group = group ? Group.Type : Group.Off };
Check("units: DPS of the last minute", Live(f8, true, M()).Heads[^1] == "DPS" && Near(Num(Cell(Live(f8, true, M()), "gun")), 50) && Near(Num(Cell(Live(f8, true, M()), "tank")), 100));
Check("units: a finished report counts from the first hit", Live(f8, false, M()).Heads[^1] == "DPS" && Near(Num(Cell(Live(f8, false, M()), "gun")), 10000 / 129.9) && Live(f8, false).Rows.All(x => x.Length == Live(f8, false).Heads.Length));
Check("units: groups add the last minute up", Near(Num(Live(f8, true, M(true)).Rows[0][^1]), 150));
Check("units and players: the DPS and name headings switch", Live(f8, true) is { Rate: 10, Name: 0 } && f8.Table(View.Players, null, Id) is { Rate: 9, Name: 0 } && f8.Table(View.Waves, null, Id) is { Rate: -1, Name: -1 } && f8.Table(View.Abilities, null, Id) is { Rate: -1, Name: 0 });
Run(f8, 61); Check("units: after a minute of nothing it is zero", Live(f8, true, M()).Rows.All(x => x[^1] == "0"));
var w9 = Fight(); Run(w9, 30, 10); Run(w9, 10, 10, "tank"); w9.Wave = 2; Run(w9, 20, 5);
Check("units: DPS of this wave, nothing for a unit that hit only before it", Near(Num(Cell(Live(w9, true, new Look { Rate = Rate.Wave }), "gun")), 50) && Cell(Live(w9, true, new Look { Rate = Rate.Wave }), "tank") == "0");
Check("DPS: wave needs waves and a running battle", new Look { Rate = Rate.Wave, Live = true }.RateFor(false) == Rate.Match && new Look { Rate = Rate.Minute }.RateFor(true) == Rate.Match && new Look { Rate = Rate.Wave, Live = true }.RateFor(true) == Rate.Wave);
Check("DPS: the heading goes round", Look.Next(Rate.Match, true) == Rate.Wave && Look.Next(Rate.Wave, true) == Rate.Minute && Look.Next(Rate.Minute, true) == Rate.Match && Look.Next(Rate.Match, false) == Rate.Minute);
var e10 = Fight(); Run(e10, 60, 10, "boy", 3);
Check("players: the enemy's last minute too", Near(Num(e10.Table(View.Players, null, Id, null, new Look { Rate = Rate.Minute, Live = true }).Rows.Single(x => x[0] == "Player 3 (enemy)")[9]), 100));
Check("DPS: one decimal below 100, none above", Report.DpsText(0) == "0" && Report.DpsText(12.345) == "12.3" && Report.DpsText(1234.4) == "1,234");
var f11 = Fight(); Run(f11, 5, 10); Check("DPS: the first seconds count as ten", Near(Num(Cell(Live(f11, true, M()), "gun")), 50));
Check("strip: live is one part more, and as many as measured", f1.Parts(true).Length == 5 && new[] { true, false }.All(ls => new Report { LastStand = ls }.Parts(true).Length == Report.Widest(ls, true).Length));
Check("strip: live text", f1.Parts(true)[2] == $"{Report.N(f1.Dps)} dps {Report.Above}" && f3.Parts(true)[2] == "0 dps");
var five = new[] { 3.5f, 5.5f, 6f, 8.5f, 3.5f };
Fit S5(float w, float h) => StripFit.Of(w, h, five, 1.57f);
Check("strip: five parts in one, two or five lines", S5(560, 32).Lines == 1 && S5(330, 58).Lines == 2 && S5(170, 130).Lines == 5);
ok = true;
for (int w = 0; w <= 1000; w += 10) for (int h = 0; h <= 200; h += 4)
{
    var f = S5(w, h); var shown = StripFit.Join(new[] { "0", "1", "2", "3", "4" }, f.Lines).Split('\n').Select(l => l.Split("   ").Select(int.Parse).ToArray()).ToArray();
    float widest = shown.Max(l => l.Sum(i => five[i]) + StripFit.Gap * (l.Length - 1));
    ok &= shown.Length == f.Lines && shown.Sum(l => l.Length) == 5 && f.Font >= StripFit.MinFont && f.Font * widest <= f.Width && f.Font * f.Lines * 1.57f <= f.Height;
}
Check("strip: five parts fit at every size, as joined", ok);
var f9 = Store.Read(Store.Write(f6, Id, Class));
Check("saved: the best ten seconds and the average", f9.Of(1).Best is { Wave: 2, Unit: "tank" } b9 && b9.Dps == f6.Of(1).Best.Dps && Near(f9.Average(f9.Of(1)), f6.Average(f6.Of(1))) && f9.Of(2).Best == null);
Check("saved: an older file has none and still opens", Store.Read(string.Join("\n", Store.Write(f6, Id, Class).Split('\n').Where(l => !l.StartsWith("B\t")))) is { } f10 && f10.Of(1).Best == null && f10.Pace(Id) == "");
Check("text: best and average in words", f6.Pace(Id).Contains("Best 10 seconds: 4") && f6.Pace(Id).Contains("wave 2, mostly tank") && f6.Text(Id).Contains(f6.Pace(Id)) && Fight().Pace(Id) == "");
Check("text: no wave outside Last Stand", !NoWaves().Pace(Id).Contains("wave"));
Report NoWaves() { var f = Fight(); f.LastStand = false; Run(f, 30, 10); return f; }

// Saved and opened again.
k.LastStand = true; k.Map = "TheLastStand_x"; k.Score = 1234.5f; k.Wave = 7; k.Of(1).Me = true; k.Of(1).Name = "Tab\tand \\ and\nline"; k.Time(90); k.Done = true; k.Result = "Lost.";
k.Hero(1, "hero"); k.Of(1).Colour = 0x12AB34;
string Nice(string id) => id.ToUpperInvariant();
string file = Store.Write(k, Nice, Class);
var back = Store.Read(file);
Check("opens with the same tables", new[] { View.Players, View.Units, View.Abilities, View.Enemies, View.Waves }.All(v => Enum.GetValues<Group>().All(g =>
    Flat(k.Table(v, null, Nice, Class, new Look { Group = g })) == Flat(back.Table(v, null, back.NameOf, back.KindOf, new Look { Group = g })))));
Check("opens with the same head", back is { LastStand: true, Wave: 7, Score: 1234.5f, Result: "Lost.", Done: true, Mine: 1 } && back.Key == k.Key && back.Of(1).Name == k.Of(1).Name);
Check("the first line is the list's entry", Store.Head(file.Split('\n')[0]) is { Wave: 7, Kills: 11, Done: true, LastStand: true } e1 && e1.Key == k.Key);
Check("opens with the commander and the colour", back.Of(1) is { Commander: "hero", Colour: 0x12AB34 } && back.Known.ContainsKey("hero"));
Check("saving twice gives the same file", Store.Write(back, back.NameOf, back.KindOf) == file);
Check("unknown lines are skipped, broken files refused", Store.Read(file + "X\tnew\n") != null && Store.Read("hello") == null && Store.Read("") == null && Store.Read(file + "U\tnot a number\tx\n") == null && Store.Read(file + "U\t1\n") == null && Store.Read(file.Replace("battle-report\t1", "battle-report\t2")) == null);
var culture = System.Globalization.CultureInfo.CurrentCulture;
System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
Check("files do not follow Windows' language", Store.Write(k, Nice, Class) == file && Store.Read(file).Score == 1234.5f);
System.Globalization.CultureInfo.CurrentCulture = culture;
string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "br-checks-" + Guid.NewGuid().ToString("N"));
Check("no folder, no list", Store.List(dir).Count == 0);
System.IO.Directory.CreateDirectory(dir);
Store.Save(System.IO.Path.Combine(dir, "2026-01-01_000000_a.report"), file); Store.Save(System.IO.Path.Combine(dir, "2026-01-02_000000_b.report"), file); Store.Save(System.IO.Path.Combine(dir, "2026-01-02_000000_b.report"), file);
System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "2026-01-03_000000_c.report"), "junk"); System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "x.txt"), "junk");
var list = Store.List(dir);
Check("list: newest first, junk left out", list.Count == 2 && list[0].Path.Contains("01-02") && Store.Table(list).Rows.All(x => x.Length == 6) && System.IO.Directory.GetFiles(dir).Length == 4);
System.IO.Directory.Delete(dir, true);

// Compared.
var cmp = Compare.Of(pace, Id, "This", back, back.NameOf, "Other", false);
string[] L(string name) => cmp.Rows.First(x => x[0].Trim() == name);
Check("compare: values and difference", L("Kills").SequenceEqual(new[] { "    Kills", "0", "11", "-11" }) && L("Time")[3] == "+4:30" && L("Damage")[3] == "+1,300" && L("Squads")[3] == "0");
Check("compare: units and causes of either", L("early")[1] == "600" && L("early")[2] == "0" && L("CANNON")[2] == "4" && cmp.Groups.Count == 3);
Check("compare: only mine", Compare.Of(pace, Id, "a", back, back.NameOf, "b", true).Rows.First(x => x[0].Trim() == "Damage")[1] == "600");
Check("compare: no score outside Last Stand", !Compare.Of(Solo(), Id, "a", back, back.NameOf, "b", false).Rows.Any(x => x[0].Contains("Score")));
Check("compare: damage per second, not per minute", cmp.Rows.Any(x => x[0].Trim() == "Damage per second") && !cmp.Rows.Any(x => x[0].Contains("Damage per minute")));
var cw = Compare.Waves(byWave, null);
Check("chart: a wave without kills has its place", cw.Count == 11 && cw[3] == (0, 0) && Compare.Waves(r, null)[1] == (4, 100));
Check("chart: round top", Compare.Top(0) == 1 && Compare.Top(7) == 8 && Compare.Top(230) == 300 && Compare.Top(412) == 500 && Compare.Top(500) == 500 && Compare.Top(101) == 200 && Compare.Top(80331) == 100000);
Check("chart: wave numbers never touch", Compare.LabelEvery(10, 1000, 30) == 1 && Compare.LabelEvery(60, 1000, 30) == 2 && Enumerable.Range(1, 300).All(w => 1000.0 / w * Compare.LabelEvery(w, 1000, 30) >= 30 || w > 166));

// The chart's look.
Check("look: the game's colours, a safe one where unknown", ChartLook.Colours(new[] { 0x112233, -1, 0x445566 }, false).SequenceEqual(new[] { 0x112233, ChartLook.Safe[1], 0x445566 }));
Check("look: colour-blind colours by place in the team", ChartLook.Colours(new[] { 0x112233, -1, 0x445566 }, true).SequenceEqual(ChartLook.Safe.Take(3)));
var tiles = Enum.GetValues<Marking>().Select(f => string.Concat(Enumerable.Range(0, 64).Select(i => ChartLook.Marked(f, i % 8, i / 8) ? '1' : '0'))).ToList();
Check("look: every pattern is its own, the first is plain", tiles.Distinct().Count() == tiles.Count && !tiles[0].Contains('1') && tiles.Skip(1).All(t => t.Count(c => c == '1') is >= 9 and <= 40));
Check("look: patterns only when asked, the first player plain", ChartLook.For(3, false) == Marking.Solid && ChartLook.For(0, true) == Marking.Solid && ChartLook.For(1, true) != ChartLook.For(2, true));
Check("look: light marks on dark colours", ChartLook.LightMarks(0x102040) && !ChartLook.LightMarks(0xD28E05) && ChartLook.Rgb(1, .5f, 0) == 0xFF8000 && ChartLook.Hex(0x0A0B0C) == "#0A0B0C");

// Names the game's font cannot draw.
Player.Drawable = c => c < 0x2000; // like the game's fonts: Latin and punctuation, no symbols or emoji
var emo = new Report(); emo.Of(1).Ours = true; emo.Of(1).Me = true; emo.Of(1).Name = "Me"; emo.Of(2).Ours = true; emo.Of(2).Name = "\U0001F536\U0001F539\U0001F536\U0001F539"; emo.Hero(2, "unit_x");
emo.Of(3).Ours = true; emo.Of(3).Name = "Bob \U0001F525"; emo.Of(4).Ours = true; emo.Of(4).Name = "\u2605\u2605"; emo.Of(5).Name = "\U0001F608"; emo.Of(5).Total.Kills = 1;
var own = emo.Owners(Id);
Check("names: emoji only reads as Ally, with the commander", own[2] == "Ally 1 (unit_x)" && own[4] == "Ally 2");
Check("names: what can be drawn stays, the rest goes", own[3] == "Bob" && own[1] == "Me" && emo.Of(5).Shown == "Opponent");
Check("names: the stored name is kept", emo.Of(2).Name.Length == 8 && Flat(emo.Table(View.Players, null, Id, null, new Look())).Contains("Ally 1"));
Player.Drawable = null;
Check("names: nothing hidden without a font", emo.Of(2).Shown == emo.Of(2).Name);

Console.WriteLine($"{n - bad} of {n} passed");
return bad == 0 ? 0 : 1;

static bool Try(Action a) { try { a(); return true; } catch (Exception e) { Console.WriteLine(e); return false; } }
static string Flat(Table t) => string.Join("\n", t.Rows.Select(x => string.Join("|", x)));
static Report Finished() => new() { Done = true, Result = "Won." };
static Report Solo() { var s = new Report(); s.Of(1).Ours = true; s.Kill(1, "u", "c", "v", false); return s; }
