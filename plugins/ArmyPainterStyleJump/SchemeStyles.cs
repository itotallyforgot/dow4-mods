// Work on whole styles of the scheme being edited: bring them over from a saved scheme, undo that, find
// and remove the unused ones. StyleImport.cs is the panel for it.
//
// Styles are added the way the game's New Style button does it (a new ArmyPainterMaterial in
// AdvancedStyles, then PopulateSlots), without that button's painting and editor. The id of the source
// style is kept, so importing it again finds it. Source schemes are only ever read.
// Design and evidence: dow4/docs/adr/0004-army-painter-style-jump.md
using System;
using System.Collections.Generic;
using Assets.Code.ArmyPainter;
using Assets.Code.ArmyPainter.Serialization;
using Assets.Code.UI.Ingame.Config;
using Assets.Code.UI.com.kingart.dow.ui.ViewModels;
using KingArt.BattleLib.Config;
using KingArt.GameCore;
using UnityEngine;
using StyleSource = Assets.Code.ArmyPainter.Serialization.ArmyPainterAdvancedStyleTarget.StyleSource;

namespace ArmyPainterStyleJump;

static class SchemeStyles
{
    static ArmyPainterAdvancedSlotModule Module => Bulk.Adv.SlotsModule;

    // Asked for the way the game does. The slot module's own _armyPainterSchemeService stays null until the
    // player creates a new style there: reading that field made 1.4.0 say no scheme had custom styles.
    static ArmyPainterSchemeService Service() => ServiceLocator.GetService<IArmyPainterSchemeService>()?.TryCast<ArmyPainterSchemeService>();

    // ---- one style ----

    // The values the game saves for this kind of style. The rest are leftovers that a save drops, so
    // comparing them would report a difference nobody can see. `saved` is the same style in the saved
    // scheme, for a style of the scheme being edited: see PatternOf.
    internal static float[] Look(ArmyPainterMaterial m, ArmyPainterMaterial saved = null)
    {
        var v = new List<float>(64);
        void Colour(Color c) { v.Add(c.r); v.Add(c.g); v.Add(c.b); v.Add(c.a); }
        v.Add((int)m._materialType);
        Colour(m._Color_k__BackingField);
        v.Add(m._EmissionValue_k__BackingField);
        if (m._materialType == ArmyPainterMaterialType.HSL) { v.Add(m._HueValue_k__BackingField); v.Add(m._SaturationValue_k__BackingField); v.Add(m._LightnessValue_k__BackingField); }
        else { v.Add(m._SmoothnessValue_k__BackingField); v.Add(m._MetallicValue_k__BackingField); }
        if (m._materialType == ArmyPainterMaterialType.Pattern && PatternOf(m, saved) is { } p)
        {
            Colour(p.Color);
            v.Add(p.Strength); v.Add(p.Metallic); v.Add(p.Smoothness); v.Add(p.Emission);
        }
        for (int i = 1; i <= 4; i++)
        {
            var l = Bulk.Layer(m, i);
            if (l == null) continue;
            Colour(l._Color_k__BackingField);
            v.Add(l._Opacity_k__BackingField); v.Add(l._Contrast_k__BackingField); v.Add(l._Amount_k__BackingField);
            v.Add(l._Smoothness_k__BackingField); v.Add(l._Metallic_k__BackingField); v.Add(l._Emission_k__BackingField);
        }
        var g = m._GradientData_k__BackingField;
        var kind = g == null ? GradientType.None : g._GradientType_k__BackingField;
        v.Add((int)kind);
        if (kind == GradientType.None) return v.ToArray();
        Colour(g._GradientColor_k__BackingField);
        v.Add(g._Metallic_k__BackingField); v.Add(g._Smoothness_k__BackingField); v.Add(g._Emission_k__BackingField); v.Add(g._Width_k__BackingField);
        if (kind == GradientType.Radial)
        {
            var at = RadialOf(m, saved);
            v.Add(g._RadiusSize_k__BackingField); v.Add(at.x); v.Add(at.y); v.Add(at.z);
            return v.ToArray();
        }
        v.Add(g._RotationX_k__BackingField); v.Add(g._RotationY_k__BackingField); v.Add(g._GradientCenterOffset_k__BackingField);
        if (kind != GradientType.Reflect) return v.ToArray();
        Colour(g._GradientSecondColor_k__BackingField);
        v.Add(g._MetallicSecond_k__BackingField); v.Add(g._SmoothnessSecond_k__BackingField); v.Add(g._EmissionSecond_k__BackingField); v.Add(g._ReflectWideness_k__BackingField);
        return v.ToArray();
    }

    // The texture names the comparison needs: the detail texture, and the pattern for a pattern style.
    internal static string Detail(ArmyPainterMaterial m, ArmyPainterMaterial saved = null)
        => m._materialType == ArmyPainterMaterialType.Pattern ? $"{m._DetailTexture_k__BackingField}|{PatternOf(m, saved)?.Pattern}" : m._DetailTexture_k__BackingField;

    internal static bool Same(ArmyPainterMaterial a, ArmyPainterMaterial b)
        => ImportMath.SameLook(Look(a), Detail(a), Look(b), Detail(b));

    // The game's working copy of a scheme resets the pattern and the radial position of every custom style
    // (CopyMaterial skips them; see CopyRest). Where a style of the scheme being edited still holds the
    // reset values, the saved scheme's values are the ones the player has, so those are compared instead.
    static ArmyPainterMaterial blank;
    static ArmyPainterMaterial Blank => blank ??= new ArmyPainterMaterial();

    static bool SameColour(Color a, Color b) => a.r == b.r && a.g == b.g && a.b == b.b && a.a == b.a;

    static bool IsReset(ArmyPainterSerializedPatternData p)
    {
        var d = Blank._PatternData_k__BackingField;
        if (p == null || d == null) return p == null;
        return p.Pattern == d.Pattern && SameColour(p.Color, d.Color) && p.Strength == d.Strength
            && p.Metallic == d.Metallic && p.Smoothness == d.Smoothness && p.Emission == d.Emission;
    }

    static ArmyPainterSerializedPatternData PatternOf(ArmyPainterMaterial m, ArmyPainterMaterial saved)
    {
        var p = m._PatternData_k__BackingField;
        return saved != null && IsReset(p) && saved._PatternData_k__BackingField != null ? saved._PatternData_k__BackingField : p;
    }

    static Vector3 RadialOf(ArmyPainterMaterial m, ArmyPainterMaterial saved)
    {
        var at = m._GradientData_k__BackingField?.RadialPositionOffset ?? default;
        var reset = Blank._GradientData_k__BackingField?.RadialPositionOffset ?? default;
        var there = saved?._GradientData_k__BackingField;
        return there != null && at.x == reset.x && at.y == reset.y && at.z == reset.z ? there.RadialPositionOffset : at;
    }

    // The styles of the saved scheme the edited one was opened from, by id; empty for a new scheme.
    static IntPtr savedFor;
    static Dictionary<string, ArmyPainterMaterial> savedStyles = new();

    internal static Dictionary<string, ArmyPainterMaterial> SavedById(ArmyPainterSchemeData edited)
    {
        if (edited.Pointer == savedFor) return savedStyles;
        savedFor = edited.Pointer;
        savedStyles = new Dictionary<string, ArmyPainterMaterial>();
        var service = Service();
        if (service == null) return savedStyles;
        var list = new Il2CppSystem.Collections.Generic.List<ArmyPainterSchemeData>();
        service.GetCustomSchemes(edited._Faction_k__BackingField, list, null);
        for (int i = 0; i < list.Count; i++)
        {
            var s = list[i];
            if (s != null && s.Pointer != edited.Pointer && s._Identifier_k__BackingField == edited._Identifier_k__BackingField) { savedStyles = ById(s); break; }
        }
        return savedStyles;
    }

    // Everything but the name and the id.
    static void CopyLook(ArmyPainterMaterial from, ArmyPainterMaterial to)
    {
        to.CopyStyle(from, true, true, true, true, true, true, true);
        CopyRest(from, to);
    }

    internal static ArmyPainterMaterial Clone(ArmyPainterMaterial from)
    {
        var m = new ArmyPainterMaterial();
        m.CopyMaterial(from, true, true, true, true, true, true, true);
        CopyRest(from, m);
        return m;
    }

    // Two things the game saves but its own copy leaves out: where a radial gradient sits, and the pattern.
    static void CopyRest(ArmyPainterMaterial from, ArmyPainterMaterial to)
    {
        var g = from._GradientData_k__BackingField;
        var tg = to._GradientData_k__BackingField;
        if (g != null && tg != null) tg.RadialPositionOffset = g.RadialPositionOffset;
        var p = from._PatternData_k__BackingField;
        var tp = to._PatternData_k__BackingField;
        if (p == null || tp == null) return;
        tp.Color = p.Color; tp.Pattern = p.Pattern; tp.Strength = p.Strength;
        tp.Metallic = p.Metallic; tp.Smoothness = p.Smoothness; tp.Emission = p.Emission;
    }

    // Checkpoint restore and duplicate: CopyRest for every custom style, matched by id, and every base
    // material, matched by its key. (The game's CopyScheme copies the base materials whole, so for those
    // this only guards against a game update.)
    internal static void CopyRestAll(ArmyPainterSchemeData from, ArmyPainterSchemeData to)
    {
        var mine = ById(to);
        foreach (var m in Styles(from))
            if (mine.TryGetValue(m._Identifier_k__BackingField, out var t)) CopyRest(m, t);
        var theirs = from._BaseValues_k__BackingField?._baseMaterialMapping;
        var ours = to._BaseValues_k__BackingField?._baseMaterialMapping;
        if (theirs == null || ours == null) return;
        foreach (var kv in theirs)
            if (kv.Value != null && ours.TryGetValue(kv.Key, out var t) && t != null) CopyRest(kv.Value, t);
    }

    internal static string NameOf(ArmyPainterMaterial m)
    {
        string name = m._DisplayName_k__BackingField;
        return string.IsNullOrWhiteSpace(name) ? "(unnamed style)" : name;
    }

    // ---- the schemes to bring styles from ----

    internal sealed class Source
    {
        internal ArmyPainterSchemeData Scheme;
        internal string Name, Faction;
        internal bool Own; // the same faction as the scheme being edited
    }

    internal static bool Unreadable; // the last Sources call could not reach the saved schemes

    internal static List<Source> Sources(ArmyPainterSchemeData edited)
    {
        var found = new List<Source>();
        savedFor = default; // the panel was opened again: SavedById reads the schemes again too
        var service = Service();
        Unreadable = service == null;
        if (Unreadable) { Plugin.L.LogWarning("import: the game's scheme service was not found, so no saved scheme can be offered"); return found; }
        int read = 0;
        foreach (Faction f in Enum.GetValues(typeof(Faction)))
        {
            if ((int)f <= 0) continue; // Destructibles and Neutral
            var list = new Il2CppSystem.Collections.Generic.List<ArmyPainterSchemeData>();
            service.GetCustomSchemes(f, list, null);
            read += list.Count;
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i];
                if (s == null || !ImportMath.CanBeSource(s.Pointer == edited.Pointer, s._Identifier_k__BackingField, edited._Identifier_k__BackingField, s._AdvancedStyles_k__BackingField?.Count ?? 0)) continue;
                string title = s._Title_k__BackingField;
                found.Add(new Source { Scheme = s, Name = string.IsNullOrWhiteSpace(title) ? "(unnamed scheme)" : title, Faction = ImportMath.FactionName(f.ToString()), Own = f == edited._Faction_k__BackingField });
            }
        }
        Plugin.L.LogInfo($"import: {read} saved schemes read, {found.Count} others with custom styles");
        var order = new (bool own, string faction, string name, int index)[found.Count];
        for (int i = 0; i < order.Length; i++) order[i] = (found[i].Own, found[i].Faction, found[i].Name, i);
        Array.Sort(order, ImportMath.CompareSources);
        var sorted = new List<Source>(found.Count);
        foreach (var o in order) sorted.Add(found[o.index]);
        return sorted;
    }

    internal static List<ArmyPainterMaterial> Styles(ArmyPainterSchemeData scheme)
    {
        var all = new List<ArmyPainterMaterial>();
        var ids = new List<string>();
        var styles = scheme._AdvancedStyles_k__BackingField;
        if (styles == null) return all;
        for (int i = 0; i < styles.Count; i++)
        {
            var m = styles[i];
            if (m == null) continue;
            all.Add(m);
            ids.Add(m._Identifier_k__BackingField);
        }
        var once = new List<ArmyPainterMaterial>();
        foreach (int i in ImportMath.FirstOfEach(ids)) once.Add(all[i]);
        return once;
    }

    internal static Dictionary<string, ArmyPainterMaterial> ById(ArmyPainterSchemeData scheme)
    {
        var map = new Dictionary<string, ArmyPainterMaterial>();
        foreach (var m in Styles(scheme)) map[m._Identifier_k__BackingField] = m;
        return map;
    }

    // Main colours of the edited scheme that look different in the source, by the same id.
    internal static List<(ArmyPainterMaterial from, ArmyPainterMaterial to)> MainColours(ArmyPainterSchemeData source, ArmyPainterSchemeData edited)
    {
        var pairs = new List<(ArmyPainterMaterial, ArmyPainterMaterial)>();
        var theirs = source._BaseValues_k__BackingField?._baseMaterialMapping;
        var ours = edited._BaseValues_k__BackingField?._baseMaterialMapping;
        if (theirs == null || ours == null) return pairs;
        foreach (var kv in theirs)
            if (kv.Value != null && ours.TryGetValue(kv.Key, out var to) && to != null && !Same(kv.Value, to)) pairs.Add((kv.Value, to));
        return pairs;
    }

    // ---- bringing styles over ----

    sealed class Import
    {
        internal IntPtr Scheme, Unit;
        internal readonly List<ArmyPainterMaterial> Added = new();
        internal readonly List<(ArmyPainterMaterial live, ArmyPainterMaterial before)> Changed = new();
        internal readonly List<(StyleSource source, string id, List<(int x, int y)> parts)> Painted = new(); // what the parts wore before
    }

    static Import last;
    internal static bool CanUndo => last != null;
    internal static void Forget() => last = null;

    // Runs every frame in the painter, so an import is forgotten the moment its scheme, unit or editing ends.
    internal static void Watch(bool thorough)
    {
        if (last == null) return;
        var adv = Bulk.Adv;
        var scheme = adv?._workingScheme;
        bool there = true;
        if (thorough && scheme != null)
        {
            var live = new HashSet<IntPtr>();
            foreach (var m in Bulk.Materials(scheme)) live.Add(m.Pointer);
            foreach (var m in last.Added) there &= live.Contains(m.Pointer);
            foreach (var c in last.Changed) there &= live.Contains(c.live.Pointer);
        }
        if (!ImportMath.CanUndo(adv != null && adv.InEditMode, scheme != null && scheme.Pointer == last.Scheme, UnitPtr() == last.Unit, there)) last = null;
    }

    static IntPtr UnitPtr()
    {
        var unit = Bulk.Adv?.SlotsModule?._selectedArchetype;
        return unit == null ? IntPtr.Zero : unit.Pointer;
    }

    // add: styles of the source, copied in. update: (theirs, ours), the values of ours replaced.
    // paint: also put the one added style on the selected parts. Returns the number of parts painted.
    internal static int Bring(List<ArmyPainterMaterial> add, List<(ArmyPainterMaterial from, ArmyPainterMaterial to)> update, bool paint)
    {
        Checkpoints.Auto("import");
        var scheme = Bulk.Adv._workingScheme;
        var done = new Import { Scheme = scheme.Pointer, Unit = UnitPtr() };
        // Every copy is made before the scheme is touched, so a failure here leaves it as it was.
        foreach (var m in add) done.Added.Add(Clone(m));
        foreach (var (_, to) in update) done.Changed.Add((to, Clone(to)));
        last = done;
        foreach (var m in done.Added) scheme._AdvancedStyles_k__BackingField.Add(m);
        foreach (var (from, to) in update) CopyLook(from, to);
        Module.PopulateSlots();
        int parts = paint && done.Added.Count == 1 ? Paint(done.Added[0]._Identifier_k__BackingField, done) : 0;
        Finish();
        return parts;
    }

    // Puts a style of this scheme on the selected parts and records the undo step.
    internal static int PaintOnly(string id)
    {
        int parts = Paint(id, null);
        Finish();
        return parts;
    }

    internal static int SelectedParts => PaintList.Scene?.GetSelectedBodyParts()?.Count ?? 0;

    // ApplySelectedMaterial is what clicking a style in the game's own list calls.
    static int Paint(string id, Import record)
    {
        var selected = Parts(PaintList.Scene?.GetSelectedBodyParts());
        if (selected.Count == 0) return 0;
        if (record != null)
        {
            var mine = new HashSet<(int, int)>(selected);
            foreach (var t in Targets())
            {
                var worn = Parts(t._TargetList_k__BackingField);
                worn.RemoveAll(p => !mine.Contains(p));
                if (worn.Count > 0) record.Painted.Add((t._Source_k__BackingField, t._MaterialIdentifier_k__BackingField, worn));
            }
        }
        Module.ApplySelectedMaterial(id, StyleSource.AdvancedStyle);
        return selected.Count;
    }

    static List<(int x, int y)> Parts(Il2CppSystem.Collections.Generic.List<Vector2Int> list)
    {
        var parts = new List<(int, int)>();
        // The backing array, not the indexer: List<Vector2Int> may have no compiled get_Item in the game build.
        var items = list?._items;
        for (int i = 0; items != null && i < list.Count && i < items.Length; i++) { var p = items[i]; parts.Add((p.m_X, p.m_Y)); }
        return parts;
    }

    // Which style is on which parts of the shown unit. Parts in none of them wear their main colour.
    static List<ArmyPainterAdvancedStyleTarget> Targets()
    {
        var found = new List<ArmyPainterAdvancedStyleTarget>();
        var units = Bulk.Adv._workingScheme._ArchetypeDataDictionary_k__BackingField;
        var unit = Module._selectedArchetype;
        if (units == null || unit == null || !units.TryGetValue(unit.Identifier, out var data)) return found;
        var targets = data?._AdvancedTargets_k__BackingField;
        for (int i = 0; targets != null && i < targets.Count; i++) if (targets[i] != null) found.Add(targets[i]);
        return found;
    }

    internal static void Finish()
    {
        var adv = Bulk.Adv;
        Module.RefreshBaseValues();
        Module.RefreshBaseTargets();
        Module.RefreshSlotTargets();
        Module._setPreviewDirtyAction?.Invoke();
        adv.RevertUtil?.QueueSnapshot(adv._workingScheme); // the game records its steps after the change too
        Hover.Clear(); // the rows behind the hover label were rebuilt
    }

    internal static bool UndoLast()
    {
        Watch(thorough: true);
        var undo = last;
        last = null;
        if (undo == null) return false;
        foreach (var (live, before) in undo.Changed) CopyLook(before, live);
        Remove(undo.Added);
        Module.PopulateSlots();
        Repaint(undo);
        Finish();
        return true;
    }

    // Parts the import painted go back to what they wore, unless they were painted again since.
    static void Repaint(Import undo)
    {
        var scene = PaintList.Scene;
        if (undo.Painted.Count == 0 || scene == null) return;
        var taken = new HashSet<(int, int)>();
        foreach (var t in Targets()) foreach (var p in Parts(t._TargetList_k__BackingField)) taken.Add(p);
        foreach (var (source, id, parts) in undo.Painted)
        {
            if (!Bulk.Adv._workingScheme.TryGetMaterial(source, id, out var style) || style == null) continue;
            var back = new Il2CppSystem.Collections.Generic.List<Vector2Int>();
            foreach (var (x, y) in parts) if (!taken.Contains((x, y))) back.Add(new Vector2Int { m_X = x, m_Y = y });
            if (back.Count == 0) continue;
            scene.SetSelectedBodyParts(back);
            Module.ApplySelectedMaterial(id, source);
        }
        scene.ClearAllOutlines();
    }

    // RemoveAdvancedStyle also takes the style off every part of every unit. The game's undo steps are
    // copies of the whole scheme, so they lose the style as well: going back to one of them would otherwise
    // leave parts pointing at a style that no longer exists.
    static void Remove(List<ArmyPainterMaterial> styles)
    {
        if (styles.Count == 0) return;
        var adv = Bulk.Adv;
        var ids = new HashSet<string>();
        foreach (var m in styles) { ids.Add(m._Identifier_k__BackingField); adv._workingScheme.RemoveAdvancedStyle(m); }
        var steps = adv.RevertUtil?._schemeSnapshots;
        for (int i = 0; steps != null && i < steps.Count; i++)
        {
            var step = steps[i]?.SnapShot;
            if (step == null) continue;
            foreach (var m in Styles(step)) if (ids.Contains(m._Identifier_k__BackingField)) step.RemoveAdvancedStyle(m);
        }
    }

    // ---- unused styles ----

    // Custom styles that no part of any unit in the scheme wears, and no building colour links to.
    internal static List<ArmyPainterMaterial> Unused()
    {
        var scheme = Bulk.Adv._workingScheme;
        var used = new HashSet<string>();
        void Use(string id) { if (!string.IsNullOrEmpty(id)) used.Add(id); }
        var units = scheme._ArchetypeDataDictionary_k__BackingField;
        if (units != null)
            foreach (var kv in units)
            {
                var targets = kv.Value?._AdvancedTargets_k__BackingField;
                for (int i = 0; targets != null && i < targets.Count; i++)
                    if (targets[i] != null && targets[i]._TargetList_k__BackingField?.Count > 0) Use(targets[i]._MaterialIdentifier_k__BackingField);
                var main = kv.Value?._BaseMaterialTargets_k__BackingField;
                for (int i = 0; main != null && i < main.Count; i++) Use(main[i]?._AssignedMaterialIdentifier_k__BackingField);
            }
        var b = scheme._BaseValues_k__BackingField;
        Use(b?._PrimaryColor_k__BackingField?._MaterialLink_k__BackingField);
        Use(b?._SecondaryColor_k__BackingField?._MaterialLink_k__BackingField);
        Use(b?._TertiaryColor_k__BackingField?._MaterialLink_k__BackingField);

        var styles = Styles(scheme);
        var unused = new List<ArmyPainterMaterial>();
        foreach (int i in ImportMath.Unused(styles.ConvertAll(m => m._Identifier_k__BackingField), used)) unused.Add(styles[i]);
        return unused;
    }

    // Removes those of the listed styles that are still unused. Returns how many.
    internal static int RemoveUnused(List<ArmyPainterMaterial> listed)
    {
        var asked = new HashSet<IntPtr>();
        foreach (var m in listed) asked.Add(m.Pointer);
        var gone = Unused();
        gone.RemoveAll(m => !asked.Contains(m.Pointer));
        if (gone.Count == 0) return 0;
        Checkpoints.Auto("removing unused styles");
        last = null;
        Remove(gone);
        Module.PopulateSlots();
        Finish();
        return gone.Count;
    }
}
