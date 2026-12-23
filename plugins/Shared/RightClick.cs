// Right-click on the game's own upgrade, research and build buttons, with the glow the game draws round an
// ability on autocast. Each plugin says which buttons it answers for and what a click does.
// Evidence for the buttons and for what the game does with a right-click there: ADR 0019, 0.7.0.
// Only these methods are patched. ButtonBinding.DoUnbinding is an empty method the game shares with many
// others, so a patch on it would run for all of them; buttons that are gone are dropped in Paint instead.
using System;
using System.Collections.Generic;
using System.Linq;
using Assets.Code.UI.com.kingart.dow.ui.DataBindingItems.InGameHud.Upgrades;
using BepInEx.Logging;
using HarmonyLib;
using KingArt.UI.DataBindingItems.InGameHud;
using KingArt.UI.DataBindingItems.InGameHud.Construction;
using KingArt.UI.DataBindingItems.InGameHud.Research;
using KingArt.Ui.Public.MVVM;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Dow4Shared
{
    internal enum IconKind { Upgrade, Research, Build }

    // One button. Id is null on a slot that is empty and offers a choice. Slot is -1 where there is none.
    internal sealed class Icon { internal IconKind Kind; internal string Id, Title; internal int Entity = -1, Slot = -1; }

    // What a plugin makes of it. On: the glow shows.
    internal sealed class Answer { internal bool On; internal Action Flip; }

    internal static class RightClick
    {
        sealed class Glow { internal RectTransform On; internal GameObject Image; }

        static readonly Dictionary<IntPtr, AbstractBinding> buttons = new Dictionary<IntPtr, AbstractBinding>();
        static readonly Dictionary<IntPtr, Glow> glows = new Dictionary<IntPtr, Glow>();
        static ManualLogSource log;
        static Func<bool> ready, shows;
        static Func<Icon, Answer> look;
        static Material material;
        static float nextPaint, nextMaterial;
        static int pressed = -1; // frame of the last click: one button can carry two bindings
        static bool off, told; // off: the game's buttons could not be reached

        // ready: clicks count now. shows: the glow is wanted. look: null for a button that is none of its business.
        internal static void Install(Harmony harmony, ManualLogSource logger, Func<bool> isReady, Func<bool> showsGlow, Func<Icon, Answer> answer)
        {
            log = logger; ready = isReady; shows = showsGlow; look = answer;
            try
            {
                foreach (var type in new[] { typeof(ButtonBinding), typeof(ClickBinding) })
                {
                    harmony.Patch(AccessTools.DeclaredMethod(type, "OnPointerDown"), prefix: new HarmonyMethod(typeof(RightClick), nameof(Down)));
                    harmony.Patch(AccessTools.DeclaredMethod(type, "OnPointerUp"), prefix: new HarmonyMethod(typeof(RightClick), nameof(Up)));
                    harmony.Patch(AccessTools.DeclaredMethod(type, "DoBinding"), postfix: new HarmonyMethod(typeof(RightClick), nameof(Bound)));
                }
            }
            catch (Exception e) { off = true; log.LogWarning($"right-click on buttons is off, the rest works: {e.GetType().Name}: {e.Message}"); }
        }

        static void Bound(AbstractBinding __instance)
        {
            if (off) return;
            try { if (Kind(__instance.Target)) buttons[__instance.Pointer] = __instance; }
            catch (Exception e) { Trouble(e); }
        }

        // One odd button must not cost the others.
        static void Trouble(Exception e) { if (!told) { told = true; log.LogWarning($"a button could not be read (logged once): {e}"); } }

        static bool Down(AbstractBinding __instance, PointerEventData __0) => !Takes(__instance, __0, true);
        static bool Up(AbstractBinding __instance, PointerEventData __0) => !Takes(__instance, __0, false);

        // True when the click was for this plugin, so the game leaves it alone.
        static bool Takes(AbstractBinding binding, PointerEventData data, bool press)
        {
            if (off) return false;
            try
            {
                if (data == null || data.button != PointerEventData.InputButton.Right || !ready()) return false;
                var icon = Read(binding.Target);
                var answer = icon == null ? null : look(icon);
                if (answer == null) return false;
                if (press && pressed != Time.frameCount) { pressed = Time.frameCount; answer.Flip(); nextPaint = 0; }
                return true;
            }
            catch (Exception e) { Trouble(e); return false; }
        }

        // By type only: what the button stands for is often filled in after it is bound.
        static bool Kind(Il2CppSystem.Object target) => target != null && (target.TryCast<UpgradeSlotItemViewModel>() != null || target.TryCast<UpgradeItemViewModel>() != null
            || target.TryCast<StructureUpgradeSlotViewModel>() != null || target.TryCast<ResearchItemViewModel>() != null || target.TryCast<ConstructionItemViewModel>() != null);

        // Abilities are left out: the game has its own right-click there, for autocast.
        static Icon Read(Il2CppSystem.Object target)
        {
            if (target == null) return null;
            if (target.TryCast<ResearchItemViewModel>() is { } r)
                return Named(new Icon { Kind = IconKind.Research, Id = r.ResearchIdentifier, Entity = r._entityId, Title = r._tooltipTitle });
            if (target.TryCast<ConstructionItemViewModel>() is { } c) return Named(new Icon { Kind = IconKind.Build, Id = c.Identifier });
            if (target.TryCast<StructureAbilityUpgradeSlotViewModel>() != null || target.TryCast<AbilityUpgradeSlotItemViewModel>() != null) return null;
            if (target.TryCast<StructureUpgradeSlotViewModel>() is { } s)
                return s._upgradeSlotActor is { } at ? Named(new Icon { Id = s.UpgradeIdentifier, Entity = s._entityId, Slot = at.Id, Title = s._tooltipTitle }) : null;
            if (target.TryCast<UpgradeItemViewModel>() is { } o)
                return o.SlotItemViewModel != null && o.GetTargetSlot() is { } of ? Named(new Icon { Id = o.UpgradeIdentifier, Entity = o._entityId, Slot = of.Id, Title = o._tooltipTitle }) : null;
            if (target.TryCast<SingleUpgradeSlotItemViewModel>() is { IsAbility: true }) return null;
            if (target.TryCast<UpgradeSlotItemViewModel>() is not { _slotActor: { } slot } u) return null;
            string id = slot.SlottedUpgrade;
            if (string.IsNullOrEmpty(id))
            {
                id = null;
                foreach (var option in slot.UpgradeOptions)
                {
                    if (id != null && id != option.Identifier) { id = null; break; } // a choice
                    id = option.Identifier;
                }
            }
            return new Icon { Id = id, Entity = u.EntityId, Slot = slot.Id, Title = u._tooltipTitle };
        }

        static Icon Named(Icon icon) => string.IsNullOrEmpty(icon.Id) ? null : icon;

        // Every frame; looks five times a second, also while paused.
        internal static void Update()
        {
            if (off || Time.unscaledTime < nextPaint) return;
            nextPaint = Time.unscaledTime + .2f;
            try { Paint(); }
            catch (Exception e) { off = true; log.LogWarning($"right-click on buttons is off: {e}"); Clear(); }
        }

        static void Paint()
        {
            var lit = new Dictionary<IntPtr, RectTransform>();
            bool show = shows() && ready();
            foreach (var (key, button) in buttons.ToArray())
            {
                if (button == null) { buttons.Remove(key); continue; }
                try
                {
                    if (!show || !button.gameObject.activeInHierarchy || button.TryCast<ButtonBinding>()?.MethodName == "RemoveUpgrade") continue;
                    var icon = Read(button.Target);
                    if (icon != null && look(icon) is { On: true } && button.transform.TryCast<RectTransform>() is { } rect) lit[rect.Pointer] = rect;
                }
                catch (Exception e) { buttons.Remove(key); Trouble(e); }
            }
            foreach (var (key, glow) in glows.ToArray())
            {
                if (glow.On == null || glow.Image == null) glows.Remove(key); // the button is gone, and its glow with it
                else if (glow.Image.activeSelf != lit.ContainsKey(key)) glow.Image.SetActive(lit.ContainsKey(key));
            }
            foreach (var (key, rect) in lit)
                if (!glows.ContainsKey(key) && Draw(rect) is { } image) glows[key] = new Glow { On = rect, Image = image };
        }

        // The material the game's own autocast glow uses, so both look the same and move in step.
        static Material Find()
        {
            if (material != null || Time.unscaledTime < nextMaterial) return material;
            nextMaterial = Time.unscaledTime + 2f;
            foreach (var m in Resources.FindObjectsOfTypeAll<Material>()) if (m != null && m.name == "UI_Autocast_Active_Variant") return material = m;
            return null;
        }

        static GameObject Draw(RectTransform button)
        {
            var look = Find();
            if (look == null) return null;
            var node = new GameObject("Automation glow", new Il2CppSystem.Type[] { Il2CppInterop.Runtime.Il2CppType.Of<RectTransform>() }) { layer = button.gameObject.layer };
            var rect = node.GetComponent<RectTransform>();
            rect.SetParent(button, false);
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.sizeDelta = rect.anchoredPosition = Vector2.zero;
            var image = node.AddComponent<Image>();
            image.material = look;
            image.raycastTarget = false;
            node.AddComponent<LayoutElement>().ignoreLayout = true;
            return node;
        }

        static void Clear()
        {
            foreach (var glow in glows.Values) if (glow.Image != null) UnityEngine.Object.Destroy(glow.Image);
            glows.Clear(); buttons.Clear();
        }
    }
}
