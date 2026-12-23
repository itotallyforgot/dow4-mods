// Checks for AutoEconomy.Spots. Run: dotnet run --project dow4/plugins/AutoEconomy.Checks
using System;
using System.Collections.Generic;
using System.Linq;
using AutoEconomy;

int n = 0, bad = 0;
void Is(string name, bool ok, string got = "") { n++; if (!ok) { bad++; Console.WriteLine($"FAIL {name} {got}"); } }
void Near(string name, float got, float want, float tol) => Is(name, MathF.Abs(got - want) <= tol, $"got {got}, want {want}");
var none = new List<Disc>();
var hq = new List<Disc> { new(0, 0, 60) };
const float R = 46;

// New area. The two HQ figures are the published ones for this build (dow4tactics.wiki): 55.7% at 58, 17.6% at 30.
Near("free field", Spots.NewArea(0, 0, R, none), 1f, 0f);
Near("fully covered", Spots.NewArea(0, 0, R, hq), 0f, 0f);
Near("rim of the HQ", Spots.NewArea(58, 0, R, hq), 0.557f, 0.02f);
Near("inside the base", Spots.NewArea(30, 0, R, hq), 0.176f, 0.02f);

// Candidates
var c = Spots.Candidates(hq, none, none, R, 0.1f, 15, 10);
Is("finds ten spots", c.Count == 10, c.Count.ToString());
Is("best first", c.Zip(c.Skip(1)).All(p => p.First.NewArea >= p.Second.NewArea));
Is("all on the Matrix", c.All(s => hq[0].Contains(s.X, s.Y)));
Is("best is on the rim", MathF.Sqrt(Spots.Dist2(c[0].X, c[0].Y, 0, 0)) > 55);
Is("spaced apart", c.All(a => c.All(b => a.Equals(b) || Spots.Dist2(a.X, a.Y, b.X, b.Y) >= 15 * 15)));
Is("no Matrix, no spots", Spots.Candidates(none, none, none, R, 0.1f, 15, 10).Count == 0);
var east = new List<Disc> { new(80, 0, 70) };
Is("stays out of avoided discs", Spots.Candidates(hq, none, east, R, 0.1f, 15, 10).All(s => !east[0].Contains(s.X, s.Y)));
Is("covered ground gives nothing", Spots.Candidates(hq, new List<Disc> { new(0, 0, 300) }, none, R, 0.1f, 15, 10).Count == 0);
var one = new List<Disc> { new(58, 0, R) };
Is("moves away from one being built", Spots.Candidates(hq, one, none, R, 0.1f, 15, 1)[0].X < 0);
Is("never on one being built", Spots.Candidates(hq, one, none, R, 0.1f, 15, 10).All(s => hq[0].Contains(s.X, s.Y)));

// Convergence.cs asks for 48 spots at 12 apart: every direction around one circle must be in there.
var wide = Spots.Candidates(hq, none, none, R, 0.3f, 12, 48, (0, 0));
var angles = wide.Select(s => MathF.Atan2(s.Y, s.X)).OrderBy(a => a).ToList();
Is("no direction is skipped", angles.Count > 0 && angles.Zip(angles.Skip(1).Append(angles[0] + 2 * MathF.PI)).All(p => p.Second - p.First < 0.4f));
Is("the 30% floor holds", wide.All(s => s.NewArea >= 0.3f));
var two = new List<Disc> { new(0, 0, 60), new(200, 0, 60) };
Is("near home comes first", Spots.Candidates(two, none, none, R, 0.3f, 12, 48, (0, 0))[0].X < 100);

// Score
Near("home counts full", Spots.Score(4, 0), 4, 1e-5f);
Near("one reach counts half", Spots.Score(4, 150), 2, 1e-5f);
Is("near beats far at equal income", Spots.Score(3, 60) > Spots.Score(3, 120));
Is("rich far beats poor near", Spots.Score(4, 120) > Spots.Score(1.5f, 30));

// Income cap. 2.6 to 3.0 is what one battle's log gave before the cap (1.6 for 60%, 1.1 for 37%).
Is("normal spread is not the cap", !Spots.Capped(2.6f, 3.0f));
Is("a low rate is the cap", Spots.Capped(0.4f, 3.0f));
Is("nothing is the cap", Spots.Capped(0f, 3.0f));

// Expected income next to a Convergence still being built
Near("nothing coming keeps the preview", Spots.Expected(3, 58, 0, R, hq, none), 3, 0);
Near("same spot twice is worth nothing", Spots.Expected(3, 58, 0, R, hq, one), 0, 0.01f);
Is("beside one is worth less", Spots.Expected(3, 50, 29, R, hq, one) is > 0.2f and < 2.4f, Spots.Expected(3, 50, 29, R, hq, one).ToString());
Near("far side is unaffected", Spots.Expected(3, -58, 0, R, hq, one), 3, 0.01f);

Console.WriteLine(bad == 0 ? $"{n} checks passed" : $"{bad} of {n} checks FAILED");
return bad == 0 ? 0 : 1;
