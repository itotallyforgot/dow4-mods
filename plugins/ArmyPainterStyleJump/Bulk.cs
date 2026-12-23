// Scheme-wide helpers for the Advanced Army Painter: the style list, the effect-layer (Dirt) lookup,
// the on-screen notice, and the Page Up / Page Down keys, which step Dirt through Panel.Step so the
// keys and the Global Adjust panel share one baseline and one code path.
//
// Every material has four effect layers (EffectVariant1..4), each with its own Amount, Opacity and
// Contrast. Which layer is "dirt" and which of those three its slider drives depend on the faction,
// so the layer is found by its on-screen title and the property by which slider the editor shows.
// Writes go to the backing fields (the property setters are stripped in the game build), after a
// RevertUtil.QueueSnapshot so the game's own undo restores the previous values.
// Design and evidence: dow4/docs/adr/0004-army-painter-style-jump.md
using System;
using System.Collections.Generic;
using System.Diagnostics;
using Assets.Code.ArmyPainter.Serialization;
using Assets.Code.UI.com.kingart.dow.ui.DataBindingItems.ArmyPainter;
using Assets.Code.UI.com.kingart.dow.ui.ViewModels;
using HarmonyLib;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ArmyPainterStyleJump;

[HarmonyPatch(typeof(ArmyPainterAdvancedModule), nameof(ArmyPainterAdvancedModule.Update))]
static class GrabAdvanced { static void Postfix(ArmyPainterAdvancedModule __instance) => Bulk.Grab(__instance); }

static class Bulk
{
    // The Advanced module, valid only while its Update keeps running. Its only caller is
    // ArmyPainterViewModel.OnUpdate(UpdateInfo), a registered UI update callback (no direct native
    // caller), so GrabAdvanced stamps it every frame while the Advanced painter is open. Our Update
    // can run before or after it within a frame, so a stamp up to MaxAgeFrames old is still current;
    // older means the painter was left without OnHide firing, and Adv reads null.
    const int MaxAgeFrames = 2;
    static ArmyPainterAdvancedModule adv;
    static int advFrame;

    internal static ArmyPainterAdvancedModule Adv => adv != null && Time.frameCount - advFrame <= MaxAgeFrames ? adv : null;

    internal static void Grab(ArmyPainterAdvancedModule m)
    {
        adv = m;
        advFrame = Time.frameCount;
        StyleJumpBehaviour.Wake();
    }

    internal static void Drop() => adv = null;
    static readonly Stopwatch clock = Stopwatch.StartNew();
    static string toast;
    static long toastUntil;
    static int failures;

    internal enum Prop { Amount, Opacity, Contrast }

    internal static void Poll(Keyboard kb)
    {
        if (Adv == null || kb == null) return;
        int dir = kb[Plugin.BulkUpKey.Value].wasPressedThisFrame ? 1 : kb[Plugin.BulkDownKey.Value].wasPressedThisFrame ? -1 : 0;
        if (dir == 0) return;
        try
        {
            if (StyleJumpBehaviour.TypingNow()) return;
            Panel.Step(0, dir * Plugin.BulkStep.Value);
        }
        catch (Exception e) { if (++failures <= 3) Plugin.L.LogError($"bulk edit failed: {e}"); }
    }

    // Base slot materials (Primary metal, lenses, ...) plus custom styles, each once.
    internal static List<ArmyPainterMaterial> Materials(ArmyPainterSchemeData scheme)
    {
        var list = new List<ArmyPainterMaterial>();
        var seen = new HashSet<IntPtr>();
        void Add(ArmyPainterMaterial m) { if (m != null && seen.Add(m.Pointer)) list.Add(m); }
        var map = scheme._BaseValues_k__BackingField?._baseMaterialMapping;
        if (map != null) foreach (var kv in map) Add(kv.Value);
        var styles = scheme._AdvancedStyles_k__BackingField;
        if (styles != null) for (int i = 0; i < styles.Count; i++) Add(styles[i]);
        return list;
    }

    internal static ArmyPainterEffectLayerData Layer(ArmyPainterMaterial m, int layer) => layer switch
    {
        0 => null,
        1 => m._EffectVariant1_k__BackingField,
        2 => m._EffectVariant2_k__BackingField,
        3 => m._EffectVariant3_k__BackingField,
        _ => m._EffectVariant4_k__BackingField,
    };

    internal static float Get(ArmyPainterEffectLayerData l, Prop p) => l == null ? 0f : p switch
    {
        Prop.Opacity => l._Opacity_k__BackingField,
        Prop.Contrast => l._Contrast_k__BackingField,
        _ => l._Amount_k__BackingField,
    };

    internal static void Set(ArmyPainterEffectLayerData l, Prop p, float v)
    {
        if (l == null) return;
        if (p == Prop.Opacity) l._Opacity_k__BackingField = v;
        else if (p == Prop.Contrast) l._Contrast_k__BackingField = v;
        else l._Amount_k__BackingField = v;
    }

    // Layer: BulkLayer 1-4 wins; 0 = the layer whose on-screen title contains BulkLayerName.
    // Property: whichever of Amount/Opacity/Contrast the editor shows for that layer, else Amount.
    internal static bool ResolveLayer(ArmyPainterSchemeData scheme, out int layer, out Prop prop, out string title, out ArmyPainterMaterialPropertyInteractable slider)
    {
        layer = Plugin.BulkLayer.Value;
        prop = Prop.Amount;
        slider = null;
        title = $"Layer {layer}";
        var props = Adv.AdvancedProperties;
        var vms = props == null ? null : new[] { props.EffectsLayerProperties, props.EffectsLayer1Properties, props.EffectsLayer2Properties, props.EffectsLayer3Properties };
        var titles = new string[4];
        if (vms != null)
        {
            for (int i = 0; i < 4; i++)
            {
                if (vms[i] == null) continue;
                try { vms[i].UpdateTitle(scheme._Faction_k__BackingField); } catch { }
                var h = vms[i].HeaderInteractable;
                titles[i] = h == null ? null : (string.IsNullOrWhiteSpace(h.Title) ? h.ButtonText : h.Title);
            }
            if (Plugin.Verbose.Value) Plugin.L.LogInfo($"bulk: faction {scheme._Faction_k__BackingField}, layer titles [{string.Join(" | ", titles)}]");
        }
        if (layer < 1 || layer > 4)
        {
            layer = 0;
            for (int i = 0; i < 4; i++)
                if (titles[i] != null && titles[i].IndexOf(Plugin.BulkLayerName.Value, StringComparison.OrdinalIgnoreCase) >= 0) { layer = i + 1; break; }
            if (layer == 0) return false;
        }
        if (titles[layer - 1] != null) title = titles[layer - 1];
        var vm = vms?[layer - 1];
        if (vm != null)
        {
            if (Visible(vm.OpacityPropertyInteractable) && !Visible(vm.AmountPropertyInteractable)) prop = Prop.Opacity;
            else if (Visible(vm.ContrastPropertyInteractable) && !Visible(vm.AmountPropertyInteractable)) prop = Prop.Contrast;
            slider = prop == Prop.Opacity ? vm.OpacityPropertyInteractable : prop == Prop.Contrast ? vm.ContrastPropertyInteractable : vm.AmountPropertyInteractable;
        }
        return true;
    }

    static bool Visible(ArmyPainterMaterialPropertyInteractable p)
    {
        try { return p != null && p._isActive; } catch { return false; }
    }

    internal static void Show(string text)
    {
        toast = text;
        toastUntil = clock.ElapsedMilliseconds + 2500;
    }

    internal static void DrawToast(float screenW)
    {
        if (toast == null || clock.ElapsedMilliseconds > toastUntil) return;
        float w = Math.Min(screenW - 40, 14 + toast.Length * 9), h = 30;
        var r = new Rect((screenW - w) / 2, 120, w, h);
        Panel.Shade(r, 2);
        GUI.Label(new Rect(r.x + 10, r.y + 5, w - 20, h - 8), toast);
    }
}
