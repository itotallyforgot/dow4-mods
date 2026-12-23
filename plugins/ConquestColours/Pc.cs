// Every Planetary Conquest member this plugin touches, resolved by reflection once at start; there is
// no compile-time reference to DoW4.Conquest.dll. If anything is missing or has a different type the
// plugin patches nothing (Boot.Start). Calls go through compiled delegates, so per-frame drawing and
// per-call lookups neither box arguments nor allocate argument arrays. Forces (PC's Army enum) are ints.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using HarmonyLib;
using KingArt.UI.ViewModels;
using TMPro;
using UnityEngine;

namespace ConquestColours;

internal static class Pc
{
    // Patch targets (all large methods; the tiny ones that may be inlined are only called, never patched).
    internal static MethodInfo Colours, StackScheme, OnStarting;
    internal static MethodInfo NamesPaintM;               // Names.Paint(Army)
    internal static MethodInfo NamesSchemes;              // Names.SchemesOf(Army): (identifier, shown name) list, optional
    internal static MethodInfo ForcePaints;               // Screens.DrawForcePaints(rx, ry, lw, bottom): Settings > Army > Paint, optional
    static FieldInfo namesPaints;                         // Names.Paints: Dictionary<Army, ConfigEntry<string>>, optional
    static FieldInfo factions4;                           // Names.Factions4: the Your paint rows above "Rivals in this campaign", optional
    static FieldInfo campaignPaints;                      // Campaign.Paints: Dictionary<Army, string>, PC's own rival paint, optional
    static FieldInfo allyPaint;                           // Tuning.AllyPaint: 0 the game's choice, 1 your paint, optional

    // Campaign state (Campaign and PendingBattle passed as object).
    internal static Func<object> Current;                 // Store.Current getter
    internal static Func<object, string> SaveId;          // Campaign.SaveId
    internal static Func<object, int> Player, Seed, Turn; // Campaign.Player, Campaign.Seed, Campaign.Turn
    internal static Func<object, object> Battle;          // Campaign.Battle
    internal static Func<object, bool> Armed;             // PendingBattle.Armed
    internal static Func<object, string> Land;            // PendingBattle.Land
    internal static Func<object, int> Enemy;              // PendingBattle.Enemy
    internal static Func<object, int> ThirdParty;         // Rules.Skirmish(c).ThirdParty
    internal static Func<object, Array> Seats;            // Rules.Seats(c)
    internal static Func<Array> Available;                // Factions.Available()
    internal static Func<int, string> GameName;           // Rules.GameName(Army)
    internal static Func<int, string> NamesPaint;         // Names.Paint(Army): the player's Your paint choice, or null
    internal static Func<string, string> T;               // Loc.T
    internal static Func<object, int> Scope;              // Deploy.Scope(c) as int (FightKind)
    internal static int ScopeNotOurs;
    internal static Func<object, int> FigureArmy;         // Figures.Figure.Army
    internal static Func<object, bool> FigureMine;        // Figures.Figure.Mine
    internal static Action ClearFigures;                  // Figures.Clear: drops cached figures and stack schemes
    internal static Action Redraw;                        // Screens.Redraw
    static FieldInfo lobby;                               // Skirmish._lobby
    static Type armyType;
    static readonly Dictionary<int, string> ArmyNames = new();

    // Gfx widgets (PC's own uGUI immediate-mode layer) and colours.
    internal static Action<float, float, float, float> Panel;
    internal static Action<float, float, float, float, string, float, Color, bool, TextAlignmentOptions, bool, bool> Label;
    internal static Func<float, float, float, float, string, bool, int, float, bool> Button;
    internal static int LookNormal, LookGold;
    internal static Color Text0, Dim, Gold, Parchment;
    static FieldInfo[] colourFields;
    static bool coloursRead;

    internal static ScenarioSetupViewModel LobbyNow() => lobby.GetValue(null) as ScenarioSetupViewModel;

    internal static string ArmyName(int army)
    {
        if (!ArmyNames.TryGetValue(army, out var name))
            ArmyNames[army] = name = Enum.GetName(armyType, Enum.ToObject(armyType, army)) ?? army.ToString();
        return name;
    }

    internal static object BattleOf(object campaign) => campaign == null ? null : Battle(campaign);

    // The Army values this build relies on (PC Army.cs); any drift fails closed.
    static readonly (string Name, int Value)[] Armies =
    {
        ("None", 0), ("SpaceMarines", 1), ("Orks", 2), ("Necrons", 3), ("Mechanicus", 4),
        ("SpaceMarines2", 11), ("Orks2", 12), ("Necrons2", 13), ("Mechanicus2", 14),
    };

    // Null when everything resolved, else the list of what is missing.
    internal static string Resolve()
    {
        var missing = new List<string>();
        var asm = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "DoW4.Conquest");
        if (asm == null) return "assembly DoW4.Conquest";
        Type Ty(string name)
        {
            var t = asm.GetType(name, false);
            if (t == null) missing.Add(name);
            return t;
        }
        MethodInfo M(Type t, string name, params Type[] args)
        {
            if (t == null || args.Any(a => a == null)) return null;
            var m = AccessTools.Method(t, name, args);
            if (m == null || !m.IsStatic) { missing.Add($"{t.Name}.{name}"); return null; }
            return m;
        }
        FieldInfo F(Type t, string name, Type type, bool isStatic = false)
        {
            if (t == null) return null;
            var f = AccessTools.Field(t, name);
            if (f == null || f.IsStatic != isStatic || (type != null && f.FieldType != type)) { missing.Add($"{t.Name}.{name}"); return null; }
            return f;
        }

        armyType = Ty("DoW4.Conquest.Army");
        var campaign = Ty("DoW4.Conquest.Campaign");
        var pending = Ty("DoW4.Conquest.PendingBattle");
        var setup = Ty("DoW4.Conquest.Setup");
        var rules = Ty("DoW4.Conquest.Rules");
        var factions = Ty("DoW4.Conquest.Factions");
        var loc = Ty("DoW4.Conquest.Loc");
        var names = Ty("DoW4.Conquest.Names");
        var figures = Ty("DoW4.Conquest.Figures");
        var figure = Ty("DoW4.Conquest.Figures+Figure");
        var skirmish = Ty("DoW4.Conquest.Skirmish");
        var store = Ty("DoW4.Conquest.Store");
        var screens = Ty("DoW4.Conquest.Screens");
        var deploy = Ty("DoW4.Conquest.Deploy");
        var gfx = Ty("DoW4.Conquest.Gfx");
        var look = Ty("DoW4.Conquest.Gfx+Look");
        var fightKind = Ty("DoW4.Conquest.FightKind");
        if (armyType != null)
            foreach (var (name, value) in Armies)
                if (!Enum.IsDefined(armyType, name) || Convert.ToInt32(Enum.Parse(armyType, name)) != value) missing.Add($"Army.{name}={value}");
        if (look != null && (!Enum.IsDefined(look, "Normal") || !Enum.IsDefined(look, "Gold"))) missing.Add("Gfx.Look values");
        if (fightKind != null && !Enum.IsDefined(fightKind, "NotOurs")) missing.Add("FightKind.NotOurs");

        Colours = M(figures, "Colours", figure);
        StackScheme = M(figures, "StackScheme", armyType, typeof(bool), typeof(string));
        OnStarting = M(skirmish, "OnStarting");
        var paint = M(names, "Paint", armyType);
        NamesPaintM = paint;
        // Optional: each one only switches off the feature that needs it (Boot.Start logs which).
        ForcePaints = screens == null ? null : AccessTools.Method(screens, "DrawForcePaints", new[] { typeof(float), typeof(float), typeof(float), typeof(float) });
        if (ForcePaints != null && (!ForcePaints.IsStatic || ForcePaints.ReturnType != typeof(void))) ForcePaints = null;
        NamesSchemes = names == null || armyType == null ? null : AccessTools.Method(names, "SchemesOf", new[] { armyType });
        if (NamesSchemes != null && (!NamesSchemes.IsStatic || NamesSchemes.ReturnType != typeof(List<(string, string)>))) NamesSchemes = null;
        namesPaints = Optional(names, "Paints", true, f => typeof(System.Collections.IDictionary).IsAssignableFrom(f.FieldType));
        factions4 = Optional(names, "Factions4", true, f => armyType != null && f.FieldType == armyType.MakeArrayType());
        campaignPaints = Optional(campaign, "Paints", false, f => typeof(System.Collections.IDictionary).IsAssignableFrom(f.FieldType));
        allyPaint = Optional(asm.GetType("DoW4.Conquest.Tuning", false), "AllyPaint", true, f => f.FieldType == typeof(int));
        var clear = M(figures, "Clear");
        var redraw = M(screens, "Redraw");
        var scope = M(deploy, "Scope", campaign);
        var skirmishSetup = M(rules, "Skirmish", campaign);
        var seats = M(rules, "Seats", campaign);
        var gameName = M(rules, "GameName", armyType);
        var available = M(factions, "Available");
        var t = M(loc, "T", typeof(string));
        MethodInfo current = null;
        if (store != null)
        {
            current = AccessTools.PropertyGetter(store, "Current");
            if (current == null || !current.IsStatic || current.ReturnType != campaign) { missing.Add("Store.Current"); current = null; }
        }
        var saveId = F(campaign, "SaveId", typeof(string));
        var player = F(campaign, "Player", armyType);
        var seed = F(campaign, "Seed", typeof(int));
        var turn = F(campaign, "Turn", typeof(int));
        var battle = F(campaign, "Battle", pending);
        var armed = F(pending, "Armed", typeof(bool));
        var land = F(pending, "Land", typeof(string));
        var enemy = F(pending, "Enemy", armyType);
        var third = F(setup, "ThirdParty", armyType);
        var figArmy = F(figure, "Army", armyType);
        var figMine = F(figure, "Mine", typeof(bool));
        lobby = F(skirmish, "_lobby", typeof(ScenarioSetupViewModel), isStatic: true);
        if (skirmishSetup != null && skirmishSetup.ReturnType != setup) missing.Add("Rules.Skirmish return type");

        MethodInfo panel = null, label = null, button = null;
        if (gfx != null)
        {
            panel = M(gfx, "Panel", typeof(float), typeof(float), typeof(float), typeof(float));
            label = M(gfx, "Label", typeof(float), typeof(float), typeof(float), typeof(float), typeof(string), typeof(float),
                typeof(Color?), typeof(bool), typeof(TextAlignmentOptions), typeof(bool), typeof(bool));
            button = M(gfx, "Button", typeof(float), typeof(float), typeof(float), typeof(float), typeof(string), typeof(bool), look, typeof(float));
        }
        // Read on first draw, not here: reading them runs Gfx's static constructor (Unity colours).
        colourFields = new[] { "Text0", "Dim", "Gold", "Parchment" }.Select(n => F(gfx, n, typeof(Color), isStatic: true)).ToArray();
        if (missing.Count > 0) return string.Join(", ", missing.Distinct());

        try
        {
            Current = Bind<Func<object>>(current);
            SaveId = Get<string>(saveId);
            Player = Get<int>(player);
            Seed = Get<int>(seed);
            Turn = Get<int>(turn);
            Battle = Get<object>(battle);
            Armed = Get<bool>(armed);
            Land = Get<string>(land);
            Enemy = Get<int>(enemy);
            FigureArmy = Get<int>(figArmy);
            FigureMine = Get<bool>(figMine);
            var c = Expression.Parameter(typeof(object));
            ThirdParty = Expression.Lambda<Func<object, int>>(
                Expression.Convert(Expression.Field(Expression.Call(skirmishSetup, Expression.Convert(c, campaign)), third), typeof(int)), c).Compile();
            Seats = Bind<Func<object, Array>>(seats);
            Available = Bind<Func<Array>>(available);
            GameName = Bind<Func<int, string>>(gameName);
            NamesPaint = Bind<Func<int, string>>(paint);
            T = Bind<Func<string, string>>(t);
            Scope = Bind<Func<object, int>>(scope);
            ScopeNotOurs = Convert.ToInt32(Enum.Parse(fightKind, "NotOurs"));
            ClearFigures = Bind<Action>(clear);
            Redraw = Bind<Action>(redraw);
            Panel = Bind<Action<float, float, float, float>>(panel);
            Label = Bind<Action<float, float, float, float, string, float, Color, bool, TextAlignmentOptions, bool, bool>>(label);
            Button = Bind<Func<float, float, float, float, string, bool, int, float, bool>>(button);
            LookNormal = Convert.ToInt32(Enum.Parse(look, "Normal"));
            LookGold = Convert.ToInt32(Enum.Parse(look, "Gold"));
            // Exercise the compiled access to internal members now, not on the first map draw.
            var now = Current();
            if (now != null) { SaveId(now); Player(now); BattleOf(now); }
            GameName(1);
        }
        catch (Exception e)
        {
            return $"members with unexpected types ({e.GetType().Name}: {e.Message})";
        }
        return null;
    }

    internal static bool HasPaintEntries => namesPaints != null;
    internal static bool HasCampaignPaints => campaignPaints != null;
    internal static bool HasAllyPaint => allyPaint != null;

    // Planetary Conquest's Your paint setting for an army (null if not bound yet).
    internal static BepInEx.Configuration.ConfigEntry<string> PaintEntry(int army)
    {
        var dict = namesPaints?.GetValue(null) as System.Collections.IDictionary;
        object key = Enum.ToObject(armyType, army);
        return dict != null && dict.Contains(key) ? dict[key] as BepInEx.Configuration.ConfigEntry<string> : null;
    }

    // Number of Your paint rows Planetary Conquest draws above its "Rivals in this campaign" header.
    internal static int YourPaintRows() => (factions4?.GetValue(null) as Array)?.Length ?? 4;

    // Planetary Conquest 0.22's own paint for a rival force in this campaign (New Campaign > Rivals, or
    // Settings > Army > Paint), or null for its faction colours.
    internal static string CampaignPaint(object c, int army)
    {
        if (c == null || campaignPaints == null) return null;
        var dict = campaignPaints.GetValue(c) as System.Collections.IDictionary;
        object key = Enum.ToObject(armyType, army);
        return dict != null && dict.Contains(key) ? dict[key] as string : null;
    }

    // Planetary Conquest's "Your allies' paint" setting is on "Your paint".
    internal static bool AlliesWearYourPaint() => allyPaint != null && (int)allyPaint.GetValue(null) == 1;

    // An optional field: null (and nothing added to the missing list) when absent or of another shape.
    static FieldInfo Optional(Type t, string name, bool isStatic, Func<FieldInfo, bool> shape)
    {
        if (t == null) return null;
        var f = AccessTools.Field(t, name);
        return f != null && f.IsStatic == isStatic && shape(f) ? f : null;
    }

    // Planetary Conquest's own text colours, read the first time our rows are drawn.
    internal static void ReadColours()
    {
        if (coloursRead) return;
        Text0 = (Color)colourFields[0].GetValue(null);
        Dim = (Color)colourFields[1].GetValue(null);
        Gold = (Color)colourFields[2].GetValue(null);
        Parchment = (Color)colourFields[3].GetValue(null);
        coloursRead = true;
    }

    // Compiles a delegate over a static method; argument and return types that differ (object to
    // Campaign, int to an enum, Color to Color?, enum to int) are converted inside the compiled body.
    static TDelegate Bind<TDelegate>(MethodInfo m) where TDelegate : Delegate
    {
        var invoke = typeof(TDelegate).GetMethod("Invoke");
        var dps = invoke.GetParameters().Select(p => Expression.Parameter(p.ParameterType)).ToArray();
        var mps = m.GetParameters();
        if (mps.Length != dps.Length) throw new ArgumentException($"{m.Name}: {mps.Length} parameters, delegate has {dps.Length}");
        var args = mps.Select((p, i) => dps[i].Type == p.ParameterType ? (Expression)dps[i] : Expression.Convert(dps[i], p.ParameterType));
        Expression body = Expression.Call(m, args);
        if (invoke.ReturnType != typeof(void) && body.Type != invoke.ReturnType) body = Expression.Convert(body, invoke.ReturnType);
        return Expression.Lambda<TDelegate>(body, dps).Compile();
    }

    // Instance field reader over object.
    static Func<object, TOut> Get<TOut>(FieldInfo f)
    {
        var p = Expression.Parameter(typeof(object));
        Expression body = Expression.Field(Expression.Convert(p, f.DeclaringType), f);
        if (body.Type != typeof(TOut)) body = Expression.Convert(body, typeof(TOut));
        return Expression.Lambda<Func<object, TOut>>(body, p).Compile();
    }
}
