// The small button beside the game's menu button.
// Letters instead of a picture: they need nothing from the game but its font.
using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Dow4Shared
{
    internal sealed class DockButton
    {
        static readonly Color Face = new Color(.07f, .08f, .10f, .95f), Over = new Color(.16f, .19f, .23f, 1f), Edge = new Color(.55f, .47f, .30f);
        static readonly Vector2 Corner = new Vector2(1f, 1f);
        readonly RectTransform rect, tip;
        readonly Image face;
        readonly Button button;
        readonly TextMeshProUGUI letters, tipText;
        string says = "";
        bool lit;

        internal DockButton(RectTransform root, string text, TMP_FontAsset heading, TMP_FontAsset body, Action click)
        {
            const float s = DockBoard.Size;
            rect = Box(root, text + " button", s, s);
            face = rect.gameObject.AddComponent<Image>();
            button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            button.navigation = new Navigation { mode = Navigation.Mode.None }; // keys stay with the game
            button.onClick.AddListener((UnityAction)click);
            foreach (var (x, y, w, h) in new[] { (0f, s / 2 - 1, s, 2f), (0f, 1 - s / 2, s, 2f), (1 - s / 2, 0f, 2f, s - 4), (s / 2 - 1, 0f, 2f, s - 4) })
            {
                var line = Box(rect, "edge", w, h); line.anchoredPosition = new Vector2(x, y);
                line.anchorMin = line.anchorMax = new Vector2(.5f, .5f);
                var image = line.gameObject.AddComponent<Image>(); image.color = Edge; image.raycastTarget = false;
            }
            letters = Text(rect, s - 4, s - 4, 20, heading); letters.text = text;
            tip = Box(root, text + " tip", 100, 28);
            var back = tip.gameObject.AddComponent<Image>(); back.color = new Color(.035f, .045f, .058f, .96f); back.raycastTarget = false;
            tipText = Text(tip, 100, 28, 17, body); tipText.color = new Color(.92f, .91f, .87f);
            Show(false, default, default, "", false);
        }

        // lit: something waits for the player, so the face and the letters trade colours.
        internal void Show(bool on, (float X, float Y) at, Color ink, string hover, bool ready)
        {
            if (rect.gameObject.activeSelf != on) rect.gameObject.SetActive(on);
            if (!on) { if (tip.gameObject.activeSelf) tip.gameObject.SetActive(false); return; }
            rect.anchoredPosition = new Vector2(at.X, at.Y);
            lit = ready;
            letters.color = ready ? Face : ink;
            face.color = ready ? ink : Face;
            if (hover != says)
            {
                says = hover; tipText.text = hover;
                float w = tipText.GetPreferredValues(hover).x + 20;
                tip.sizeDelta = new Vector2(w, 28); tipText.rectTransform.sizeDelta = new Vector2(w, 28);
            }
            tip.anchoredPosition = new Vector2(at.X + DockBoard.Size / 2 - tip.sizeDelta.x / 2, at.Y - DockBoard.Size / 2 - 18);
        }

        // Every frame.
        internal void Hover()
        {
            bool over = rect.gameObject.activeSelf && button.isPointerInside;
            if (tip.gameObject.activeSelf == over) return;
            tip.gameObject.SetActive(over);
            if (!lit) face.color = over ? Over : Face;
        }

        static TextMeshProUGUI Text(RectTransform parent, float w, float h, float size, TMP_FontAsset font)
        {
            var box = Box(parent, "text", w, h);
            box.anchorMin = box.anchorMax = new Vector2(.5f, .5f);
            var t = box.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.fontSize = size; t.alignment = TextAlignmentOptions.Center; t.raycastTarget = false; t.richText = false;
            t.enableWordWrapping = false; t.overflowMode = TextOverflowModes.Overflow;
            return t;
        }

        static RectTransform Box(RectTransform parent, string name, float w, float h)
        {
            var r = new GameObject(name, new Il2CppSystem.Type[] { Il2CppInterop.Runtime.Il2CppType.Of<RectTransform>() }).GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = Corner;
            r.pivot = new Vector2(.5f, .5f);
            r.sizeDelta = new Vector2(w, h);
            r.anchoredPosition = new Vector2(0, 0);
            return r;
        }
    }
}
