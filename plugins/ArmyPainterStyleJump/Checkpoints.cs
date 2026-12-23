// Checkpoints for the Advanced Army Painter: copies of the working scheme kept in memory, restored on
// request. Restoring keeps a checkpoint of the current state first, so a restore can be undone the same way.
//
// A checkpoint is the game's own scheme code bytes (ArmyPainterSchemeService.GetCompressedSchemeAsBytes:
// Serialize plus Brotli), so it holds every field a save holds. Keeping one proves the round trip on the
// spot: the bytes are read back and written again, and a checkpoint that does not come back identical is
// refused. Restore copies the read-back scheme into the working one with CopyScheme (which rebuilds the
// style list and the unit assignments in the checkpoint's order), puts back the two fields that copy drops
// (SchemeStyles.CopyRest), and then runs the game's own undo refresh (ArmyPainterViewModel.OnRevert), which
// reloads the slots, the part assignments and the editor. The result is written again and compared with the
// checkpoint; a mismatch puts the state from before back. A restore resets the game's undo to one step.
//
// Three slots for the player, plus the last three taken automatically before this mod's own bulk actions.
// Kept across unit changes; dropped when the scheme changes, the editing session ends, on Save or Discard.
// Design and evidence: dow4/docs/adr/0004-army-painter-style-jump.md
using System;
using System.Collections.Generic;
using System.Diagnostics;
using Assets.Code.ArmyPainter;
using Assets.Code.ArmyPainter.Serialization;
using Assets.Code.UI.com.kingart.dow.ui.ViewModels;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ArmyPainterStyleJump;

static class Checkpoints
{
    internal static bool Visible;
    static readonly CheckpointSlots<byte[]> slots = new();
    static IntPtr schemePtr;
    static int chosen = -1;
    static bool keepingAuto;

    internal static int Count => slots.Count;

    static ArmyPainterViewModel Vm => SchemeCopy.Vm;

    // ---- what a checkpoint is ----

    static byte[] Bytes(ArmyPainterSchemeService svc, ArmyPainterSchemeData scheme)
    {
        var raw = svc.GetCompressedSchemeAsBytes(scheme);
        if (raw == null) return null;
        var b = new byte[raw.Length];
        for (int i = 0; i < b.Length; i++) b[i] = raw[i];
        return b;
    }

    static ArmyPainterSchemeData Read(ArmyPainterSchemeService svc, byte[] b)
    {
        var raw = new Il2CppStructArray<byte>(b.Length);
        for (int i = 0; i < b.Length; i++) raw[i] = b[i];
        return svc.GetDecompressedArmyPainterScheme(raw);
    }

    static bool Same(byte[] a, byte[] b) => a != null && b != null && a.AsSpan().SequenceEqual(b);

    // The working scheme as checkpoint bytes, or null (with the reason logged) when the round trip fails.
    static byte[] Take(string why)
    {
        var v = Vm;
        var svc = v?._armyPainterSchemeService;
        var scheme = Bulk.Adv?._workingScheme;
        if (svc == null || scheme == null) return null;
        var t = Stopwatch.StartNew();
        long before = GC.GetTotalMemory(false);
        var b = Bytes(svc, scheme);
        long took = t.ElapsedTicks;
        var back = b == null ? null : Read(svc, b);
        var again = back == null ? null : Bytes(svc, back);
        if (!Same(b, again))
        {
            Plugin.L.LogWarning($"checkpoint ({why}) refused: the scheme did not read back the same ({b?.Length ?? 0} and {again?.Length ?? 0} bytes)");
            return null;
        }
        Plugin.L.LogInfo($"checkpoint ({why}): {b.Length} bytes, copy {took * 1000.0 / Stopwatch.Frequency:0.0} ms, round trip {t.Elapsed.TotalMilliseconds:0.0} ms, managed memory {(GC.GetTotalMemory(false) - before) / 1024} KB");
        return b;
    }

    // ---- keeping ----

    // Watches for the end of the editing session or a different scheme. Called every painter frame.
    internal static void Watch()
    {
        var v = Vm;
        var scheme = v?._workingScheme;
        bool editing = v != null && v._inEditMode && scheme != null;
        if (!editing) { if (slots.Count > 0 || schemePtr != default) Clear("editing ended"); return; }
        if (scheme.Pointer != schemePtr)
        {
            if (schemePtr != default) Clear("another scheme");
            schemePtr = scheme.Pointer;
        }
    }

    internal static void Clear(string why)
    {
        if (slots.Count > 0) Plugin.L.LogInfo($"checkpoints dropped: {why}");
        slots.Clear();
        chosen = -1;
        schemePtr = default;
    }

    static string Clock() => DateTime.Now.ToString("HH:mm");

    static void Keep()
    {
        bool replacing = slots.Full;
        var b = Take("yours");
        if (b == null) { Bulk.Show("Could not keep a checkpoint. Details are in the log."); return; }
        int at = slots.Keep(b, DateTime.Now.Ticks);
        Bulk.Show(replacing ? $"Kept as checkpoint {at + 1}, replacing the oldest" : $"Kept as checkpoint {at + 1}");
    }

    // Before one of this mod's bulk actions. Never stops the action: a failed copy is only logged.
    internal static void Auto(string what)
    {
        if (keepingAuto || Vm == null || Bulk.Adv?._workingScheme == null) return;
        keepingAuto = true;
        try
        {
            var b = Take(what);
            if (b != null) slots.KeepAuto(b, $"before {what}", DateTime.Now.Ticks);
        }
        catch (Exception e) { Plugin.L.LogError($"automatic checkpoint before {what} failed: {e}"); }
        finally { keepingAuto = false; }
    }

    // ---- restoring ----

    // Restoring a checkpoint first keeps the scheme as it is (refused if that copy fails, since the restore
    // could then not be taken back). When the restored scheme does not write back the same as the checkpoint,
    // the state from before is put back the same way and the restore is called off.
    // A successful restore also resets the game's undo to one step, the restored scheme: the game's revert
    // copies values into the styles that exist and cannot bring back a style the restore removed, so an
    // older step could leave parts on a missing style. The automatic checkpoint is what takes a restore back.
    static void Restore(CheckpointSlots<byte[]>.Entry e)
    {
        var v = Vm;
        var svc = v?._armyPainterSchemeService;
        var adv = Bulk.Adv;
        var working = adv?._workingScheme;
        if (svc == null || working == null) return;
        string name = e.Auto ? $"the checkpoint taken {e.Label}" : $"checkpoint {e.Number}";
        chosen = -1;
        if (Read(svc, e.Value) == null) { Bulk.Show("That checkpoint could not be read"); return; }
        var before = Take("restore");
        if (before == null) { Bulk.Show("Could not keep the scheme as it is, so nothing was restored. Details are in the log."); return; }
        slots.KeepAuto(before, "before restore", DateTime.Now.Ticks);
        if (Apply(v, svc, working, e.Value))
        {
            adv.RevertUtil?.ClearQueue();
            adv.RevertUtil?.QueueSnapshot(working);
            Bulk.Show($"Restored {name}. To take it back, restore the checkpoint taken before restore. Undo starts again from here.");
            Plugin.L.LogInfo($"checkpoint restored: {name}; game undo reset to the restored scheme");
            return;
        }
        Plugin.L.LogWarning($"checkpoint restore of {name} called off: the scheme written again differs from the checkpoint");
        bool back = Apply(v, svc, working, before);
        Bulk.Show(back ? $"Could not restore {name} exactly, so the scheme was put back as it was. Details are in the log."
                       : $"Could not restore {name} exactly, and putting the scheme back did not match exactly either. Details are in the log.");
        if (!back) Plugin.L.LogWarning("putting the scheme back after the failed restore did not match exactly either");
    }

    // Copies checkpoint bytes into the working scheme and refreshes the painter; true when the result writes
    // back byte for byte the same (with the current name kept).
    static bool Apply(ArmyPainterViewModel v, ArmyPainterSchemeService svc, ArmyPainterSchemeData working, byte[] bytes)
    {
        var src = Read(svc, bytes);
        if (src == null) return false;
        // What names the scheme stays as it is now: the checkpoint holds the same scheme.
        src._Identifier_k__BackingField = working._Identifier_k__BackingField;
        src._ShortId_k__BackingField = working._ShortId_k__BackingField;
        src._Title_k__BackingField = working._Title_k__BackingField;
        src._BasedOnScheme_k__BackingField = working._BasedOnScheme_k__BackingField;
        src._ThumbnailModelIdentifier_k__BackingField = working._ThumbnailModelIdentifier_k__BackingField;
        src._ThumbnailVariantIdentifier_k__BackingField = working._ThumbnailVariantIdentifier_k__BackingField;
        working.CopyScheme(src);
        SchemeStyles.CopyRestAll(src, working);
        v.OnRevert(new ArmyPainterRevertedMessage(v, src));
        SchemeStyles.CopyRestAll(src, working); // the refresh copies the styles once more
        Bulk.Adv?.SlotsModule?._setPreviewDirtyAction?.Invoke();
        Hover.Clear();
        Panel.Rebase();
        SchemeStyles.Forget(); // the import undo points at styles that were just replaced
        return Same(Bytes(svc, working), Bytes(svc, src));
    }

    // ---- input ----

    internal static void Poll(Keyboard kb)
    {
        if (!Panel.Gate()) return;
        if (StyleJumpBehaviour.Pressed(kb, Plugin.CheckpointKey.Value)) Tools.Toggle(Tool.Checkpoints);
        if (!Visible || lastSh <= 0 || !StyleJumpBehaviour.MouseScreen(out var p)) return;
        var pos = new Vector2 { x = p.x, y = lastSh - p.y };
        if (!box.Contains(pos) || Tools.MenuOver()) return;
        PaintList.LeaveModel();
        if (Mouse._current_k__BackingField?._leftButton_k__BackingField?.wasPressedThisFrame != true) return;
        PaintList.TakeClick();
        Tools.MouseUsed();
        for (int i = 0; i < Tools.Items.Count; i++)
            if (Tools.Items[i].Owner == Tool.Checkpoints && Tools.Items[i].R.Contains(pos)) { Tools.Items[i].Enter(); return; }
    }

    internal static bool Over()
    {
        if (!Visible || lastSh <= 0 || !Panel.Gate() || !StyleJumpBehaviour.MouseScreen(out var p)) return false;
        return box.Contains(new Vector2 { x = p.x, y = lastSh - p.y });
    }

    // ---- layout and drawing ----

    static Rect box, keepR, restoreR, closeR;
    static float lastSh;

    internal static void Draw(float sw, float sh)
    {
        if (!Visible || !Panel.Gate()) return;
        var font = Panel.TextFont();
        int size = Panel.TextSize(font);
        float row = MathF.Ceiling(size * 1.8f), pad = MathF.Ceiling(size * 0.7f), b = row - 4, textH = MathF.Ceiling(size * 1.4f);
        float Wide(string s) => StyleJumpBehaviour.Measure(font, s, size, FontStyle.Normal);
        var all = slots.All();
        int lines = Math.Max(1, all.Count);
        float w = size * 26f, h = 2 * pad + (3 + lines) * row;
        var (x, y) = DockMath.Tool(sw, sh, w, h, PaintList.Drawn, PaintList.Box.x, pad, Plugin.ToolX.Value, Plugin.ToolY.Value);
        box = new Rect(x, y, w, h);
        lastSh = sh;
        float Mid(float ry) => ry + (row - textH) / 2;
        Panel.Shade(box, 5);
        GUI.Label(new Rect(x + pad, Mid(y + pad), w - 2 * pad, textH), "CHECKPOINTS");
        closeR = new Rect(x + w - pad - b, y + pad + 2, b, b);
        Panel.Button(closeR, "x", font, size);
        Tools.Add(Tool.Checkpoints, closeR, () => Tools.Toggle(Tool.Checkpoints));
        float first = y + pad + row;
        if (all.Count == 0) GUI.Label(new Rect(x + pad, Mid(first), w - 2 * pad, textH), "None kept yet");
        for (int i = 0; i < all.Count; i++)
        {
            var e = all[i];
            var r = new Rect(x + pad / 2, first + i * row, w - pad, row);
            if (i == chosen) Panel.Shade(r, 3);
            string when = new DateTime(e.Time).ToString("HH:mm");
            string text = e.Auto ? $"{e.Label}, auto {when}" : $"{e.Label}, yours {when}";
            GUI.Label(new Rect(x + pad, Mid(r.y), w - 2 * pad, textH), ListMath.Fit((i == chosen ? "> " : "") + text, w - 2 * pad, Wide));
            int k = i;
            Tools.Add(Tool.Checkpoints, r, () => chosen = chosen == k ? -1 : k);
        }
        float foot = first + lines * row + 2;
        float half = (w - 3 * pad) / 2;
        keepR = new Rect(x + pad, foot, half, b);
        restoreR = new Rect(keepR.xMax + pad, foot, half, b);
        Panel.Button(keepR, "Keep checkpoint", font, size);
        Tools.Add(Tool.Checkpoints, keepR, Keep);
        Panel.Button(restoreR, "Restore", font, size);
        Tools.Add(Tool.Checkpoints, restoreR, () => { if (chosen >= 0 && chosen < all.Count) Restore(all[chosen]); else Bulk.Show("Pick a checkpoint first"); });
        GUI.Label(new Rect(x + pad, Mid(foot + row), w - 2 * pad, textH), ListMath.Fit("Kept until you save, discard or leave", w - 2 * pad, Wide));
    }
}

// Save and Discard end the session the checkpoints belong to.
[HarmonyPatch(typeof(ArmyPainterViewModel), nameof(ArmyPainterViewModel.SaveScheme))]
static class DropCheckpointsOnSave { static void Postfix() { try { Checkpoints.Clear("saved"); } catch { } } }

[HarmonyPatch(typeof(ArmyPainterViewModel), nameof(ArmyPainterViewModel.CancelEditingMode))]
static class DropCheckpointsOnDiscard { static void Postfix() { try { Checkpoints.Clear("discarded"); } catch { } } }
