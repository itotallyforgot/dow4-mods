using System;
using System.IO;
using System.Linq;
using AggressiveAutomations;

int bad = 0, n = 0;
void Check(string what, bool ok) { n++; if (!ok) bad++; Console.WriteLine($"{(ok ? "ok  " : "FAIL")} {what}"); }
string Order(SpendOrder o, Part last = Part.Economy) => string.Join(",", BankRules.Order(o, last));

Check("economy first", Order(SpendOrder.EconomyFirst, Part.Upgrades) == "Economy,Reinforce,Upgrades,Research");
Check("army first", Order(SpendOrder.ArmyFirst) == "Reinforce,Upgrades,Research,Economy");
Check("turns after economy", Order(SpendOrder.TakeTurns, Part.Economy) == "Reinforce,Upgrades,Research,Economy");
Check("turns after upgrades", Order(SpendOrder.TakeTurns, Part.Upgrades) == "Research,Economy,Reinforce,Upgrades");
Check("turns after research", Order(SpendOrder.TakeTurns, Part.Research) == "Economy,Reinforce,Upgrades,Research");
Check("order has every part once", BankRules.Order(SpendOrder.TakeTurns, Part.Reinforce).Distinct().Count() == 4);

var bank = new float[] { 0, 300, 50 }; var keep = new float[] { 0, 200, 0 };
Purse New() => new(r => bank[r], (_, r) => keep[r]);
var p = New();
Check("cost above the reserve fits", p.Missing(new[] { (1, 100f) }) == null);
Check("cost into the reserve does not", p.Missing(new[] { (1, 101f) }) is { Resource: 1, Need: 301f, Has: 300f });
Check("second resource is checked too", p.Missing(new[] { (1, 10f), (2, 51f) }) is { Resource: 2 });
Check("free costs always fit", p.Missing(new[] { (1, 0f) }) == null);
p.Claim(new[] { (1, 60f) });
Check("a claim lowers what is left", p.Free(1) == 40f && p.Missing(new[] { (1, 41f) }) != null && p.Missing(new[] { (1, 40f) }) == null);
Check("a claim leaves other resources alone", p.Free(2) == 50f);
Check("the next pass starts without claims", New().Free(1) == 100f);

// Own reserves: each job keeps the higher of its own and the global one.
var global = new float[] { 0, 100, 50 }; var upgrades = new float[] { 0, 250, 20 };
Purse Two(float req, float power) => new(r => new[] { 0, req, power }[r], (who, r) => who == Keeper.All ? global[r] : who == Keeper.Upgrades ? upgrades[r] : 0f);
var two = Two(300f, 300f);
Check("own: a job without one keeps the global reserve", two.With(Keeper.Economy).Floor(1) == 100f && two.Free(1) == 200f);
Check("own: the higher one counts", two.With(Keeper.Upgrades).Floor(1) == 250f && two.Free(1) == 50f);
Check("own: never below the global reserve", two.Floor(2) == 50f && two.Missing(new[] { (2, 251f) }) != null && two.Missing(new[] { (2, 250f) }) == null);
Check("own: it blocks only its own job", two.Missing(new[] { (1, 60f) }) is { Resource: 1, Need: 310f } && two.With(Keeper.Economy).Missing(new[] { (1, 60f) }) == null);
Check("own: waiting for it holds nothing back from the others", !two.With(Keeper.Upgrades).Save(new[] { (1, 60f), (2, 10f) }) && two.Claimed(1) == 0f && two.Claimed(2) == 0f);
Check("own: short of something else, it saves as before", two.Save(new[] { (1, 40f), (2, 400f) }) && two.Claimed(2) == 400f);
Check("own: at the global line everyone stops", Enum.GetValues<Keeper>().All(k => Two(100f, 50f).With(k).Missing(new[] { (1, 1f) }) != null));
Check("own: a job saving at the global reserve keeps its price", Two(120f, 300f).With(Keeper.Economy).Save(new[] { (1, 60f) }));

// Saving holds back only what the price is short of, so a buy that costs only Requisition never waits for Power.
var shortPower = Two(300f, 60f).With(Keeper.Economy);
Check("save: short of Power, it holds back Power only", shortPower.Save(new[] { (1, 100f), (2, 50f) }) && shortPower.Claimed(1) == 0f && shortPower.Claimed(2) == 50f);
Check("save: a Requisition-only buy still fits after it", shortPower.Missing(new[] { (1, 90f), (2, 0f) }) == null);
Check("save: a buy that needs Power still waits", shortPower.Missing(new[] { (1, 10f), (2, 1f) }) is { Resource: 2 });
var shortBoth = Two(150f, 60f).With(Keeper.Economy);
Check("save: short of both, it holds back both", shortBoth.Save(new[] { (1, 100f), (2, 50f) }) && shortBoth.Claimed(1) == 100f && shortBoth.Claimed(2) == 50f);

Check("no reserve never pauses", !BankRules.Paused(false, 0f, 25f, false));
Check("pauses under the line", BankRules.Paused(false, -1f, 25f, false));
Check("stays paused inside the gap", BankRules.Paused(true, 24f, 25f, false));
Check("resumes at the gap", !BankRules.Paused(true, 25f, 25f, false));
Check("with a reserve it pauses before the next model would cross it", BankRules.Paused(false, 24f, 25f, true) && !BankRules.Paused(false, 25f, 25f, true));
Check("and resumes a gap above that", BankRules.Paused(true, 49f, 25f, true) && !BankRules.Paused(true, 50f, 25f, true));

Check("least gain needs more ground", Math.Abs(BankRules.LeastGround(0.3f, 1.3f, 2.6f) - 0.5f) < 1e-4);
Check("least ground stays when stricter", BankRules.LeastGround(0.3f, 0.2f, 2.6f) == 0.3f);
Check("unknown rate uses least ground", BankRules.LeastGround(0.3f, 5f, 0f) == 0.3f);
Check("a gain no spot can reach stops building", BankRules.LeastGround(0.3f, 5f, 2.6f) == 1f);

var turn = new Turn();
turn.Bought(Part.Economy, 100);
Check("the buyer goes to the back", BankRules.Order(SpendOrder.TakeTurns, turn.Now(200, false))[3] == Part.Economy);
Check("a turn nobody uses expires", BankRules.Order(SpendOrder.TakeTurns, turn.Now(401, false))[0] == Part.Economy);
turn.Bought(Part.Economy, 1000);
Check("but not while upgrades are saving", BankRules.Order(SpendOrder.TakeTurns, turn.Now(1400, true))[3] == Part.Economy);
Check("and even then not forever", BankRules.Order(SpendOrder.TakeTurns, turn.Now(2801, true))[0] == Part.Economy);

float held = 360f; float Held(int r) => held;
Purse Pass(InFlight f, int now) { var q = new Purse(Held, (_, _) => 0f); f.Claim(now, q, Held); return q; }
var fly = new InFlight();
fly.Add(0, new[] { (1, 350f) }, Held);
Check("an uncharged order is kept back", Pass(fly, 10).Free(1) == 10f);
held = 15f;
Check("a charged order is not kept back twice", Pass(fly, 20).Free(1) == 15f);
held = 1000f; fly.Add(30, new[] { (1, 300f) }, Held); fly.Add(30, new[] { (1, 200f) }, Held);
held = 705f; Check("two orders, one charged", Pass(fly, 40).Free(1) == 505f);
held = 510f; Check("two orders, both charged", Pass(fly, 50).Free(1) == 510f);
fly.Add(60, new[] { (1, 300f) }, Held);
Check("a refused order lets go", Pass(fly, 106).Free(1) == 510f);

// The abilities, played out. game: the switch in the game. Orders and clicks land when land() is called.
bool game = false; bool? air = null;
void Land() { if (air is { } a) game = a; air = null; }
bool? Go(AbilityState s, int now, bool managed = true, bool bankNo = false)
{
    var w = s.Step(game, now, managed, bankNo);
    if (w is { } x) { air = x; s.Sent(x, now); }
    return w;
}
var st = new AbilityState(false, false, false);
Check("a new unit is switched on", Go(st, 0) == true && Go(st, 30) == null);
Land(); game = false; st.Clicked(game, false); // the player switched it off before the mod looked again
Check("a click beats an open order", Go(st, 60) == null && Go(st, 90) == null && st.Hands);
game = true; st.Clicked(game, false);
Check("switched on again, the mod is back", Go(st, 120, bankNo: true) == false); Land();
Check("paused is stable", Go(st, 150, bankNo: true) == null && st.Paused);
Check("resumes", Go(st, 180) == true); Land(); Go(st, 210);
Check("group order off is respected", !st.Paused && (game = false) == false && Go(st, 240) == null && st.Hands);

game = true; st = new AbilityState(true, false, false);
Go(st, 0, bankNo: true); Land(); Go(st, 30, bankNo: true);
game = true; Check("on during a pause stays on", Go(st, 60, bankNo: true) == null && st.Hands);

game = true; st = new AbilityState(true, false, false);
Go(st, 0, bankNo: true); Land(); Go(st, 30, bankNo: true); st.Clicked(false, true);
Check("off while paused stays off at resume", Go(st, 60) == null);

game = true; st = new AbilityState(true, false, false);
Go(st, 0, bankNo: true);                       // the off order is still on its way
Check("release gives back a pause in flight", st.Release(5)); Land(); game = true;
Check("and stays quiet after", Go(st, 30) == null && Go(st, 60) == null && game);
game = false; Check("switched off while the mod was off stays off", Go(st, 500) == null && st.Hands);

game = true; st = new AbilityState(true, false, false);
Go(st, 0, bankNo: true); Land(); Go(st, 30, bankNo: true); st.Release(40);
game = false; // given back, then a group order switched it off while the mod was off
Check("group order off while the mod was off stays off", Go(st, 900) == null && st.Hands);

game = true; st = new AbilityState(true, learntOff: true, alreadyThere: true);
Check("a loaded squad keeps what it has", Go(st, 0) == null);
st = new AbilityState(true, learntOff: true, alreadyThere: false);
Check("a new squad follows what was learnt", Go(st, 0) == false);

game = false; st = new AbilityState(false, false, false);
int asked = 0; for (int tick = 0; tick < 600; tick += 30) if (Go(st, tick) != null) asked++;
Check("gives up after three tries", asked == 3 && st.GaveUp);

game = true; st = new AbilityState(true, false, false);
Go(st, 0, bankNo: true); Land(); Go(st, 30, bankNo: true);
Check("switching the part off in a pause gives it back", Go(st, 60, managed: false, bankNo: true) == true && Go(st, 65, managed: false) == null); Land();
Check("and then leaves it alone", Go(st, 90, managed: false) == null && Go(st, 120, managed: false, bankNo: true) == null);

// An upgrade can take an ability away and give it back: same name, same unit, switched off again.
game = true; st = new AbilityState(true, false, false); Go(st, 0);
game = false; st = AbilityState.Again(st, game, learntOff: false);
Check("an ability an upgrade gave anew is switched on again", Go(st, 30) == true && !st.Hands);
game = true; st = new AbilityState(true, false, false); Go(st, 0); game = false; st.Clicked(game, false);
st = AbilityState.Again(st, game, learntOff: false);
Check("unless the player had switched it off", Go(st, 30) == null && st.Hands);
game = false; st = new AbilityState(false, false, false);
for (int tick = 0; tick < 600; tick += 30) Go(st, tick);
st = AbilityState.Again(st, game, learntOff: false);
Check("one the game refused gets a new try", st.Hands == false && Go(st, 630) == true);

// Keys: the modifiers must match exactly, so Ctrl+F10 is not also Ctrl+Shift+F10.
Check("reads a key", Chord.Read("Ctrl+F10") is { Key: "F10", Ctrl: true, Shift: false, Alt: false });
Check("reads two modifiers in any case", Chord.Read(" shift + CTRL + g ") is { Key: "g", Ctrl: true, Shift: true, Alt: false });
Check("empty or None is no key", Chord.Read("") == null && Chord.Read(null) == null && Chord.Read("None") == null);
Check("only a modifier is no key", Chord.Read("Ctrl+") == null && Chord.Read("Ctrl") == null);
Check("an unknown modifier is no key", Chord.Read("Strg+F9") == null);
var f10 = Chord.Read("Ctrl+F10");
Check("matches exactly", f10.Held(true, false, false) && !f10.Held(true, true, false) && !f10.Held(false, false, false) && !f10.Held(true, false, true));

var marks = new Marks();
marks.Put(true, "abi_1", 7); marks.Put(true, "abi_1", 7);
Check("the player's own switch is not taken for ours", !marks.Take(false, "abi_1", 7) && !marks.Take(true, "abi_1", 8) && !marks.Take(true, "abi_2", 7));
Check("each order is taken once", marks.Take(true, "abi_1", 7) && marks.Take(true, "abi_1", 7) && !marks.Take(true, "abi_1", 7));
marks.Put(true, "abi_1", 7); marks.Clear(); Check("a new battle forgets old orders", !marks.Take(true, "abi_1", 7));

var m = new Memory();
Check("remembers a pick", m.SetUpgrade("uni_a", "weapon#0", "upg_x") && m.Upgrade("uni_a", "weapon#0") == "upg_x");
Check("same pick is no change", !m.SetUpgrade("uni_a", "weapon#0", "upg_x"));
Check("a new pick replaces the old", m.SetUpgrade("uni_a", "weapon#0", "upg_y") && m.Upgrade("uni_a", "weapon#0") == "upg_y");
Check("unknown unit has no pick", m.Upgrade("uni_b", "weapon#0") == null);
Check("ability off is per unit type", m.SetAbility("uni_a", "abi_1", false) && m.IsOff("uni_a", "abi_1") && !m.IsOff("uni_b", "abi_1"));
var back = Memory.Read(m.Write());
Check("survives a save", back.Upgrade("uni_a", "weapon#0") == "upg_y" && back.IsOff("uni_a", "abi_1") && back.Write() == m.Write());
Check("ability back on is forgotten", m.SetAbility("uni_a", "abi_1", true) && !m.IsOff("uni_a", "abi_1"));
var odd = Memory.Read("junk\nupgrade\tonly two\noff\tu\ta\r\nupgrade\tu\ts\to\r\n\t\t\t\n");
Check("damaged lines are skipped", odd.Upgrade("u", "s") == "o" && odd.IsOff("u", "a") && odd.Upgrades == 1 && odd.AbilitiesOff == 1);
Check("names with tabs are refused", !m.SetUpgrade("a\tb", "s", "o") && !m.SetAbility(null, "x", false));
Check("research keeps the order it was learnt in", m.SetResearch("res_z", true) && m.SetResearch("res_a", true) && !m.SetResearch("res_z", true) && string.Join(",", m.Research) == "res_z,res_a");
Check("research survives a save", string.Join(",", Memory.Read(m.Write()).Research) == "res_z,res_a" && Memory.Read(m.Write()).Upgrades == m.Upgrades);
Check("research can be switched off, and keeps its place", m.SetResearch("res_z", false) && !m.SetResearch("res_z", false) && string.Join(",", m.Research) == "res_a" && List(m) == "-res_z,res_a");
Check("switched off survives a save", List(Memory.Read(m.Write())) == "-res_z,res_a" && Memory.Read(m.Write()).Write() == m.Write());
Check("switched on again, it is where it was", m.SetResearch("res_z", true) && List(m) == "res_z,res_a");
Check("switching off what is not on the list adds nothing", !m.SetResearch("res_q", false) && List(m) == "res_z,res_a");
Check("a file from 0.5.1 reads as all on", List(Memory.Read("research\tres_b\nresearch\tres_a\n")) == "res_b,res_a");

// The order, set by hand. s_ and o_ are two factions on the same list; moving one never counts the other.
string List(Memory x) => string.Join(",", x.ResearchList.Select(r => (r.On ? "" : "-") + r.Topic));
Memory Five() { var x = new Memory(); foreach (var r in new[] { "s_1", "o_1", "s_2", "o_2", "s_3" }) x.SetResearch(r, true); return x; }
bool S(string t) => t.StartsWith("s_");
var five = Five();
Check("up passes the next one of the same faction", five.MoveResearch("s_3", -1, S) && List(five) == "s_1,o_1,s_3,s_2,o_2");
Check("down does too", five.MoveResearch("s_3", 1, S) && string.Join(",", five.Research.Where(S)) == "s_1,s_2,s_3" && string.Join(",", five.Research.Where(t => !S(t))) == "o_1,o_2");
Check("the ends stop it", !five.MoveResearch("s_1", -1, S) && !five.MoveResearch("s_3", 1, S) && !five.MoveResearch("s_9", -1, S));
five = Five(); five.SetResearch("s_2", false);
Check("to the top, past ones that are off", five.MoveResearch("s_3", int.MinValue, S) && string.Join(",", five.ResearchList.Where(r => S(r.Topic)).Select(r => r.Topic)) == "s_3,s_1,s_2");
Check("a move keeps on and off", List(five).Contains("-s_2") && !List(five).Contains("-s_3"));
Check("a new order survives a save", List(Memory.Read(five.Write())) == List(five));

// The list on the screen: the player's own in order, then what the buildings offer besides.
string Rows(Memory x, params string[] offered) => string.Join(",", ResearchPlan.Rows(x.ResearchList, offered, S, t => t.EndsWith("_free")).Select(r => (r.On ? "" : "-") + r.Topic + (r.Listed ? "" : "?")));
Check("rows: own order first, then the rest switched off", Rows(Five(), "s_4", "s_2", "s_5") == "s_1,s_2,s_3,-s_4?,-s_5?");
Check("rows: every topic once", Rows(new Memory(), "s_4", "s_4") == "-s_4?");

Check("rows: free topics are on, after the list and before the rest", Rows(Five(), "s_4", "s_5_free") == "s_1,s_2,s_3,s_5_free?,-s_4?");
string Wanted(Memory x, params string[] offered) => string.Join(",", ResearchPlan.Wanted(x.ResearchList, offered, t => t.EndsWith("_free")));
Check("wanted: the list first, then what is free", Wanted(Five(), "s_4", "s_2", "s_5_free") == "s_1,o_1,s_2,o_2,s_3,s_5_free");
five = Five();
Check("a free topic can be switched off without having been on the list", five.SetResearch("s_5_free", false, addOff: true) && Wanted(five, "s_5_free") == "s_1,o_1,s_2,o_2,s_3" && List(Memory.Read(five.Write())).EndsWith(",-s_5_free"));
Check("and on again", five.SetResearch("s_5_free", true) && Wanted(five, "s_5_free").EndsWith(",s_5_free"));

// Upgrades bought without a pick, and the right-click.
bool Grows(string o) => o.StartsWith("more");
var c = new Memory();
Check("size: the only option of a slot is bought", Choices.Size(c, "boyz", new[] { "more1" }, Grows) == "more1");
Check("size: a choice is the player's", Choices.Size(c, "boyz", new[] { "more1", "gun" }, Grows) == null && Choices.Size(c, "boyz", Array.Empty<string>(), Grows) == null);
Check("size: other upgrades are not", Choices.Size(c, "boyz", new[] { "gun" }, Grows) == null);
Check("right-click off stops the size rule, for that unit type only", Choices.SwitchUnit(c, "boyz", "s#0", "more1", false, true) && Choices.Size(c, "boyz", new[] { "more1" }, Grows) == null && Choices.Size(c, "nobz", new[] { "more1" }, Grows) == "more1");
Check("that survives a save", Choices.Size(Memory.Read(c.Write()), "boyz", new[] { "more1" }, Grows) == null && Memory.Read(c.Write()).Write() == c.Write());
Check("right-click on brings it back", Choices.SwitchUnit(c, "boyz", "s#0", "more1", true, true) && !c.Skipped("boyz", "more1") && c.Upgrade("boyz", "s#0") == "more1");
Check("so does picking it by hand", c.Skip("boyz", "more1") && c.SetUpgrade("boyz", "s#0", "more1") && !c.Skipped("boyz", "more1"));
Check("a learnt pick can be switched off", c.SetUpgrade("boyz", "w#0", "gun") && Choices.SwitchUnit(c, "boyz", "w#0", "gun", false, false) && c.Upgrade("boyz", "w#0") == null && !c.Skipped("boyz", "gun"));
Check("switching off something else leaves the pick", c.SetUpgrade("boyz", "w#0", "gun") && !Choices.SwitchUnit(c, "boyz", "w#0", "axe", false, false) && c.Upgrade("boyz", "w#0") == "gun");
var none = Array.Empty<string>();
Check("building: on, and off again leaves nothing behind", Choices.SwitchBuilding(c, "tier", true, false, none) && c.Building("tier") == true && Choices.SwitchBuilding(c, "tier", false, false, none) && c.Building("tier") == null);
Check("building: off against the settings is kept", Choices.SwitchBuilding(c, "post", false, true, none) && c.Building("post") == false && Memory.Read(c.Write()).Building("post") == false);
Check("building: back to what the settings say", Choices.SwitchBuilding(c, "post", true, true, none) && c.Building("post") == null);
Check("building: one of a slot at a time", Choices.SwitchBuilding(c, "gun1", true, false, new[] { "gun1", "gun2" }) && Choices.SwitchBuilding(c, "gun2", true, false, new[] { "gun1", "gun2" }) && c.Building("gun1") == null && c.Building("gun2") == true && c.BuildingsOn == 1);
Check("damaged building lines are skipped", Memory.Read("building\tx\nbuilding\tx\tmaybe\nskip\tx\n").Write() == "");

// What may start now. W waits for its building or a condition, R is ready, S started, N not here.
string Next(string stands, bool strict) => string.Join("", ResearchPlan.Next(stands.Select((c, i) => i.ToString()), t => stands[int.Parse(t)] switch
    { 'W' => Stand.Waits, 'R' => Stand.Ready, 'S' => Stand.Started, _ => Stand.NotHere }, strict));
Check("flexible: every ready one in order", Next("SWRNR", false) == "24");
Check("strict: one that waits holds up the ones behind it", Next("SWRNR", true) == "");
Check("strict: only the first one that is not started", Next("SNRR", true) == "2");
Check("strict: one this battle does not offer holds up nothing", Next("NNR", true) == "2");
Check("strict: nothing left", Next("SSN", true) == "");
string Open(string stands) => ResearchPlan.NextUp(stands.Select((c, i) => i.ToString()), t => stands[int.Parse(t)] switch { 'W' => Stand.Waits, 'R' => Stand.Ready, 'S' => Stand.Started, _ => Stand.NotHere });
string After(string own, string free, bool strict) => string.Join("", ResearchPlan.Next(own.Select((c, i) => i.ToString()).ToList(), (own + free).Select((c, i) => i.ToString()), t => (own + free)[int.Parse(t)] switch
    { 'W' => Stand.Waits, 'R' => Stand.Ready, 'S' => Stand.Started, _ => Stand.NotHere }, strict));
Check("strict: free topics wait for the list", After("SW", "RR", true) == "" && After("SR", "RR", true) == "1");
Check("strict: then start in any order", After("SN", "WRR", true) == "34" && After("", "WR", true) == "1");
Check("flexible: free topics come after the list", After("WR", "RWR", false) == "124");
Check("the one whose turn it is", Open("SNWR") == "2" && Open("SS") == null);

// A panel hangs under the strips, but never off the bottom of the screen.
Check("a panel with room stays under the strip", Layout.Top(40, 860, 1080) == 40);
Check("without room it moves up", Layout.Top(400, 860, 1080) == 216);
Check("on a low screen it starts at the top", Layout.Top(400, 1000, 900) == 4);
Check("odd research names are refused", !m.SetResearch("a\tb", true) && !m.SetResearch("", true) && Memory.Read("research\nresearch\t\nresearch\ta\tb\n").Research.Count == 0);

// Research in one battle. Building 1 stands unless lost says so.
bool lost = false; bool Stands(int e) => !lost;
var tp = new Topics();
Check("research the player did not start teaches nothing", !tp.Seen("res", 1, false, Stands) && !tp.Seen("res", -1, true, Stands) && !tp.Left("res"));
tp.Clicked("res", false);
Check("a click the game refused teaches nothing", !tp.Seen("res", -1, false, Stands) && tp.AnyClicked);
Check("the player's own start is learnt once", tp.Seen("res", 1, false, Stands) && !tp.Seen("res", 1, false, Stands));
tp = new Topics(); tp.Clicked("res", false);
Check("also when it is done at once", tp.Seen("res", -1, true, Stands));
tp = new Topics(); tp.Seen("res", 1, false, Stands); tp.Clicked("res", true);
Check("cancelled is left alone, also while the order is on its way", !tp.Seen("res", 1, false, Stands) && tp.Left("res") && !tp.Seen("res", -1, false, Stands) && tp.Left("res"));
tp.Clicked("res", false);
Check("started again by the player, the mod is back", tp.Seen("res", 1, false, Stands) && !tp.Left("res"));
tp = new Topics(); tp.Seen("res", 1, false, Stands); tp.Seen("res", -1, false, Stands);
Check("stopped without a click is left alone too", tp.Left("res"));
tp = new Topics(); tp.Seen("res", 1, false, Stands); lost = true; tp.Seen("res", -1, false, Stands);
Check("lost with its building, it may start again", !tp.Left("res")); lost = false;
tp = new Topics(); tp.Seen("res", 1, false, Stands); tp.Seen("res", -1, true, Stands); tp.Seen("res", -1, true, Stands);
Check("finished is not cancelled", !tp.Left("res"));
m.Clear(); Check("forget everything", m.Write() == "");

var ini = Ini.Read("# note\r\n[Spending]\r\nReserveRequisition = 150\r\n\r\n[General]\nToggleHotkey = Ctrl+F9\nnonsense\nA = b = c\n");
Check("reads a cfg", ini["Spending.ReserveRequisition"] == "150" && ini["General.ToggleHotkey"] == "Ctrl+F9" && ini["General.A"] == "b = c" && ini.Count == 3);
const string real = @"D:\Games\Steam\steamapps\common\DawnOfWar4\DawnOfWar4\BepInEx\config\dow4.autoeconomy.cfg";
if (File.Exists(real)) Check("reads the real Easy Econ cfg", Ini.Read(File.ReadAllText(real)).ContainsKey("Convergence.MaxConvergences"));

Console.WriteLine($"{n - bad} of {n} passed");
return bad == 0 ? 0 : 1;
