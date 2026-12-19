using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Nendo.UI
{
    /// <summary>
    /// UI の部品を作る道具（T-112）。見た目の決まりは Docs/UI_SPEC.md「A 粘土プレート風」。
    /// 画像は Resources/UI（tools/ui/make_sprites.py がモックと同じ SVG から作る）、文字は M PLUS Rounded 1c（T-118）。
    /// 大きさはすべて基準 1920×1080 の px。
    /// </summary>
    public static class UiKit
    {
        public static readonly Color Ink = new Color32(0x3A, 0x2A, 0x20, 255);
        public static readonly Color Cream = new Color32(0xFF, 0xF3, 0xE2, 255);
        public static readonly Color Warn = new Color32(0xE5, 0x48, 0x2B, 255);
        public static readonly Color Gold = new Color32(0xFF, 0xD3, 0x6A, 255);

        static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();
        static TMP_FontAsset medium, bold;
        static Material outlineMat;

        public static Sprite S(string name)
        {
            if (!sprites.TryGetValue(name, out var s)) sprites[name] = s = Resources.Load<Sprite>("UI/" + name);
            return s;
        }

        public static TMP_FontAsset Medium => medium ? medium : medium = Resources.Load<TMP_FontAsset>("Fonts/Rounded_Medium SDF");
        public static TMP_FontAsset Bold => bold ? bold : bold = Resources.Load<TMP_FontAsset>("Fonts/Rounded_ExtraBold SDF");

        /// <summary>白い文字＋太いこげ茶の縁取り（板の外の数字）。</summary>
        public static Material OutlineMaterial
        {
            get
            {
                if (outlineMat != null || Bold == null) return outlineMat;
                outlineMat = new Material(Bold.material) { name = "Rounded_ExtraBold Outline" };
                outlineMat.EnableKeyword("OUTLINE_ON");
                outlineMat.SetColor("_OutlineColor", Ink);
                outlineMat.SetFloat("_OutlineWidth", 0.32f);
                outlineMat.SetFloat("_FaceDilate", 0.12f);
                outlineMat.EnableKeyword("UNDERLAY_ON");
                outlineMat.SetColor("_UnderlayColor", new Color(0.227f, 0.165f, 0.125f, 0.55f));
                outlineMat.SetFloat("_UnderlayOffsetY", -0.6f);
                return outlineMat;
            }
        }

        public static Canvas MakeCanvas(Transform parent, string name, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var c = go.AddComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay;
            c.sortingOrder = order;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1f;   // 高さに合わせる（スマホの操作と同じ）
            return c;
        }

        public static RectTransform Group(Transform parent, string name, Vector2 anchor, Vector2 pos)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = Vector2.zero;
            return rt;
        }

        public static Image Img(Transform parent, string name, string sprite, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite != null ? S(sprite) : null;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return img;
        }

        /// <summary>
        /// 丸い板（画像は 256px の中に、見える丸が 224px。上 22px・左 28px の余白に影が入る）。
        /// center と diameter は「見える丸」の位置と大きさ。
        /// </summary>
        public static Image Round(Transform parent, string name, string sprite, Vector2 center, float diameter)
        {
            float k = diameter / 224f;
            // 見える丸の中心は、画像の中心から右へ 12px・下へ 6px ずれている（影の分）
            return Img(parent, name, sprite, center + new Vector2(-12f * k, 6f * k), Vector2.one * 256f * k);
        }

        /// <summary>
        /// 横長の板（画像 384×192 の中に、見える板が 360×160。左 24px・上 22px）。9つに切って、横にのばす。
        /// rect は見える板の（左上 x, 左上 y［上が＋］, 幅, 高さ）。
        /// </summary>
        public static Image Pill(Transform parent, string name, string sprite, Vector2 leftTop, Vector2 size)
        {
            float k = size.y / 160f;
            var img = Img(parent, name, sprite, Vector2.zero, Vector2.zero);
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 1f / k;
            var rt = img.rectTransform;
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = leftTop + new Vector2(-24f * k, 22f * k);
            rt.sizeDelta = new Vector2(size.x + 24f * k, size.y + 32f * k);
            return img;
        }

        /// <summary>
        /// 9つに切った板を、見える板の（左上, 大きさ）で置く。k は縁の太さの倍率（画像の px → 画面の px）。
        /// pad は画像の中の、見える板のまわりの余白（左, 上, 右, 下）。
        /// </summary>
        public static Image Sliced(Transform parent, string name, string sprite, Vector2 leftTop, Vector2 size, float k, Vector4 pad)
        {
            var img = Img(parent, name, sprite, Vector2.zero, Vector2.zero);
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 1f / k;
            var rt = img.rectTransform;
            rt.pivot = new Vector2(0, 1);
            Place(img, leftTop, size, k, pad);
            return img;
        }

        public static void Place(Image img, Vector2 leftTop, Vector2 size, float k, Vector4 pad)
        {
            var rt = img.rectTransform;
            rt.anchoredPosition = leftTop + new Vector2(-pad.x * k, pad.y * k);
            rt.sizeDelta = new Vector2(size.x + (pad.x + pad.z) * k, size.y + (pad.y + pad.w) * k);
        }

        // ---- 言語を切りかえたら、文の表から読み直す文（T-115）
        static readonly List<(TMP_Text t, string key)> localized = new List<(TMP_Text, string)>();

        /// <summary>この文は文の表の key から読む（言語を切りかえると読み直す）。</summary>
        public static T Localize<T>(T t, string key) where T : TMP_Text
        {
            localized.Add((t, key));
            t.text = Nendo.Game.Tune.T(key);
            return t;
        }

        public static void RefreshTexts()
        {
            localized.RemoveAll(e => e.t == null);
            foreach (var e in localized) e.t.text = Nendo.Game.Tune.T(e.key);
        }

        /// <summary>横長の板を、まん中の位置で置く。</summary>
        public static Image PillAt(Transform parent, string name, string sprite, Vector2 center, Vector2 size) =>
            Pill(parent, name, sprite, center + new Vector2(-size.x * 0.5f, size.y * 0.5f), size);

        public static TextMeshProUGUI Text(Transform parent, string name, string text, float size, Color color, bool bold = true, bool outline = false)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<TextMeshProUGUI>();
            t.font = bold ? Bold : Medium;
            if (outline && OutlineMaterial != null) t.fontSharedMaterial = OutlineMaterial;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.enableWordWrapping = false;
            t.raycastTarget = false;
            t.alignment = TextAlignmentOptions.MidlineLeft;
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0, 0.5f);
            rt.sizeDelta = new Vector2(800, size * 1.4f);
            return t;
        }
    }
}
