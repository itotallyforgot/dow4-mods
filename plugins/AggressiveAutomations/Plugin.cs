// Aggressive Automations for Dawn of War IV: one place to automate what you would otherwise click over and
// over (income buildings, Necron Convergences, autocast, reinforcement, unit upgrades, research), paid from
// one shared bank: a global reserve no job goes under, and a higher one per job if wanted. Single player only.
// Design: dow4/docs/superpowers/specs/2026-12-13-aggressive-automations-design.md
// Evidence for the game calls: dow4/docs/adr/0019-aggressive-automations.md and 0001.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using Dow4Shared;
using HarmonyLib;
using KingArt.BattleLib.Abilities;
using KingArt.BattleLib.Resources;

namespace AggressiveAutomations;

[BepInPlugin(Guid, "Aggressive Automations", Version)]
public class Plugin : BasePlugin
{
    public const string Guid = "dow4.aggressiveautomations";
    public const string Version = "0.7.0";

    internal static ManualLogSource L;

    // Runtime on/off: seeded from Enabled and flipped by the key or the panel's key button; only Enabled is saved.
    internal static volatile bool On;

    internal static ConfigEntry<bool> Enabled, IntoSaves;
    internal static ConfigEntry<string> InBattle, SpendFirst, Toggle, StripKey, AutoCastKey, ReinforceKey, ReserveStarts;
    internal static readonly Dictionary<AbilityType, ConfigEntry<bool>> Kinds = new(); // which abilities Auto-cast covers
    internal static ConfigEntry<int> KeepRequisition, KeepPower, KeepDominion;
    internal static readonly Dictionary<(Keeper Job, ResourceType Resource), ConfigEntry<int>> Own = new(); // reserves of single jobs
    internal static ConfigEntry<float> LeastGain;
    internal static ConfigEntry<bool> BuildOnPoints, UpgradeTiers, Generators, Convergences;
    internal static ConfigEntry<int> MostConvergences, LeastGround, EnemyDistance;
    internal static ConfigEntry<bool> AutoCast, Reinforce, UnitUpgrades, SquadSizes, TakeFree, Glow, RepeatResearch, Remember, Forget;
    internal static ConfigEntry<string> ResearchOrder;
    internal static ConfigEntry<int> StripFromTop;
    internal const string Flexible = "Flexible", Strict = "Strict";
    internal static readonly string[] OrderChoices = { Flexible, Strict };
    internal static ConfigEntry<int> Interval, OpeningConvergences, HalfRate;
    internal static ConfigEntry<string> IncludePatterns, ExcludePatterns, ExcludeAbilities;
    internal static ConfigEntry<bool> ProbeOnly, Verbose;

    internal const string EconomyFirst = "Economy first", ArmyFirst = "Army first", TakeTurns = "Take turns";
    internal const string RightAway = "Right away", AfterOpening = "After the opening";
    internal static readonly string[] SpendChoices = { EconomyFirst, ArmyFirst, TakeTurns };
    internal static readonly string[] StartChoices = { RightAway, AfterOpening };

    internal static readonly (Keeper Job, string Key, string Name)[] OwnJobs =
        { (Keeper.Economy, "Economy", "Economy"), (Keeper.Convergences, "Convergences", "Convergences"), (Keeper.Reinforce, "Reinforce", "Auto-reinforce"), (Keeper.Upgrades, "UnitUpgrades", "Upgrades"), (Keeper.Research, "Research", "Research") };

    internal static SpendOrder Order => SpendFirst.Value == ArmyFirst ? SpendOrder.ArmyFirst
        : SpendFirst.Value == TakeTurns ? SpendOrder.TakeTurns : SpendOrder.EconomyFirst;

    public override void Load()
    {
        L = Log;
        bool firstRun = !File.Exists(Config.ConfigFilePath);
        Bind();
        if (firstRun) ImportEasyEcon();
        On = Enabled.Value;
        Enabled.SettingChanged += (_, _) => On = Enabled.Value;
        Hotkey.Parse();
        foreach (var k in new[] { Toggle, StripKey, AutoCastKey, ReinforceKey }) k.SettingChanged += (_, _) => Hotkey.Parse();
        Filter.Compile();
        foreach (var e in new[] { IncludePatterns, ExcludePatterns, ExcludeAbilities }) e.SettingChanged += (_, _) => Filter.Compile();
        Learnt.Load();
        Forget.Value = false;
        Forget.SettingChanged += (_, _) => { if (Forget.Value) { Learnt.ForgetEverything(); Forget.Value = false; } };
        Others.Find();
        IL2CPPChainloader.Instance.Finished += Others.Find; // plugins that load after this one
        var harmony = new Harmony(Guid);
        harmony.PatchAll(typeof(Plugin).Assembly);
        RightClick.Install(harmony, L, Clicks.Ready, () => Glow.Value, Clicks.Look);
        AddComponent<Frame>();
        L.LogInfo($"Aggressive Automations {Version} loaded: on={On}, {SpendFirst.Value}, reserve {KeepRequisition.Value}/{KeepPower.Value}/{KeepDominion.Value} {ReserveStarts.Value}{string.Concat(Own.Where(o => o.Value.Value > 0).Select(o => $", {o.Key.Job} keeps {o.Value.Value} {o.Key.Resource}"))}");
    }

    void Bind()
    {
        const string Start = "Start here", Bank = "Global reserve", Own_ = "Reserve per job", Eco = "Economy", Units = "Units", Cast = "Auto-cast", Keys = "Keys", Debug = "Debug";
        Enabled = Config.Bind("Start", "AutomationsOn", true, McmLayout.Desc(
            "The main switch. Your key flips it during a battle without changing this saved setting.", Start, 100, "Automations on"));
        SpendFirst = Config.Bind("Start", "WhoSpendsFirst", EconomyFirst, McmLayout.Desc(
            "A job that is saving for something keeps that amount back from the jobs behind it. Economy first: Economy, Reinforce, Upgrades, Research. Army first: Reinforce, Upgrades, Research, Economy. Take turns: the job that bought last goes to the back.",
            Start, 90, "Who spends first", new AcceptableValueList<string>(SpendChoices)));
        Toggle = Config.Bind("Start", "OnOffKey", "Ctrl+F9", McmLayout.Desc(
            "Switches all automations off and on for this session. Ctrl, Shift or Alt plus F1 to F12 or a letter. Empty: no key.", Keys, 100, "Automations on/off"));
        InBattle = DockChoice.Bind(Config, "Start", "InBattle", DockChoice.Strip, McmLayout.Desc(
            "What you see during a battle. Strip: a line at the top that says what the mod is waiting for. Button: a small AA beside the game's menu button. Both open the quick settings, where you can also change this.",
            Start, 70, "Show in battle", new AcceptableValueList<string>(DockChoice.All)), was: "ShowStrip");
        StripFromTop = Config.Bind("Start", "StripFromTop", 0, McmLayout.Desc(
            "Moves the strip down, for missions that show their progress at the top. 0: at the top edge. The screen counts as 1080 high. Strips of my other mods below it move along.",
            Start, 65, "Strip distance from the top", new AcceptableValueRange<int>(0, 600)));
        Glow = Config.Bind("Start", "RightClickGlow", true, McmLayout.Desc(
            "The upgrades, research and Convergences this mod buys by itself glow like an ability on autocast. Right-click one to switch it on or off; that works without the glow too.", Start, 60, "Glow on automatic buttons"));
        StripKey = Config.Bind("Keys", "StripKey", "Ctrl+F10", McmLayout.Desc(
            "Hides and shows the strip or button, and the quick settings. Remembered for the next battle.", Keys, 90, "Strip or button on/off"));
        AutoCastKey = Config.Bind("Keys", "AutoCastKey", "Ctrl+F6", McmLayout.Desc(
            "Switches Auto-cast abilities off and on. Works during battles.", Keys, 80, "Auto-cast on/off"));
        ReinforceKey = Config.Bind("Keys", "ReinforceKey", "Ctrl+F7", McmLayout.Desc(
            "Switches Auto-reinforce off and on. Works during battles.", Keys, 70, "Auto-reinforce on/off"));

        KeepRequisition = Config.Bind("Bank", "Requisition", 0, McmLayout.Desc(
            "No job ever spends below this, whatever its own reserve says. You still can.", Bank, 100, "Requisition", new AcceptableValueRange<int>(0, 2000)));
        KeepPower = Config.Bind("Bank", "Power", 0, McmLayout.Desc(
            "No job ever spends below this, whatever its own reserve says. You still can.", Bank, 90, "Power", new AcceptableValueRange<int>(0, 2000)));
        KeepDominion = Config.Bind("Bank", "Dominion", 0, McmLayout.Desc(
            "Necrons. No job ever spends below this, whatever its own reserve says. You still can.", Bank, 80, "Dominion", new AcceptableValueRange<int>(0, 500)));
        ReserveStarts = Config.Bind("Bank", "ReserveStarts", RightAway, McmLayout.Desc(
            "After the opening: the reserve counts once every point you hold has its first income building (Necrons: and 6 Convergences stand). It then counts for the rest of the battle.",
            Bank, 70, "Reserve starts", new AcceptableValueList<string>(StartChoices)));
        LeastGain = Config.Bind("Bank", "LeastGainPerConvergence", 0.3f, McmLayout.Desc(
            "Necrons. Dominion per minute. Each new Convergence adds less than the last. Below this one is not built and the Dominion stays for other jobs or for you. Good spots add about 1.5 in a two against two battle, less on big maps and in big teams. 0 switches the rule off.",
            Bank, 60, "Least gain per Convergence", new AcceptableValueRange<float>(0f, 5f)));

        int place = 200;
        foreach (var (job, key, name) in OwnJobs)
            foreach (var (res, most) in new[] { (ResourceType.Requisition, 2000), (ResourceType.Power, 2000), (ResourceType.Dominion, 500) })
                Own[(job, res)] = Config.Bind("Reserve per job", key + res, 0, McmLayout.Desc(
                    $"{name} spends only above this. The global reserve always counts too: the higher of the two is kept. 0: only the global one. With a higher one the job buys from what is left over and holds nothing back from the others."
                    + (job == Keeper.Reinforce ? " Counts for every ability that costs resources." : ""), Own_, place--, $"{name}: {res}", new AcceptableValueRange<int>(0, most)));

        BuildOnPoints = Config.Bind("Economy", "BuildOnPoints", true, McmLayout.Desc(
            "Build your faction's income building on every resource point you hold.", Eco, 100, "Build on points"));
        UpgradeTiers = Config.Bind("Economy", "UpgradeTiers", true, McmLayout.Desc(
            "Buy the income tiers of those buildings.", Eco, 90, "Upgrade tiers"));
        Generators = Config.Bind("Economy", "Generators", true, McmLayout.Desc(
            "Add the power generators.", Eco, 80, "Generators"));
        Convergences = Config.Bind("Economy", "Convergences", true, McmLayout.Desc(
            "Necrons: place Convergences of Dominion where each covers the most new ground. They come first within Economy.", Eco, 70, "Convergences"));
        MostConvergences = Config.Bind("Economy", "MostConvergences", 20, McmLayout.Desc(
            "Stop while this many of yours stand, counting ones you placed yourself.", Eco, 60, "Most Convergences", new AcceptableValueRange<int>(0, 60)));
        LeastGround = Config.Bind("Economy", "LeastNewGround", 30, McmLayout.Desc(
            "Per cent of a new Convergence's circle that your Power Matrix must not cover yet. The best spots have about 55 to 60.", Eco, 50, "Least new ground", new AcceptableValueRange<int>(5, 60)));
        EnemyDistance = Config.Bind("Economy", "DistanceFromEnemies", 45, McmLayout.Desc(
            "Place Convergences at least this far from enemies you can see. 0 ignores enemies.", Eco, 40, "Distance from enemies", new AcceptableValueRange<int>(0, 200)));

        AutoCast = Config.Bind("Units", "AutoCastAbilities", true, McmLayout.Desc(
            "New units and newly gained abilities start with autocast on. Retreat is never touched.", Units, 100, "Auto-cast abilities"));
        Reinforce = Config.Bind("Units", "AutoReinforce", true, McmLayout.Desc(
            "Squads replace their losses by themselves. Switched off near your reserve and on again above it, and stopped when you switch this off during a battle. The game pays for it directly, so it can dip a little below the reserve.", Units, 90, "Auto-reinforce"));
        UnitUpgrades = Config.Bind("Units", "BuyRememberedUpgrades", true, McmLayout.Desc(
            "Pick an upgrade once for a unit type, or right-click it, and other squads of that type get the same one. Right-click a building's upgrade to buy it for every building. Off: no unit or building upgrades are bought, except by Economy.", Units, 80, "Buy remembered upgrades"));
        SquadSizes = Config.Bind("Units", "BuySquadSize", true, McmLayout.Desc(
            "Also buys upgrades that only add models to a squad, such as More Models or a squad leader, without a pick from you. Never where you have a choice. Right-click one to leave it out for that unit type.", Units, 79, "Buy squad-size upgrades"));
        TakeFree = Config.Bind("Units", "TakeFree", true, McmLayout.Desc(
            "Also starts research and building upgrades that cost no resources, after the topics in your own list. In the current game that is all research. Right-click a topic to leave it out.", Units, 73, "Take what is free"));
        RepeatResearch = Config.Bind("Units", "RepeatResearch", true, McmLayout.Desc(
            "Starts the topics in your research list when a building is free and you can afford them. A topic gets on the list when you research it once yourself. You can also switch topics on and change the order: in a battle, open the quick settings and press Set the order beside Research. Cancel one and it is switched off.", Units, 75, "Repeat my research"));
        ResearchOrder = Config.Bind("Units", "ResearchOrder", Flexible, McmLayout.Desc(
            "Flexible: when the next topic is not available or too expensive yet, a later one can go first. Strict: nothing behind it starts until it has started. Topics that your buildings do not offer are skipped.",
            Units, 74, "Research order", new AcceptableValueList<string>(OrderChoices)));
        Remember = Config.Bind("Units", "RememberMyChoices", true, McmLayout.Desc(
            "Learn upgrades you pick and abilities you switch off, per unit type, and the research you start. Off stops learning; what it knows still applies.", Units, 70, "Remember my choices"));
        Forget = Config.Bind("Units", "ForgetEverything", false, McmLayout.Desc(
            "Switch on to clear what it has learnt. It switches itself off again.", Units, 60, "Forget everything"));

        void Kind(AbilityType type, string key, int order, string name, string text) => Kinds[type] = Config.Bind("Auto-cast", key, true, McmLayout.Desc(
            text + " Counts while Auto-cast abilities is on. Abilities that are already on stay on.", Cast, order, name));
        Kind(AbilityType.Charge, "Charges", 100, "Charges", "Charges into melee.");
        Kind(AbilityType.MultiStep, "Targeted", 90, "Targeted abilities", "Abilities with a target, such as grenades.");
        Kind(AbilityType.TriggerWeapon, "Weapons", 80, "Weapon abilities", "Abilities that fire a special weapon.");
        Kind(AbilityType.Buff, "Buffs", 70, "Buffs", "Buffs for the unit or the units around it.");
        Kind(AbilityType.Aid, "HealAndRepair", 60, "Heal and repair", "Healing and repairs. Reinforcement has its own switch.");
        IntoSaves = Config.Bind("Auto-cast", "SwitchOnInSaves", false, McmLayout.Desc(
            "Also switch abilities on for units that are in a save you load. Off: a loaded battle keeps what each unit had. Useful for saves made before you had this mod.", Cast, 50, "Switch on in loaded saves"));

        ProbeOnly = Config.Bind("Debug", "ProbeOnly", false, McmLayout.Desc(
            "Log what would be done and order nothing.", Debug, 100, "Probe only (order nothing)"));
        Verbose = Config.Bind("Debug", "VerboseLogging", false, McmLayout.Desc("Log every order.", Debug, 90, "Verbose logging"));
        Interval = Config.Bind("Debug", "IntervalTicks", 10, McmLayout.Desc(
            "Simulation ticks between checks.", Debug, 80, "Ticks between checks", new AcceptableValueRange<int>(1, 300)));
        OpeningConvergences = Config.Bind("Debug", "OpeningConvergences", 6, McmLayout.Desc(
            "Necrons: how many Convergences end the opening.", Debug, 70, "Convergences in the opening", new AcceptableValueRange<int>(0, 60)));
        HalfRate = Config.Bind("Debug", "LeastRate", 50, McmLayout.Desc(
            "Past the game's income cap new ground pays less. Pause Convergences when a spot pays under this per cent of the best rate seen this battle. 0 switches the rule off.", Debug, 60, "Least share of the best rate", new AcceptableValueRange<int>(0, 100)));
        IncludePatterns = Config.Bind("Debug", "BuyUpgrades", "*_listeningpost*,*_powergenerator*", McmLayout.Desc(
            "Economy: upgrade identifiers to buy, comma separated, * wildcards.", Debug, 50, "Buy upgrades matching"));
        ExcludePatterns = Config.Bind("Debug", "NeverBuyUpgrades", "*turret*,*defen*,*weapon*,*shield*,*bunker*", McmLayout.Desc(
            "Economy: upgrade identifiers never to buy.", Debug, 40, "Never buy matching"));
        ExcludeAbilities = Config.Bind("Debug", "NeverAutoCast", "*attach_character*,*reinforcement_area_*", McmLayout.Desc(
            "Ability identifiers to leave alone.", Debug, 30, "Never auto-cast matching"));

        McmLayout.ConnectWhenLoaded(this, new Dictionary<string, int>
            { { Start, 100 }, { Bank, 90 }, { Own_, 85 }, { Eco, 80 }, { Units, 70 }, { Cast, 60 }, { Keys, 50 }, { Debug, McmLayout.DebugOrder } }, L);
    }

    // First launch only: carries Easy Econ's settings over. Its file is read, never changed.
    static void ImportEasyEcon()
    {
        try
        {
            string path = Path.Combine(Paths.ConfigPath, "dow4.autoeconomy.cfg");
            if (!File.Exists(path)) return;
            var old = Ini.Read(File.ReadAllText(path));
            void Int(string key, ConfigEntry<int> to)
            {
                if (old.TryGetValue(key, out var v) && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var f)) to.Value = (int)MathF.Round(f);
            }
            void Text(string key, ConfigEntry<string> to) { if (old.TryGetValue(key, out var v) && v.Length > 0) to.Value = v; }
            Int("Spending.ReserveRequisition", KeepRequisition); Int("Spending.ReservePower", KeepPower); Int("Spending.ReserveDominion", KeepDominion);
            Int("Convergence.MaxConvergences", MostConvergences); Int("Convergence.MinNewGround", LeastGround); Int("Convergence.AvoidEnemyRange", EnemyDistance);
            Text("General.ToggleHotkey", Toggle); Text("Filter.IncludePatterns", IncludePatterns); Text("Filter.ExcludePatterns", ExcludePatterns);
            if (old.TryGetValue("Convergence.BuildConvergences", out var b) && bool.TryParse(b, out var on)) Convergences.Value = on;
            // Switched off there means no automatic economy here either; the other parts are new to the player.
            if (old.TryGetValue("General.Enabled", out var e) && bool.TryParse(e, out var was) && !was)
                BuildOnPoints.Value = UpgradeTiers.Value = Generators.Value = Convergences.Value = false;
            L.LogInfo("first launch: Easy Econ's settings were carried over");
        }
        catch (Exception e) { L.LogWarning($"Easy Econ's settings were not carried over: {e.GetType().Name}: {e.Message}"); }
    }
}

// The learnt choices on disk. Saved when something new is learnt.
static class Learnt
{
    static string FilePath => Path.Combine(Paths.ConfigPath, Plugin.Guid + ".learnt.txt");
    internal static Memory Memory { get; private set; } = new();

    internal static void Load()
    {
        try { if (File.Exists(FilePath)) Memory = Memory.Read(File.ReadAllText(FilePath)); }
        catch (Exception e) { Plugin.L.LogWarning($"could not read what was learnt: {e.GetType().Name}: {e.Message}"); }
        Plugin.L.LogInfo($"learnt so far: {Memory.Upgrades} upgrade picks, {Memory.AbilitiesOff} abilities to leave off, {Memory.Research.Count} research topics");
    }

    internal static void Upgrade(string unit, string slot, string option)
    {
        if (Plugin.Remember.Value && Memory.SetUpgrade(unit, slot, option)) { Plugin.L.LogInfo($"learnt: {unit} takes {option} in {slot}"); Save(); }
    }

    // By right-click, so also while learning is off. The same for the next one.
    internal static void SwitchUpgrade(string unit, string slot, string option, bool on)
    {
        if (!Choices.SwitchUnit(Memory, unit, slot, option, on, Sizes.Grows(option))) return;
        Plugin.L.LogInfo($"right-click: {unit} {(on ? "takes" : "goes without")} {option} in {slot}");
        Save();
    }

    internal static void SwitchBuilding(string option, bool on, bool anyway, IEnumerable<string> alternatives)
    {
        if (!Choices.SwitchBuilding(Memory, option, on, anyway, alternatives)) return;
        Plugin.L.LogInfo($"right-click: building upgrade {option} {(on ? "on" : "off")}");
        Save();
    }

    internal static void Ability(string unit, string ability, bool on)
    {
        if (Plugin.Remember.Value && Memory.SetAbility(unit, ability, on)) { Plugin.L.LogInfo($"learnt: {unit} starts with {ability} {(on ? "on" : "off")}"); Save(); }
    }

    internal static void Research(string topic)
    {
        if (Plugin.Remember.Value && Memory.SetResearch(topic, wanted: true)) { Plugin.L.LogInfo($"learnt: research {topic}"); Save(); }
    }

    internal static void NoResearch(string topic)
    {
        if (Plugin.Remember.Value && Memory.SetResearch(topic, wanted: false, addOff: Researching.Free(topic))) { Plugin.L.LogInfo($"research {topic} switched off in the list: you cancelled it"); Save(); }
    }

    // By hand in the list or by right-click, so also while learning is off.
    internal static void SwitchResearch(string topic, bool on)
    {
        if (on) Researching.Allow(topic); // also one that is on in the list but was cancelled in this battle
        if (!Memory.SetResearch(topic, on, addOff: true)) return;
        Plugin.L.LogInfo($"research list: {topic} {(on ? "on" : "off")}");
        Save();
    }

    // A free topic that is not on the list yet gets on it, which already puts it before the other ones like it.
    internal static void MoveResearch(string topic, int by) 
    {
        bool added = Memory.ResearchList.All(r => r.Topic != topic) && Memory.SetResearch(topic, wanted: true);
        bool moved = !(added && by == -1) && Memory.MoveResearch(topic, by, ResearchCatalog.Own);
        if (added || moved) Save();
    }

    internal static void ForgetEverything() { Memory.Clear(); Save(); Plugin.L.LogInfo("forgot everything learnt"); }

    static void Save()
    {
        try { File.WriteAllText(FilePath, Memory.Write()); }
        catch (Exception e) { Plugin.L.LogWarning($"could not save what was learnt: {e.GetType().Name}: {e.Message}"); }
    }
}

// Mods that do the same job. Easy Econ is ours, so its copy is held off. For the others our part stays off.
static class Others
{
    const string EasyEcon = "dow4.autoeconomy", AutoCastMod = "dow4.autocastbydefault", AutoUpgradeMod = "dow4.autoupgrade";
    static FieldInfo easyEconOn;
    static bool easyEconFound;

    internal static string Economy { get; private set; }   // null, or why our part is off
    internal static string Abilities { get; private set; }
    internal static string Upgrades { get; private set; }

    internal static void Find()
    {
        var all = IL2CPPChainloader.Instance?.Plugins;
        if (all == null) return;
        if (Abilities == null && all.ContainsKey(AutoCastMod)) { Abilities = "off, Auto Cast by Default is installed"; Plugin.L.LogInfo("Auto Cast by Default is installed: auto-cast and auto-reinforce here stay off."); }
        if (Upgrades == null && all.ContainsKey(AutoUpgradeMod)) { Upgrades = "off, Auto Upgrade Units is installed"; Plugin.L.LogInfo("Auto Upgrade Units is installed: unit upgrades here stay off."); }
        if (easyEconFound || !all.TryGetValue(EasyEcon, out var info) || info?.Instance == null) return;
        easyEconFound = true;
        easyEconOn = info.Instance.GetType().GetField("On", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
        if (easyEconOn?.FieldType != typeof(bool)) { easyEconOn = null; Economy = "off, Easy Econ is installed"; }
        Plugin.L.LogInfo(Economy == null ? "Easy Econ is installed: this mod takes over its job and holds it off." : "Easy Econ is installed and cannot be held off: economy here stays off.");
    }

    // Every pass, because Easy Econ's own key shares ours by default and would switch it back on.
    internal static void HoldEasyEcon() { if (easyEconOn != null && easyEconOn.GetValue(null) is true) easyEconOn.SetValue(null, false); }
}
