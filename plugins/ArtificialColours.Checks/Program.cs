// Checks for ArtificialColours.Logic. Run: dotnet run --project dow4/plugins/ArtificialColours.Checks
using System;
using System.Collections.Generic;
using System.Linq;
using ArtificialColours;
using ConquestColours;

int n = 0, bad = 0;
void Eq<T>(string name, T got, T want)
{
    n++;
    if (!EqualityComparer<T>.Default.Equals(got, want)) { bad++; Console.WriteLine($"FAIL {name}: got {got}, want {want}"); }
}

SchemeInfo S(string id, string title, bool builtIn) => new SchemeInfo(id, title, builtIn, false, false);

// Roles
Eq("local is You", Logic.Classify(true, false, 1, 1), Role.You);
Eq("human non-local is None", Logic.Classify(false, false, 2, 1), Role.None);
Eq("AI same team is Ally", Logic.Classify(false, true, 1, 1), Role.Ally);
Eq("AI other team is Enemy", Logic.Classify(false, true, 2, 1), Role.Enemy);
Eq("AI with unknown local team is Enemy", Logic.Classify(false, true, 0, int.MinValue), Role.Enemy);

// Labels
var schemes = new List<SchemeInfo> { S("a1", "Raven Guard", true), S("b2", "My Ravens", false), S("c3", "My Ravens", false), S("d4", "Random", false), S("", "blank", false), null };
var ids = new Dictionary<string, string>();
var you = Logic.Labels(Role.You, schemes, ids);
Eq("You keywords", string.Join("|", you.Take(4)), "Default|Army Painter selection|Random|Random (my schemes)");
Eq("preset marked", you[4], "Raven Guard (preset)");
Eq("own title plain", you[5], "My Ravens");
Eq("duplicate title numbered", you[6], "My Ravens (2)");
Eq("scheme titled Random renamed", you[7], "Random (2)");
Eq("blank id and null skipped", you.Count, 8);
Eq("idOf preset", ids["Raven Guard (preset)"], "a1");
Eq("idOf duplicate", ids["My Ravens (2)"], "c3");
Eq("idOf renamed keyword", ids["Random (2)"], "d4");
Eq("idOf has no keywords", ids.ContainsKey("Random"), false);
var enemy = Logic.Labels(Role.Enemy, schemes, new Dictionary<string, string>());
Eq("Enemy has no Painter", enemy.Contains(Logic.Painter), false);
Eq("Enemy keywords", string.Join("|", enemy.Take(3)), "Default|Random|Random (my schemes)");
Eq("null schemes gives keywords", Logic.Labels(Role.Ally, null, new Dictionary<string, string>()).Count, 3);
Eq("labels distinct", you.Distinct().Count(), you.Count);

// Parse
Eq("parse null", Logic.Parse(null, Role.Enemy, ids).Kind, ChoiceKind.Default);
Eq("parse Default", Logic.Parse("Default", Role.Enemy, ids).Kind, ChoiceKind.Default);
Eq("parse Painter for You", Logic.Parse(Logic.Painter, Role.You, ids).Kind, ChoiceKind.Painter);
Eq("parse Painter for Enemy is Default", Logic.Parse(Logic.Painter, Role.Enemy, ids).Kind, ChoiceKind.Default);
Eq("parse Random", Logic.Parse("Random", Role.Enemy, ids).Setting.Mode, PaintMode.Random);
Eq("parse Random mine", Logic.Parse("Random (my schemes)", Role.Ally, ids).Setting.Mode, PaintMode.RandomCustom);
Eq("parse scheme kind", Logic.Parse("My Ravens (2)", Role.Enemy, ids).Kind, ChoiceKind.Setting);
Eq("parse scheme id", Logic.Parse("My Ravens (2)", Role.Enemy, ids).Setting.SchemeId, "c3");
Eq("parse scheme titled Random", Logic.Parse("Random (2)", Role.Enemy, ids).Setting.SchemeId, "d4");
Eq("parse unknown is Default", Logic.Parse("Deleted Scheme", Role.Enemy, ids).Kind, ChoiceKind.Default);
Eq("parse with null map is Default", Logic.Parse("My Ravens", Role.Enemy, null).Kind, ChoiceKind.Default);

// Names saved by 0.1.0, which listed built-in schemes by identifier
var idsNow = new Dictionary<string, string>();
Logic.Labels(Role.Enemy, new List<SchemeInfo> { S("goffs", "Goffs", true), S("yp2x", "Unnamed scheme", false) }, idsNow);
Eq("old preset label", Logic.FromOldLabel("goffs (preset)", idsNow), "Goffs (preset)");
Eq("old bare identifier", Logic.FromOldLabel("yp2x", idsNow), "Unnamed scheme");
Eq("old label of a deleted scheme", Logic.FromOldLabel("gone (preset)", idsNow), null);
Eq("old label empty", Logic.FromOldLabel("", idsNow), null);

// Order
var o = Logic.ParseOrder("{\"orderId\":\"5-1-kro-38\",\"scenario\":\"Iceland_X\",\"playerFaction\":\"sm\",\"issuedAt\":1796902000000,\"enemySubs\":[\"ork:Goffs\"]}");
Eq("order id", o?.Id, "5-1-kro-38");
Eq("order scenario", o?.Scenario, "Iceland_X");
Eq("order player", o?.Player, "sm");
Eq("order issued", o?.IssuedAt ?? 0, 1796902000000L);
Eq("order key", o?.Key, "5-1-kro-38@1796902000000");
Eq("order not coop", o?.Coop ?? true, false);
Eq("order usable fresh", o.Usable(1796902000000L + 1000), true);
Eq("order usable at 12 h", o.Usable(1796902000000L + OrderInfo.MaxAgeMs), true);
Eq("order stale past 12 h", o.Usable(1796902000000L + OrderInfo.MaxAgeMs + 1), false);
Eq("coop object", Logic.ParseOrder("{\"orderId\":\"x\",\"coop\":{\"mode\":\"host\"}}")?.Coop ?? false, true);
Eq("coop object not usable", Logic.ParseOrder("{\"orderId\":\"x\",\"coop\":{\"mode\":\"host\"}}").Usable(0), false);
Eq("coop false is not coop", Logic.ParseOrder("{\"orderId\":\"x\",\"coop\":false}")?.Coop ?? true, false);
Eq("no issuedAt usable", Logic.ParseOrder("{\"orderId\":\"x\"}").Usable(long.MaxValue), true);
Eq("no id is null", Logic.ParseOrder("{\"scenario\":\"s\"}") == null, true);
Eq("malformed is null", Logic.ParseOrder("{not json") == null, true);
Eq("empty is null", Logic.ParseOrder("") == null, true);
Eq("array is null", Logic.ParseOrder("[]") == null, true);

// Campaign id
Eq("newest cid", Logic.ParseCampaignId("[{\"cid\":\"old\",\"savedAt\":1},{\"cid\":\"new\",\"savedAt\":5},{\"cid\":\"mid\",\"savedAt\":3}]"), "new");
Eq("cid without savedAt", Logic.ParseCampaignId("[{\"cid\":\"only\"}]"), "only");
Eq("cid skips blanks", Logic.ParseCampaignId("[{\"cid\":\"\",\"savedAt\":9},{\"cid\":\"ok\",\"savedAt\":1}]"), "ok");
Eq("cid malformed", Logic.ParseCampaignId("[{") == null, true);
Eq("cid object root", Logic.ParseCampaignId("{}") == null, true);
Eq("cid real sample", Logic.ParseCampaignId("[{\"id\":\"cmxhgvrr369-auto\",\"kind\":\"auto\",\"cid\":\"cmxhgvrr369\",\"faction\":\"sm\",\"savedAt\":1796901708354}]"), "cmxhgvrr369");

// Random for you each battle
var pool = new List<SchemeInfo> { S("p1", "P1", true), S("u1", "U1", false), S("u2", "U2", false), S("u3", "U3", false) };
var first = Logic.EachBattle(pool, PaintMode.Random, "ord@1", 1);
Eq("each battle deterministic", Logic.EachBattle(pool, PaintMode.Random, "ord@1", 1), first);
Eq("each battle in pool", pool.Any(s => s.Id == first), true);
var mine = Logic.EachBattle(pool, PaintMode.RandomCustom, "ord@1", 1);
Eq("each battle mine excludes presets", mine != "p1" && mine != null, true);
var picks = Enumerable.Range(0, 40).Select(i => Logic.EachBattle(pool, PaintMode.Random, "ord@" + i, 1)).Distinct().Count();
Eq("each battle varies across orders", picks > 1, true);
Eq("each battle empty pool", Logic.EachBattle(new List<SchemeInfo>(), PaintMode.Random, "o", 1) == null, true);
Eq("each battle Default mode", Logic.EachBattle(pool, PaintMode.Default, "o", 1) == null, true);

// Enemy random locked per campaign through the shared store
var store = new PickStore();
var e1 = Picks.Resolve(new ForceSetting(PaintMode.Random, null), pool, null, store, "cmp", 0, Logic.PickKey(Role.Enemy, 2));
Eq("enemy random locked", Picks.Resolve(new ForceSetting(PaintMode.Random, null), pool, null, store, "cmp", 0, Logic.PickKey(Role.Enemy, 2)), e1);
Eq("pick key", Logic.PickKey(Role.Ally, 4), "Ally:4");
Eq("faction names", string.Join(",", Logic.Factions.Select(f => f.Name)), "Space Marines,Orks,Necrons,Adeptus Mechanicus,Imperial Guard");
Eq("faction name lookup", Logic.FactionName(5), "Imperial Guard");
Eq("faction name unknown", Logic.FactionName(9) == null, true);

Console.WriteLine(bad == 0 ? $"OK {n} checks" : $"{bad} of {n} checks FAILED");
return bad == 0 ? 0 : 1;
