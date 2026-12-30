using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RecreRider
{
    /// <summary>Bouton tactile maintenu, multipoint.</summary>
    public class Hold : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler
    {
        public bool Down, Slide; public Action Pressed; int id = -99;
        public void OnPointerDown(PointerEventData e) { Down = true; id = e.pointerId; Pressed?.Invoke(); transform.localScale = Vector3.one * .92f; }
        public void OnPointerUp(PointerEventData e) { if (e.pointerId == id) Off(); }
        /// <summary>Le pouce peut glisser d'une flèche à l'autre sans se lever.</summary>
        public void OnPointerEnter(PointerEventData e) { if (Slide && !Down && Input.touchCount > 0) { Down = true; id = e.pointerId; transform.localScale = Vector3.one * .92f; } }
        public void OnPointerExit(PointerEventData e) { if (e.pointerId == id) Off(); }
        void OnDisable() => Off();
        void Off() { Down = false; id = -99; transform.localScale = Vector3.one; }
    }

    /// <summary>Petite boîte à outils pour construire l'interface en code.</summary>
    public static class Ui
    {
        public static readonly Color Ink = new Color(.07f, .09f, .20f), Paper = new Color(.96f, .93f, .85f), Gold = new Color(1, .82f, .25f), Orange = new Color(1, .42f, .16f);
        static Sprite round, disc;
        static Sprite Make(int radius) { const int n = 64; var t = new Texture2D(n, n, TextureFormat.RGBA32, false); for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { float dx = Mathf.Max(0, Mathf.Abs(x - 31.5f) - (31.5f - radius)), dy = Mathf.Max(0, Mathf.Abs(y - 31.5f) - (31.5f - radius)); t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + .5f))); } t.Apply(); return Sprite.Create(t, new Rect(0, 0, n, n), Vector2.one * .5f, 100, 0, SpriteMeshType.FullRect, Vector4.one * (radius < 31 ? radius : 0)); }
        public static Sprite Round => round ? round : round = Make(14);
        public static Sprite Disc => disc ? disc : disc = Make(31);
        public static RectTransform Rect(string n, Transform p, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size) { var g = new GameObject(n, typeof(RectTransform)); var r = (RectTransform)g.transform; r.SetParent(p, false); r.anchorMin = r.anchorMax = anchor; r.pivot = pivot; r.anchoredPosition = pos; r.sizeDelta = size; return r; }
        public static RectTransform Full(string n, Transform p) { var r = Rect(n, p, Vector2.zero, Vector2.one * .5f, Vector2.zero, Vector2.zero); r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; return r; }
        public static Image Box(RectTransform r, Color c, bool disc = false) { var i = r.gameObject.AddComponent<Image>(); i.sprite = disc ? Disc : Round; i.type = disc ? Image.Type.Simple : Image.Type.Sliced; i.color = c; return i; }
        public static Text Txt(RectTransform r, string s, int size, Color c, TextAnchor a = TextAnchor.MiddleCenter, bool shadow = false) { var t = r.gameObject.AddComponent<Text>(); t.font = World.GameFont; t.text = s; t.fontSize = size; t.color = c; t.alignment = a; t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; if (shadow) { var o = r.gameObject.AddComponent<Shadow>(); o.effectColor = new Color(0, 0, 0, .55f); o.effectDistance = new Vector2(2, -3); } return t; }
        public static Button Btn(Transform p, string s, Vector2 anchor, Vector2 pos, Vector2 size, Color bg, Color fg, int font, Action click) { var r = Rect(s, p, anchor, Vector2.one * .5f, pos, size); Box(r, bg); var b = r.gameObject.AddComponent<Button>(); b.onClick.AddListener(() => click()); Txt(Full("t", r), s, font, fg); return b; }
        public static Hold Pad(Transform p, string s, Vector2 anchor, Vector2 pos, float size, Color bg, Color fg, int font) { var r = Rect(s, p, anchor, Vector2.one * .5f, pos, Vector2.one * size); Box(r, bg, true); Txt(Full("t", r), s, font, fg); return r.gameObject.AddComponent<Hold>(); }
    }
}
