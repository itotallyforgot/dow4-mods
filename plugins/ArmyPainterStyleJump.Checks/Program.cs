// Checks for ArmyPainterStyleJump.AdjustMath, ListMath, ImportMath, CopyName and PivotsMath. Run: dotnet run --project dow4/plugins/ArmyPainterStyleJump.Checks
using System;
using ArmyPainterStyleJump;

int n = 0, bad = 0;
void Eq(string name, float got, float want)
{
    n++;
    if (MathF.Abs(got - want) > 1e-5f) { bad++; Console.WriteLine($"FAIL {name}: got {got}, want {want}"); }
}
void Is(string name, bool got, bool want)
{
    n++;
    if (got != want) { bad++; Console.WriteLine($"FAIL {name}: got {got}, want {want}"); }
}
void Num(string name, int got, int want)
{
    n++;
    if (got != want) { bad++; Console.WriteLine($"FAIL {name}: got {got}, want {want}"); }
}
void Text(string name, string got, string want)
{
    n++;
    if (got != want) { bad++; Console.WriteLine($"FAIL {name}: got '{got}', want '{want}'"); }
}

Eq("apply up", AdjustMath.Apply(0.5f, 0.2f, 0, 1, false), 0.7f);
Eq("apply clamps high", AdjustMath.Apply(0.9f, 0.3f, 0, 1, false), 1f);
Eq("apply clamps low", AdjustMath.Apply(0.1f, -0.3f, 0, 1, false), 0f);
Eq("apply back to 0 restores base", AdjustMath.Apply(0.9f, 0f, 0, 1, false), 0.9f);
Eq("apply inverted", AdjustMath.Apply(0.5f, 0.2f, 0, 1, true), 0.3f);
Eq("apply HSL range", AdjustMath.Apply(0f, 0.25f, -1, 1, false), 0.5f);
Eq("display inverted", AdjustMath.Display(0.3f, 0, 1, true), 0.7f);
Eq("display plain", AdjustMath.Display(0.3f, 0, 1, false), 0.3f);
Eq("display HSL", AdjustMath.Display(0f, -1, 1, false), 0.5f);
Eq("mouse centre", AdjustMath.OffsetFromMouse(150, 100, 100), 0f);
Eq("mouse left", AdjustMath.OffsetFromMouse(100, 100, 100), -1f);
Eq("mouse right", AdjustMath.OffsetFromMouse(200, 100, 100), 1f);
Eq("mouse past right", AdjustMath.OffsetFromMouse(260, 100, 100), 1f);
Eq("mouse snaps near centre", AdjustMath.OffsetFromMouse(151, 100, 100), 0f);
Eq("step clamps", AdjustMath.Step(0.95f, 0.1f), 1f);
Eq("step down", AdjustMath.Step(0f, -0.1f), -0.1f);
Is("stale tolerance", AdjustMath.Stale(0.5f, 0.50001f), false);
Is("stale detects change", AdjustMath.Stale(0.5f, 0.6f), true);

// Paint list: fewest parts first, then by name, then in the order found.
var rows = new[] { (65, "Primary", 0), (1, "Scratches", 1), (4, "wax", 2), (4, "Seals", 3), (1, "Eye lenses", 4), (4, "Seals", 5), (0, "Unused", 6) };
Array.Sort(rows, ListMath.Compare);
Text("order", string.Join(",", Array.ConvertAll(rows, r => r.Item3.ToString())), "6,4,1,3,5,2,0");

Num("pages empty", ListMath.Pages(0, 12), 1);
Num("pages exact", ListMath.Pages(24, 12), 2);
Num("pages one over", ListMath.Pages(25, 12), 3);
Num("page stays in range", ListMath.ClampPage(1, 25, 12), 1);
Num("page past the end", ListMath.ClampPage(9, 25, 12), 2);
Num("page before the start", ListMath.ClampPage(-1, 25, 12), 0);
Num("page after the list shrinks to nothing", ListMath.ClampPage(2, 0, 12), 0);
Num("rows on a full page", ListMath.Shown(0, 25, 12), 12);
Num("rows on the last page", ListMath.Shown(2, 25, 12), 1);
Num("rows on an empty list", ListMath.Shown(0, 0, 12), 0);

Num("row under the pointer", ListMath.RowAt(155, 100, 25, 12), 2);
Num("first pixel of the first row", ListMath.RowAt(100, 100, 25, 12), 0);
Num("above the rows", ListMath.RowAt(99, 100, 25, 12), -1);
Num("below the rows shown", ListMath.RowAt(150, 100, 25, 2), -1);

Num("rows that fit", ListMath.RowsThatFit(400, 25), 12);
Num("rows that fit, short", ListMath.RowsThatFit(160, 25), 6);
Num("rows that fit, never fewer than 3", ListMath.RowsThatFit(10, 25), 3);

// Docked: right above the Global Adjust panel when the two would share space, else at the bottom.

float Wide(string s) => s.Length * 10;
Text("fit, short enough", ListMath.Fit("Primary", 70, Wide), "Primary");
Text("fit, cut", ListMath.Fit("Primary metal", 100, Wide), "Primary...");
Text("fit, no space before the dots", ListMath.Fit("Primary metal", 110, Wide), "Primary...");
Text("fit, nothing fits", ListMath.Fit("Primary", 5, Wide), "...");
Text("fit, empty", ListMath.Fit("", 5, Wide), "");

// Style import.
string Rows(System.Collections.Generic.List<int> r) => string.Join(",", r);
Is("look, same", ImportMath.SameLook(new[] { 0.5f, 1f }, "cloth", new[] { 0.5f, 1f }, "cloth"), true);
Is("look, rounding", ImportMath.SameLook(new[] { 0.5f }, null, new[] { 0.502f }, ""), true);
Is("look, one value", ImportMath.SameLook(new[] { 0.5f, 1f }, "", new[] { 0.5f, 0.9f }, ""), false);
Is("look, texture", ImportMath.SameLook(new[] { 0.5f }, "cloth", new[] { 0.5f }, "bone"), false);
Is("look, not a number", ImportMath.SameLook(new[] { float.NaN }, "", new[] { 0.5f }, ""), false);

Text("state new", ImportMath.Describe(ImportMath.State(false, false)), "not in this scheme");
Text("state same", ImportMath.Describe(ImportMath.State(true, true)), "already here");
Text("state differs", ImportMath.Describe(ImportMath.State(true, false)), "already here, differs");
Is("new is ticked", ImportMath.TickedAtFirst(StyleState.New), true);
Is("same is not ticked", ImportMath.TickedAtFirst(StyleState.Same), false);
Is("differs is not ticked", ImportMath.TickedAtFirst(StyleState.Differs), false);

Is("source, other scheme", ImportMath.CanBeSource(false, "b", "a", 3), true);
Is("source, the edited scheme", ImportMath.CanBeSource(true, "a", "a", 3), false);
Is("source, the saved original of the edited copy", ImportMath.CanBeSource(false, "a", "a", 3), false);
Is("source, no custom styles", ImportMath.CanBeSource(false, "b", "a", 0), false);
Is("source, new unsaved scheme without an id", ImportMath.CanBeSource(false, "b", null, 1), true);
var sources = new[] { (false, "Orks", "Waaagh", 0), (true, "Space Marines", "fists", 1), (false, "Necrons", "Zeta", 2), (true, "Space Marines", "Aurora", 3), (false, "Necrons", "Alpha", 4), (true, "Space Marines", "Fists", 5) };
Array.Sort(sources, ImportMath.CompareSources);
Text("source order", string.Join(",", Array.ConvertAll(sources, s => s.Item4.ToString())), "3,1,5,4,2,0");
Num("turn forward wraps", ImportMath.Turn(2, 1, 3), 0);
Num("turn back wraps", ImportMath.Turn(0, -1, 3), 2);
Num("turn, no sources", ImportMath.Turn(0, 1, 0), 0);

var states = new[] { StyleState.New, StyleState.Same, StyleState.Differs, StyleState.New, StyleState.New };
var plan = ImportMath.Plan(states, i => true, 10);
Text("plan adds", Rows(plan.add), "0,3,4"); Text("plan updates", Rows(plan.update), "2"); Num("plan fits", plan.over, 0);
plan = ImportMath.Plan(states, ImportMathTicked, 10);
Text("plan, first ticks add", Rows(plan.add), "0,3,4"); Text("plan, first ticks update nothing", Rows(plan.update), "");
plan = ImportMath.Plan(states, i => true, 126);
Text("plan stops at 128", Rows(plan.add), "0,3"); Num("plan counts the rest", plan.over, 1); Text("plan still updates when full", Rows(plan.update), "2");
plan = ImportMath.Plan(states, i => true, 128);
Text("plan on a full scheme", Rows(plan.add), ""); Num("plan on a full scheme, over", plan.over, 3);
Num("plan on an overfull scheme, over", ImportMath.Plan(states, i => true, 140).over, 3);
Text("second import adds nothing", Rows(ImportMath.Plan(new[] { StyleState.Same, StyleState.Same }, i => true, 12).add), "");
bool ImportMathTicked(int i) => ImportMath.TickedAtFirst(states[i]);

Text("an id listed twice", Rows(ImportMath.FirstOfEach(new[] { "a", "b", "a", "", null, "c" })), "0,1,5");
Text("unused", Rows(ImportMath.Unused(new[] { "a", "b", "c", null }, new System.Collections.Generic.HashSet<string> { "b" })), "0,2");
Text("unused, all in use", Rows(ImportMath.Unused(new[] { "a" }, new System.Collections.Generic.HashSet<string> { "a", "z" })), "");

Is("undo", ImportMath.CanUndo(true, true, true, true), true);
Is("undo, editing ended", ImportMath.CanUndo(false, true, true, true), false);
Is("undo, other scheme", ImportMath.CanUndo(true, false, true, true), false);
Is("undo, other unit", ImportMath.CanUndo(true, true, false, true), false);
Is("undo, styles gone", ImportMath.CanUndo(true, true, true, false), false);

Text("button, one", ImportMath.AddLabel(1, 0, false), "Add 1 style");
Text("button, both", ImportMath.AddLabel(3, 2, false), "Add 3, update 2");
Text("button, update", ImportMath.AddLabel(0, 2, false), "Update 2 styles");
Text("button, colours", ImportMath.AddLabel(2, 0, true), "Add 2 styles + colours");
Text("button, only colours", ImportMath.AddLabel(0, 0, true), "Bring main colours");
Text("button, nothing", ImportMath.AddLabel(0, 0, false), "Nothing ticked");
Text("report", ImportMath.Report(2, 1, 0, 3), "Added 2 styles. Updated 1 style. 3 did not fit (a scheme holds 128)");
Text("report, nothing", ImportMath.Report(0, 0, 0, 0), "Nothing to bring over");
Text("faction", ImportMath.FactionName("SpaceMarine"), "Space Marines");
Text("faction, unknown", ImportMath.FactionName("Tyranid"), "Tyranid");

// CopyName: the duplicate's name and where it is offered
Text("copy name", CopyName.Next("Ultramarines", new string[0]), "Ultramarines copy");
Text("copy name, taken", CopyName.Next("Ultramarines", new[] { "Ultramarines copy" }), "Ultramarines copy 2");
Text("copy name, any case", CopyName.Next("Ultramarines", new[] { "ultramarines COPY", "Ultramarines copy 2" }), "Ultramarines copy 3");
Text("copy of a copy", CopyName.Next("Ultramarines copy", new[] { "Ultramarines copy" }), "Ultramarines copy 2");
Text("copy of copy 4", CopyName.Next("Ultramarines copy 4", new[] { "Ultramarines copy", "Ultramarines copy 4" }), "Ultramarines copy 2");
Text("copy base keeps a number that is part of the name", CopyName.Base("Squad 7"), "Squad 7");
Text("copy base, copy 1 is not a suffix", CopyName.Base("Ultramarines copy 1"), "Ultramarines copy 1");
Text("copy base, word inside", CopyName.Base("Copycat Legion"), "Copycat Legion");
Text("copy name trims spaces", CopyName.Next("  Ravens  ", null), "Ravens copy");
Text("copy name, empty", CopyName.Next("", null), "Scheme copy");
var longName = "Fourth Company Battle Brothers Red"; // 34 characters, over the 32 cap
Is("copy name keeps a long name's length", CopyName.Next(longName, null).Length == longName.Length, true);
Is("copy name of a long name ends in copy", CopyName.Next(longName, null).EndsWith(" copy"), true);
var name30 = new string('a', 30);
Is("copy name fits 32", CopyName.Next(name30, null).Length <= 32 && CopyName.Next(name30, null).EndsWith(" copy"), true);
Is("copy name fits 32 with a number", CopyName.Next(name30, new[] { CopyName.Next(name30, null) }).Length <= 32, true);
Is("copy name, numbered copies never repeat", CopyName.Next(name30, new[] { CopyName.Next(name30, null), CopyName.Next(name30, new[] { CopyName.Next(name30, null) }) }) != CopyName.Next(name30, new[] { CopyName.Next(name30, null) }), true);
Is("offered on an own scheme in Base", CopyName.Offered(false, 0, false, true), true);
Is("offered on an own scheme in Advanced", CopyName.Offered(false, 1, false, true), true);
Is("not offered while editing", !CopyName.Offered(true, 1, false, true), true);
Is("not offered on an official scheme", !CopyName.Offered(false, 0, true, true), true);
Is("not offered where the game hides Edit", !CopyName.Offered(false, 0, false, false), true);
Is("not offered in Studio", !CopyName.Offered(false, 2, false, true), true);

// 1.4.0: colour text
Text("hex black", ColourText.Hex(0, 0, 0), "#000000");
Text("hex rounds", ColourText.Hex(0.0549f, 0.0549f, 0.0627f), "#0E0E10");
Text("hex clamps", ColourText.Hex(1.2f, -0.1f, float.NaN), "#FF0000");
Text("name black", ColourText.Name(0.05f, 0.05f, 0.06f), "black");
Text("name white", ColourText.Name(0.97f, 0.97f, 0.96f), "white");
Text("name grey", ColourText.Name(0.5f, 0.5f, 0.52f), "grey");
Text("name dark red", ColourText.Name(0.45f, 0.05f, 0.05f), "dark red");
Text("name red", ColourText.Name(0.8f, 0.1f, 0.1f), "red");
Text("name blue", ColourText.Name(0.1f, 0.25f, 0.8f), "blue");
Text("name green", ColourText.Name(0.2f, 0.6f, 0.2f), "green");
Text("name bone", ColourText.Name(0.86f, 0.8f, 0.64f), "bone");
Text("name brown", ColourText.Name(0.42f, 0.25f, 0.1f), "brown");
Text("name yellow", ColourText.Name(0.95f, 0.85f, 0.1f), "yellow");
Text("name purple", ColourText.Name(0.4f, 0.1f, 0.6f), "purple");

// 1.4.0: checkpoint slots
var cps = new CheckpointSlots<string>();
Num("slots start empty", cps.Count, 0);
Num("first kept goes in slot 1", cps.Keep("a", 1), 0);
Num("second kept goes in slot 2", cps.Keep("b", 2), 1);
Num("third kept goes in slot 3", cps.Keep("c", 3), 2);
Is("three kept is full", cps.Full, true);
Num("a fourth replaces the oldest", cps.Keep("d", 4), 0);
Text("the oldest is gone", string.Join(",", cps.All().ConvertAll(e => e.Value)), "d,b,c");
cps.KeepAuto("x", "before import", 5); cps.KeepAuto("y", "before Set colour", 6); cps.KeepAuto("z", "before restore", 7); cps.KeepAuto("w", "before Global Adjust", 8);
Num("three automatic at most", cps.All().FindAll(e => e.Auto).Count, CheckpointSlots<string>.AutoSlots);
Text("automatic ones never replace yours, newest first", string.Join(",", cps.All().ConvertAll(e => e.Value)), "d,b,c,w,z,y");
Text("an automatic one says what it came before", cps.All()[3].Label, "before Global Adjust");
Text("yours are numbered", cps.All()[0].Label, "Checkpoint 1");
cps.Clear();
Num("clear drops all", cps.Count, 0);
Num("after clear slot 1 again", cps.Keep("e", 9), 0);

// 1.4.0: where things dock. Game panels as fractions of the screen, from the 2560x1440 painter.
const float partyBottom = 0.37f, codeTop = 0.86f, topRowsBottom = 0.16f;
foreach (var (sw, sh) in new[] { (1280f, 720f), (1920f, 1080f), (2560f, 1440f) })
{
    string at = $"{sw}x{sh}";
    float size = 13, row = MathF.Ceiling(size * 1.8f), b = row - 4, listW = size * 32, toolW = size * 30;
    var (px, py) = DockMath.Pivots(sw, sh, 90, 0, 0);
    Is($"{at}: Pivots button under the party box", py > sh * partyBottom, true);
    Is($"{at}: Pivots button above the list band", py + b < sh * DockMath.BandTop, true);
    Is($"{at}: Pivots button on screen", px >= 0 && px + 90 <= sw, true);
    Is($"{at}: band ends above the scheme code button", sh * DockMath.BandBottom < sh * codeTop, true);
    float listX = DockMath.RightX(sw, listW);
    var (tx, ty) = DockMath.Tool(sw, sh, toolW, 600, true, listX, 9, 0, 0);
    Is($"{at}: tool left of the list", tx + toolW <= listX, true);
    Is($"{at}: tool on screen", tx >= 0, true);
    Is($"{at}: tool ends on the band's bottom", MathF.Abs(ty + 600 - MathF.Floor(sh * DockMath.BandBottom)) <= 1 || ty == MathF.Floor(sh * DockMath.ToolTopMin), true);
    Is($"{at}: tool clears the top rows", ty > sh * topRowsBottom, true);
}
var (tx1, _) = DockMath.Tool(1920, 1080, 400, 300, false, 0, 9, 0, 0);
Eq("tool at the right edge with no list", tx1, DockMath.RightX(1920, 400));
var (tx2, ty2) = DockMath.Tool(1920, 1080, 400, 300, true, 1200, 9, 50, 60);
Is("configured tool place wins", tx2 == 50 && ty2 == 60, true);
var (_, ty3) = DockMath.Tool(1280, 720, 400, 700, false, 0, 9, 0, 0);
Eq("a tall tool stops at the top limit", ty3, MathF.Floor(720 * DockMath.ToolTopMin));
var (bx, by) = DockMath.Pivots(1920, 1080, 90, 30, 40);
Is("configured Pivots place wins", bx == 30 && by == 40, true);
Num("new setting wins", DockMath.Place(120, 80), 120);
Num("old setting read while the new one is 0", DockMath.Place(0, 80), 80);
Num("both 0 docks", DockMath.Place(0, 0), 0);

// 1.4.0: keyboard focus
Num("focus starts at the first", FocusMath.Move(-1, 1, 5), 0);
Num("focus back from nothing starts at the last", FocusMath.Move(-1, -1, 5), 4);
Num("focus moves", FocusMath.Move(1, 1, 5), 2);
Num("focus wraps forward", FocusMath.Move(4, 1, 5), 0);
Num("focus wraps back", FocusMath.Move(0, -1, 5), 4);
Num("focus with nothing to focus", FocusMath.Move(0, 1, 0), -1);
Num("focus past a shrunk list restarts", FocusMath.Move(9, 1, 3), 0);

Console.WriteLine(bad == 0 ? $"all {n} checks passed" : $"{bad} of {n} checks failed");
return bad == 0 ? 0 : 1;
