// The game's own unit classes, the broad type and weight we filter by, and what the tables can be grouped by.
using System;
using System.Collections.Generic;
using System.Linq;

namespace BattleBreakdown;

// The numbers are in saved reports: add at the end only. The first ten are the game's DamageModel.DamageModelTag, of which
// it only ever sets Infantry, Vehicle and Monster. The finer classes come from the unit's tags.
enum Kind { None, LightInfantry, Infantry, HeavyInfantry, LightVehicle, Vehicle, HeavyVehicle, Monster, Hero, Structure, Bike, Cavalry, Walker, Flyer }
enum Broad { All, Infantry, Vehicles, Monsters, Heroes, Buildings }
enum Weight { Any, Light, Medium, Heavy }
enum Group { Off, Type, Class, Unit }
// What the DPS column counts: since the first hit, since the wave began, or the last minute.
enum Rate { Match, Wave, Minute }

static class Kinds
{
    internal static Kind From(int tag) => Enum.IsDefined(typeof(Kind), tag) ? (Kind)tag : Kind.None;

    // A unit can have several tags: the one that says most about it wins. Jump troops are flying infantry, not flyers.
    internal static Kind From(IReadOnlyCollection<string> tags)
    {
        bool Has(string t) => tags.Contains("Type_" + t);
        return Has("Hero") ? Kind.Hero : Has("Monster") ? Kind.Monster : Has("HeavyInfantry") ? Kind.HeavyInfantry
            : Has("Bike") ? Kind.Bike : Has("Cavalry") ? Kind.Cavalry : Has("Walker") ? Kind.Walker
            : Has("Infantry") ? Kind.Infantry : Has("Flying") ? Kind.Flyer : Has("Vehicle") ? Kind.Vehicle
            : Has("Structure") ? Kind.Structure : Kind.None;
    }

    // "KingArt.BattleLib.Public.Tag+Type_Bike, SomeAssembly" to "Type_Bike".
    internal static string Tag(string classRef)
    {
        string s = (classRef ?? "").Split(',')[0];
        return s[(s.LastIndexOfAny(new[] { '+', '.', '/' }) + 1)..].Trim();
    }

    internal static Broad? Type(Kind k) => k switch
    {
        Kind.LightInfantry or Kind.Infantry or Kind.HeavyInfantry => Broad.Infantry,
        Kind.LightVehicle or Kind.Vehicle or Kind.HeavyVehicle or Kind.Bike or Kind.Cavalry or Kind.Walker or Kind.Flyer => Broad.Vehicles,
        Kind.Monster => Broad.Monsters, Kind.Hero => Broad.Heroes, Kind.Structure => Broad.Buildings,
        _ => null,
    };

    // Only infantry and vehicles have one.
    internal static Weight? Heft(Kind k) => k switch
    {
        Kind.LightInfantry or Kind.LightVehicle or Kind.Bike or Kind.Cavalry => Weight.Light,
        Kind.Infantry or Kind.Vehicle or Kind.Flyer => Weight.Medium,
        Kind.HeavyInfantry or Kind.HeavyVehicle or Kind.Walker => Weight.Heavy,
        _ => null,
    };

    internal static string Label(Kind k) => k switch
    {
        Kind.LightInfantry => "Light infantry", Kind.Infantry => "Regular infantry", Kind.HeavyInfantry => "Heavy infantry",
        Kind.LightVehicle => "Light vehicles", Kind.Vehicle => "Vehicles", Kind.HeavyVehicle => "Heavy vehicles",
        Kind.Bike => "Bikes", Kind.Cavalry => "Cavalry", Kind.Walker => "Walkers", Kind.Flyer => "Flyers",
        _ => Type(k)?.ToString() ?? "No class",
    };

    internal static bool Passes(Kind k, Broad type, Weight weight) => (type == Broad.All || Type(k) == type) && (weight == Weight.Any || Heft(k) == weight);

    // Abilities can also be grouped by the unit that used them.
    internal static Group Next(Group g, View v) => g switch { Group.Off => Group.Type, Group.Type => Group.Class, Group.Class when v == View.Abilities => Group.Unit, _ => Group.Off };
}

// How the tables are shown. The same choices stay when you change tab.
sealed class Look
{
    internal Broad Type; internal Weight Weight; internal Group Group;
    internal int Column = -1; internal bool Flip; // -1: each table's own order
    internal bool Live; // the battle is running: with the last minute
    internal Rate Rate; // chosen in the DPS heading
    internal bool Codes; // the game's codes in place of the names it shows

    // Wave and the last minute need the battle running; wave also needs waves.
    internal Rate RateFor(bool lastStand) => !Live || Rate == Rate.Wave && !lastStand ? Rate.Match : Rate;
    internal static Rate Next(Rate r, bool lastStand) => r switch { Rate.Match => lastStand ? Rate.Wave : Rate.Minute, Rate.Wave => Rate.Minute, _ => Rate.Match };
    internal static string Label(Rate r) => r switch { Rate.Wave => "wave", Rate.Minute => "60 s", _ => "match" };

    // The player column came or went: stay sorted by the same one.
    internal void Moved(bool had, bool has)
    {
        if (had == has || Column < 1) return;
        Column = has ? Column + 1 : Column > 1 ? Column - 1 : -1;
        if (Column < 0) Flip = false;
    }

    // First click: names from A, numbers from the highest. Second click turns it round, third goes back.
    internal void Click(int column)
    {
        if (Column != column) { Column = column; Flip = false; }
        else if (!Flip) Flip = true;
        else { Column = -1; Flip = false; }
    }
}
