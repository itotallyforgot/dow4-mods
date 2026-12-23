// Checks for ConquestColours.Picks. Run: dotnet run --project dow4/plugins/ConquestColours.Checks
using System;
using System.Collections.Generic;
using System.Linq;
using ConquestColours;
using Dow4Shared;

int n = 0, bad = 0;
void Eq<T>(string name, T got, T want)
{
    n++;
    if (!EqualityComparer<T>.Default.Equals(got, want)) { bad++; Console.WriteLine($"FAIL {name}: got {got}, want {want}"); }
}
void Is(string name, bool got, bool want) => Eq(name, got, want);

SchemeInfo S(string id, bool builtIn = true, bool advType = false, bool edited = false)
    => new SchemeInfo(id, id + " title", builtIn, advType, edited);

// Mode parsing and formatting
Eq("parse empty", ForceSetting.Parse("").Mode, PaintMode.Default);
Eq("parse null", ForceSetting.Parse(null).Mode, PaintMode.Default);
Eq("parse whitespace", ForceSetting.Parse("   ").Mode, PaintMode.Default);
Eq("parse Default", ForceSetting.Parse("Default").Mode, PaintMode.Default);
Eq("parse default lower", ForceSetting.Parse("default").Mode, PaintMode.Default);
Eq("parse Random", ForceSetting.Parse("Random").Mode, PaintMode.Random);
Eq("parse RandomCustom", ForceSetting.Parse("RandomCustom").Mode, PaintMode.RandomCustom);
Eq("parse randomcustom lower", ForceSetting.Parse(" randomcustom ").Mode, PaintMode.RandomCustom);
Eq("parse Scheme: mode", ForceSetting.Parse("Scheme:uKshSuLPkKxa7V7dgcc7Q").Mode, PaintMode.Scheme);
Eq("parse Scheme: id", ForceSetting.Parse("Scheme:uKshSuLPkKxa7V7dgcc7Q").SchemeId, "uKshSuLPkKxa7V7dgcc7Q");
Eq("parse bare id mode", ForceSetting.Parse("P9XRhDfoBE6ZD4L66k2jQ").Mode, PaintMode.Scheme);
Eq("parse bare id id", ForceSetting.Parse("P9XRhDfoBE6ZD4L66k2jQ").SchemeId, "P9XRhDfoBE6ZD4L66k2jQ");
Eq("parse Scheme: empty id is Default", ForceSetting.Parse("Scheme:").Mode, PaintMode.Default);
Eq("format Default", ForceSetting.Default.ToString(), "Default");
Eq("format Random", new ForceSetting(PaintMode.Random, null).ToString(), "Random");
Eq("format RandomCustom", new ForceSetting(PaintMode.RandomCustom, null).ToString(), "RandomCustom");
Eq("format Scheme", ForceSetting.Of("abc").ToString(), "Scheme:abc");
Eq("parse Selection", ForceSetting.Parse("Selection").Mode, PaintMode.Selection);
Eq("parse selection lower", ForceSetting.Parse(" selection ").Mode, PaintMode.Selection);
Eq("parse YourPaint", ForceSetting.Parse("YourPaint").Mode, PaintMode.YourPaint);
Eq("parse yourpaint lower", ForceSetting.Parse("yourpaint").Mode, PaintMode.YourPaint);
Eq("parse Selection has no id", ForceSetting.Parse("Selection").SchemeId, null);
Eq("format Selection", new ForceSetting(PaintMode.Selection, "ignored").ToString(), "Selection");
Eq("format YourPaint", new ForceSetting(PaintMode.YourPaint, null).ToString(), "YourPaint");
Eq("scheme literally named Selection keeps prefix", ForceSetting.Parse("Scheme:Selection").Mode, PaintMode.Scheme);
Eq("scheme literally named YourPaint keeps id", ForceSetting.Parse("Scheme:YourPaint").SchemeId, "YourPaint");
foreach (var raw in new[] { "Default", "Selection", "YourPaint", "Random", "RandomCustom", "Scheme:x_y-z", "Scheme:Random", "Scheme:Selection" })
    Eq($"round trip {raw}", ForceSetting.Parse(ForceSetting.Parse(raw).ToString()).ToString(), raw);
Eq("scheme literally named Random keeps prefix", ForceSetting.Parse("Scheme:Random").Mode, PaintMode.Scheme);

// Faction of a force (PC Rules.Base: second armies are base + 10)
Eq("faction SpaceMarines", Picks.FactionOf(1), 1);
Eq("faction Mechanicus", Picks.FactionOf(4), 4);
Eq("faction ImperialGuard", Picks.FactionOf(5), 5);
Eq("faction Mod9", Picks.FactionOf(9), 9);
Eq("faction SpaceMarines2", Picks.FactionOf(11), 1);
Eq("faction Orks2", Picks.FactionOf(12), 2);
Eq("faction Necrons2", Picks.FactionOf(13), 3);
Eq("faction Mechanicus2", Picks.FactionOf(14), 4);

// Custom / Advanced flag: user scheme OR SchemeType==Advanced OR EditedInAdvancedMode
Is("custom: built-in preset", S("a").Custom, false);
Is("custom: user scheme", S("a", builtIn: false).Custom, true);
Is("custom: built-in but Advanced type", S("a", advType: true).Custom, true);
Is("custom: built-in but edited in advanced", S("a", edited: true).Custom, true);

// Pools
var all = new List<SchemeInfo> { S("c"), S("a", builtIn: false), S("b"), S("d", edited: true), S("a", builtIn: false), S(""), S(null) };
Eq("pool any", string.Join(",", Picks.Pool(all, PaintMode.Random)), "a,b,c,d");
Eq("pool custom", string.Join(",", Picks.Pool(all, PaintMode.RandomCustom)), "a,d");
Eq("pool default empty", Picks.Pool(all, PaintMode.Default).Count, 0);
Eq("pool scheme empty", Picks.Pool(all, PaintMode.Scheme).Count, 0);
Eq("pool null list", Picks.Pool(null, PaintMode.Random).Count, 0);
Eq("pool sorted ordinal", string.Join(",", Picks.Pool(new List<SchemeInfo> { S("b"), S("B"), S("a") }, PaintMode.Random)), "B,a,b");

// Own-scheme exclusion: only when another candidate remains
Eq("own excluded", string.Join(",", Picks.WithoutOwn(new List<string> { "a", "b", "c" }, new[] { "b" })), "a,c");
Eq("own all excluded keeps pool", string.Join(",", Picks.WithoutOwn(new List<string> { "b" }, new[] { "b" })), "b");
Eq("own two excluded", string.Join(",", Picks.WithoutOwn(new List<string> { "a", "b", "c" }, new[] { "b", "c" })), "a");
Eq("own null set", string.Join(",", Picks.WithoutOwn(new List<string> { "a", "b" }, null)), "a,b");
Eq("own null entries ignored", string.Join(",", Picks.WithoutOwn(new List<string> { "a", "b" }, new string[] { null, "" })), "a,b");
Eq("own empty pool", Picks.WithoutOwn(new List<string>(), new[] { "a" }).Count, 0);

// Stable hash (FNV-1a 64): fixed vectors so a runtime change cannot reshuffle saved campaigns
Eq("fnv empty", Picks.Fnv(""), 14695981039346656037UL);
Eq("fnv a", Picks.Fnv("a"), 0xaf63dc4c8601ec8cUL);
Eq("fnv foobar", Picks.Fnv("foobar"), 0x85944171f73967e8UL);

// Deterministic seeded pick
var pool5 = new List<string> { "a", "b", "c", "d", "e" };
string p1 = Picks.Pick(pool5, "save1", 42, "Orks2|Random", 0, null);
Eq("pick deterministic", Picks.Pick(pool5, "save1", 42, "Orks2|Random", 0, null), p1);
Is("pick in pool", pool5.Contains(p1), true);
Eq("pick empty pool", Picks.Pick(new List<string>(), "s", 1, "k", 0, null), null);
Eq("pick null pool", Picks.Pick(null, "s", 1, "k", 0, null), null);
Eq("pick single", Picks.Pick(new List<string> { "x" }, "s", 1, "k", 0, "x"), "x");
Eq("pick avoids previous", Picks.Pick(pool5, "save1", 42, "Orks2|Random", 0, p1) != p1, true);
Eq("pick avoid unknown no effect", Picks.Pick(pool5, "save1", 42, "Orks2|Random", 0, "zzz"), p1);
// Different inputs spread over the pool: across 40 save ids every scheme gets picked at least once
var seen = new HashSet<string>();
for (int i = 0; i < 40; i++) seen.Add(Picks.Pick(pool5, "save" + i, 7, "Necrons|Random", 0, null));
Eq("pick spreads over save ids", seen.Count, 5);
seen.Clear();
for (int r = 0; r < 40; r++) seen.Add(Picks.Pick(pool5, "save1", 7, "Necrons|Random", r, null));
Eq("pick spreads over rerolls", seen.Count, 5);
seen.Clear();
for (int s = 0; s < 40; s++) seen.Add(Picks.Pick(pool5, "save1", s, "Necrons|Random", 0, null));
Eq("pick spreads over seeds", seen.Count, 5);

// Resolve
var store = new PickStore();
var factionSchemes = new List<SchemeInfo> { S("preset1"), S("preset2"), S("mine1", builtIn: false), S("mine2", builtIn: false), S("adv", edited: true) };
Eq("resolve default", Picks.Resolve(ForceSetting.Default, factionSchemes, null, store, "s1", 5, "Orks"), null);
Eq("resolve scheme present", Picks.Resolve(ForceSetting.Of("mine1"), factionSchemes, null, store, "s1", 5, "Orks"), "mine1");
Eq("resolve scheme missing falls back", Picks.Resolve(ForceSetting.Of("gone"), factionSchemes, null, store, "s1", 5, "Orks"), null);
Eq("resolve scheme other faction falls back", Picks.Resolve(ForceSetting.Of("necron1"), factionSchemes, null, store, "s1", 5, "Orks"), null);
Eq("resolve scheme no campaign still works", Picks.Resolve(ForceSetting.Of("mine1"), factionSchemes, null, store, null, 0, "Orks"), "mine1");
Is("resolve scheme does not dirty store", store.Dirty, false);
var random = new ForceSetting(PaintMode.Random, null);
var randomCustom = new ForceSetting(PaintMode.RandomCustom, null);
string r1 = Picks.Resolve(random, factionSchemes, null, store, "s1", 5, "Orks");
Is("resolve random in pool", factionSchemes.Any(s => s.Id == r1), true);
Is("resolve random dirties store", store.Dirty, true);
Eq("resolve random stored", store.Get("s1", "Orks|Random"), r1);
Eq("resolve random locked", Picks.Resolve(random, factionSchemes, null, store, "s1", 5, "Orks"), r1);
// Locked even if the pool grows (new scheme saved mid-campaign)
var grown = factionSchemes.Concat(new[] { S("aaa-new"), S("zzz-new", builtIn: false) }).ToList();
Eq("resolve random locked when pool grows", Picks.Resolve(random, grown, null, store, "s1", 5, "Orks"), r1);
string rc = Picks.Resolve(randomCustom, factionSchemes, null, store, "s1", 5, "Orks");
Is("resolve random custom only custom", new[] { "mine1", "mine2", "adv" }.Contains(rc), true);
Eq("resolve no campaign random falls back", Picks.Resolve(random, factionSchemes, null, store, null, 5, "Orks"), null);
Eq("resolve empty campaign id random falls back", Picks.Resolve(random, factionSchemes, null, store, "", 5, "Orks"), null);
Eq("resolve random empty pool falls back", Picks.Resolve(random, new List<SchemeInfo>(), null, store, "s1", 5, "Necrons"), null);
Eq("resolve random custom no custom falls back", Picks.Resolve(randomCustom, new List<SchemeInfo> { S("p1"), S("p2") }, null, store, "s1", 5, "Mechanicus"), null);
Eq("resolve null schemes falls back", Picks.Resolve(random, null, null, store, "s1", 5, "Mechanicus"), null);
// Stored pick that vanished from the pool (scheme deleted) is re-picked
var store2 = new PickStore();
store2.Set("s2", "Orks|Random", "deleted");
string repick = Picks.Resolve(random, factionSchemes, null, store2, "s2", 5, "Orks");
Is("resolve stale pick replaced", repick != "deleted" && factionSchemes.Any(s => s.Id == repick), true);
Eq("resolve stale pick persisted", store2.Get("s2", "Orks|Random"), repick);
// Own-scheme exclusion for mirror forces
var mirror = new List<SchemeInfo> { S("own"), S("other") };
var store3 = new PickStore();
for (int i = 0; i < 20; i++)
    Eq($"resolve mirror excludes own {i}", Picks.Resolve(random, mirror, new[] { "own" }, store3, "m" + i, i, "SpaceMarines2"), "other");
Eq("resolve mirror only own keeps it", Picks.Resolve(random, new List<SchemeInfo> { S("own") }, new[] { "own" }, store3, "m", 1, "SpaceMarines2"), "own");
// A stored pick that has since become the player's own scheme is replaced when another candidate exists
var store4 = new PickStore();
store4.Set("s4", "Allies|Random", "own");
Eq("resolve stored own replaced", Picks.Resolve(random, mirror, new[] { "own" }, store4, "s4", 1, Picks.AlliesKey), "other");
// Specific scheme ignores own exclusion: the player chose it
Eq("resolve specific own allowed", Picks.Resolve(ForceSetting.Of("own"), mirror, new[] { "own" }, store4, "s4", 1, Picks.AlliesKey), "own");
// Different forces in one campaign are resolved independently but deterministically
var storeA = new PickStore();
var storeB = new PickStore();
var big = Enumerable.Range(0, 30).Select(i => S("s" + i.ToString("00"))).ToList();
foreach (var force in new[] { "Orks", "Orks2", "Necrons", Picks.AlliesKey })
    Eq($"resolve same inputs same pick {force}", Picks.Resolve(random, big, null, storeA, "camp", 9, force), Picks.Resolve(random, big, null, storeB, "camp", 9, force));
Is("resolve forces differ somewhere",
    new[] { "Orks", "Orks2", "Necrons", "Mechanicus", "Necrons2" }.Select(f => storeA.Get("camp", f + "|Random") ?? Picks.Resolve(random, big, null, storeA, "camp", 9, f)).Distinct().Count() > 1, true);

// Reroll
var store5 = new PickStore();
string before = Picks.Resolve(random, big, null, store5, "r", 3, "Orks");
string beforeOther = Picks.Resolve(random, big, null, store5, "keep", 3, "Orks");
store5.Dirty = false;
store5.Reroll("r");
Is("reroll dirties", store5.Dirty, true);
Eq("reroll count", store5.RerollOf("r"), 1);
Eq("reroll clears picks", store5.Get("r", "Orks|Random"), null);
Eq("reroll keeps previous", store5.Previous("r", "Orks|Random"), before);
string after = Picks.Resolve(random, big, null, store5, "r", 3, "Orks");
Is("reroll changes pick", after != before, true);
Eq("reroll other save untouched", store5.Get("keep", "Orks|Random"), beforeOther);
Eq("reroll other save count", store5.RerollOf("keep"), 0);
store5.Reroll("r");
string after2 = Picks.Resolve(random, big, null, store5, "r", 3, "Orks");
Is("second reroll avoids last pick", after2 != after, true);
var two = new List<SchemeInfo> { S("x"), S("y") };
var store6 = new PickStore();
string t0 = Picks.Resolve(random, two, null, store6, "t", 1, "Orks");
store6.Reroll("t");
string t1 = Picks.Resolve(random, two, null, store6, "t", 1, "Orks");
Is("reroll of two flips", t1 != t0, true);
store6.Reroll("t");
Is("reroll of two flips back", Picks.Resolve(random, two, null, store6, "t", 1, "Orks") == t0, true);
store6.Reroll(null);
store6.Reroll("");
Eq("reroll without save id ignored", store6.RerollOf(""), 0);

// Store serialise / deserialise keyed by save id
var st = new PickStore();
st.Set("save-A", "Orks|Random", "id1");
st.Set("save-A", "Allies|RandomCustom", "id2");
st.Set("save-B", "Necrons2|Random", "id3");
st.Reroll("save-B");
st.Set("save-B", "Necrons2|Random", "id4");
string json = st.Serialize();
var back = PickStore.Deserialize(json, out string err);
Eq("json no error", err, null);
Eq("json pick A1", back.Get("save-A", "Orks|Random"), "id1");
Eq("json pick A2", back.Get("save-A", "Allies|RandomCustom"), "id2");
Eq("json pick B", back.Get("save-B", "Necrons2|Random"), "id4");
Eq("json previous B", back.Previous("save-B", "Necrons2|Random"), "id3");
Eq("json reroll B", back.RerollOf("save-B"), 1);
Eq("json reroll A", back.RerollOf("save-A"), 0);
Is("json loaded not dirty", back.Dirty, false);
Eq("json round trip stable", back.Serialize(), json);
Eq("json unknown save", back.Get("nope", "Orks|Random"), null);
var empty = PickStore.Deserialize("", out err);
Eq("json empty text no error", err, null);
Eq("json empty text empty store", empty.Get("save-A", "Orks|Random"), null);
var junk = PickStore.Deserialize("{not json", out err);
Is("json malformed reports error", err != null, true);
Eq("json malformed empty store", junk.Get("save-A", "Orks|Random"), null);
var odd = PickStore.Deserialize("{\"version\":1,\"saves\":{\"s\":{\"reroll\":\"x\",\"picks\":{\"k\":5,\"ok\":\"v\"},\"previous\":[]},\"t\":7}}", out err);
Eq("json odd types no error", err, null);
Eq("json odd types keeps valid pick", odd.Get("s", "ok"), "v");
Eq("json odd types drops bad pick", odd.Get("s", "k"), null);
Eq("json odd types reroll 0", odd.RerollOf("s"), 0);
var wrongRoot = PickStore.Deserialize("[1,2]", out err);
Eq("json array root no picks", wrongRoot.Get("s", "k"), null);
Eq("json Get null save", st.Get(null, "k"), null);
st.Set(null, "k", "v");
st.Set("", "k", "v");
Eq("json Set without save id ignored", st.Get("", "k"), null);

// Names: what the dropdowns and Planetary Conquest's page show and the cfg stores
string P(string id, string title, bool builtIn) => SchemeNames.Plain(id, title, builtIn);
Eq("name built-in from text key", P("szarekandynasty", "ARMY_SZAREKHAN", true), "Szarekhan Dynasty");
Eq("name built-in without title", P("bloodravens", "", true), "Blood Ravens");
Eq("name built-in titled with its id", P("goffs", "goffs", true), "Goffs");
Eq("name built-in real title kept", P("x1", "Imperial Blue", true), "Imperial Blue");
Eq("name unknown built-in tidied", P("new_chapter", "KEY_X", true), "New chapter");
Eq("name own title kept", P("uKsh", "Empire-ium", false), "Empire-ium");
Eq("name own title trimmed", P("pAkB", "Flesh Tearers ", false), "Flesh Tearers");
Eq("name own underscores become spaces", P("ab", "dark_necrons", false), "dark necrons");
Eq("name own without title", P("yp2xg0mjc06Pud9XiDWp2Q", null, false), "Unnamed scheme");
Eq("name own titled with a text key", P("yp2x", "ARMY_PAINTER_1", false), "Unnamed scheme");
Eq("name own titled with its id", P("yp2x", "yp2x", false), "Unnamed scheme");

var named = new List<SchemeInfo> { new("goffs", "Goffs", true, false, false), new("hb7t", "Blood Cave Boyz", false, false, false), new("u1", "Unnamed scheme", false, false, false), new("u2", "Unnamed scheme", false, false, false) };
var idOf = new Dictionary<string, string>();
var rival = Choices.Labels(false, named, idOf);
Eq("enemy list", string.Join("|", rival), "Default|Army Painter selection|Same as your paint|Random|Random (my schemes)|Goffs (preset)|Blood Cave Boyz|Unnamed scheme|Unnamed scheme (2)");
Eq("your list", string.Join("|", Choices.Labels(true, named, new())), "Default|Army Painter selection|Random|Random (my schemes)|Goffs (preset)|Blood Cave Boyz|Unnamed scheme|Unnamed scheme (2)");
foreach (var (label, stored) in new[] { ("Default", "Default"), ("Army Painter selection", "Selection"), ("Same as your paint", "YourPaint"), ("Random", "Random"), ("Random (my schemes)", "RandomCustom"), ("Blood Cave Boyz", "Scheme:hb7t"), ("Unnamed scheme (2)", "Scheme:u2") })
{
    Eq("read " + label, Choices.Parse(label, idOf).ToString(), stored);
    Eq("0.1.x value becomes " + label, Choices.Format(ForceSetting.Parse(stored), idOf), label);
}
Eq("read unknown name", Choices.Parse("Deleted", idOf).Mode, PaintMode.Default);
Eq("0.1.x value of a deleted scheme", Choices.Format(ForceSetting.Of("gone"), idOf), null);
Eq("step forward", Choices.Step(rival, "Default", 1), "Army Painter selection");
Eq("step back wraps", Choices.Step(rival, "Default", -1), "Unnamed scheme (2)");
Eq("step last wraps", Choices.Step(rival, "Unnamed scheme (2)", 1), "Default");
Eq("step unknown starts at Default", Choices.Step(rival, "Deleted", 1), "Army Painter selection");
Eq("army name", Choices.ArmyName(13), "Necrons (Rival Dynasty)");
Eq("army name base", Choices.ArmyName(4), "Adeptus Mechanicus");
Eq("army name mod", Choices.ArmyName(6), null);

var selection = new ForceSetting(PaintMode.Selection, null);
var yourPaint = new ForceSetting(PaintMode.YourPaint, null);
// Live modes: YourPaint -> its row if listed, else Army Painter selection if listed, else null (Default)
var liveAll = new List<SchemeInfo> { S("sel"), S("row"), S("other", builtIn: false) };
Eq("live selection", Picks.Live(PaintMode.Selection, "row", "sel", liveAll), "sel");
Eq("live selection ignores your paint", Picks.Live(PaintMode.Selection, "row", null, liveAll), null);
Eq("live your paint row", Picks.Live(PaintMode.YourPaint, "row", "sel", liveAll), "row");
Eq("live your paint empty -> selection", Picks.Live(PaintMode.YourPaint, "", "sel", liveAll), "sel");
Eq("live your paint null -> selection", Picks.Live(PaintMode.YourPaint, null, "sel", liveAll), "sel");
Eq("live your paint gone -> selection", Picks.Live(PaintMode.YourPaint, "deleted", "sel", liveAll), "sel");
Eq("live your paint empty, no selection -> default", Picks.Live(PaintMode.YourPaint, "", null, liveAll), null);
Eq("live selection gone -> default", Picks.Live(PaintMode.Selection, null, "deleted", liveAll), null);
Eq("live no schemes -> default", Picks.Live(PaintMode.YourPaint, "row", "sel", null), null);
Eq("live other modes -> null", Picks.Live(PaintMode.Random, "row", "sel", liveAll), null);
Eq("live default -> null", Picks.Live(PaintMode.Default, "row", "sel", liveAll), null);
// Live modes never touch the picks store and are not random
var storeLive = new PickStore();
Eq("resolve ignores selection", Picks.Resolve(selection, liveAll, null, storeLive, "s", 1, "Orks"), null);
Eq("resolve ignores your paint", Picks.Resolve(yourPaint, liveAll, null, storeLive, "s", 1, "Orks"), null);
Is("live modes leave store clean", storeLive.Dirty, false);
Eq("pool empty for selection", Picks.Pool(liveAll, PaintMode.Selection).Count, 0);
Eq("pool empty for your paint", Picks.Pool(liveAll, PaintMode.YourPaint).Count, 0);

// Battle slot classification (team decides ally vs enemy; faction only separates the third party)
const int SM = 1, Orks = 2, Nec = 3, Mech = 4, SM2 = 11, Orks2 = 12;
Eq("slot local untouched", Picks.ClassifySlot(true, false, 1, 1, SM, Orks, 0), Picks.NoForce);
Eq("slot empty untouched", Picks.ClassifySlot(false, false, 2, 1, Orks, Orks, 0), Picks.NoForce);
Eq("slot ally", Picks.ClassifySlot(false, true, 1, 1, SM, Orks, 0), Picks.AllySlot);
Eq("slot enemy", Picks.ClassifySlot(false, true, 2, 1, Orks, Orks, 0), Orks);
Eq("slot enemy second army", Picks.ClassifySlot(false, true, 2, 1, Orks, Orks2, 0), Orks2);
Eq("slot mirror enemy by team", Picks.ClassifySlot(false, true, 2, 1, SM, SM2, 0), SM2);
Eq("slot mirror ally by team", Picks.ClassifySlot(false, true, 1, 1, SM, SM2, 0), Picks.AllySlot);
Eq("slot third party", Picks.ClassifySlot(false, true, 3, 1, Nec, Orks, Nec), Nec);
Eq("slot third party sharing enemy team", Picks.ClassifySlot(false, true, 2, 1, Mech, Orks, Mech), Mech);
Eq("slot enemy when third present", Picks.ClassifySlot(false, true, 2, 1, Orks, Orks, Mech), Orks);
Eq("slot third same faction as enemy ignored", Picks.ClassifySlot(false, true, 2, 1, Orks, Orks, Orks2), Orks);
Eq("slot no enemy known", Picks.ClassifySlot(false, true, 2, 1, Orks, 0, 0), Picks.NoForce);
Eq("slot ally even with matching third faction", Picks.ClassifySlot(false, true, 1, 1, Nec, Orks, Nec), Picks.AllySlot);

// Random each battle for your army
Eq("battle key", Picks.BattleKey("59", 51), "59@51");
Eq("battle key no land", Picks.BattleKey(null, 51), null);
Is("battle key changes with turn", Picks.BattleKey("59", 51) != Picks.BattleKey("59", 52), true);

// Your own slot is never classified as an AI force; the battle adds it separately as YouSlot
Eq("local slot not a force", Picks.ClassifySlot(true, false, 1, 1, 1, 3, 0), Picks.NoForce);
Is("you slot distinct", Picks.YouSlot != Picks.AllySlot && Picks.YouSlot != Picks.NoForce, true);

Console.WriteLine(bad == 0 ? $"OK {n} checks" : $"{bad} of {n} checks FAILED");
return bad == 0 ? 0 : 1;
