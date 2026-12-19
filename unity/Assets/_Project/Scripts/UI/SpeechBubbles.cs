using System.Collections.Generic;
using Nendo.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Nendo.UI
{
    /// <summary>
    /// 村人の吹き出し（T-113、UI の画面 S2c、モックの部品カタログ「村人の吹き出し」）。
    /// 頭の上に、しっぽで指す。名前札（濃い粘土色に白い文字）、文は3行まで（28px 以上）、続きのページがあると右下に ▼。
    /// 出るときと、ページが変わるときに、ぷくっと弾む。画面の外へははみ出さない。
    /// </summary>
    public class SpeechBubbles : MonoBehaviour
    {
        public Camera Cam;
        const float TextSize = 30f, MaxTextWidth = 560f, PadX = 34f, PadY = 26f, K = 0.5f;
        static readonly Vector4 PlatePad = new Vector4(24, 22, 0, 10);   // 板の画像の、見える板のまわりの余白

        class Bubble
        {
            public Villager Who;
            public RectTransform Root, Body;
            public Image Plate, Tag, Tail, More;
            public TextMeshProUGUI Text, Name;
            public float Pop;
            public int Page = -1;
            public string Shown;
        }

        Canvas canvas;
        RectTransform canvasRect;
        readonly Dictionary<Villager, Bubble> bubbles = new Dictionary<Villager, Bubble>();

        public int ShowingCount { get; private set; }
        public string TextOf(Villager v) => bubbles.TryGetValue(v, out var b) && b.Root.gameObject.activeSelf ? b.Text.text : null;
        public bool MoreShown(Villager v) => bubbles.TryGetValue(v, out var b) && b.Root.gameObject.activeSelf && b.More.gameObject.activeSelf;
        public int LineCount(Villager v) => bubbles.TryGetValue(v, out var b) && b.Root.gameObject.activeSelf ? b.Text.textInfo.lineCount : 0;

        void Start()
        {
            canvas = UiKit.MakeCanvas(transform, "BubbleCanvas", 70);
            canvasRect = (RectTransform)canvas.transform;
        }

        Bubble Make(Villager v)
        {
            var b = new Bubble { Who = v };
            b.Root = UiKit.Group(canvas.transform, "Bubble_" + v.Id, new Vector2(0.5f, 0.5f), Vector2.zero);
            b.Body = UiKit.Group(b.Root, "Body", new Vector2(0.5f, 0.5f), Vector2.zero);
            b.Body.pivot = new Vector2(0, 0);
            b.Plate = UiKit.Sliced(b.Body, "Plate", "plate_bubble", Vector2.zero, new Vector2(300, 120), K, PlatePad);
            // しっぽ：先が (0,0)（頭）。上の辺が板の下の縁にかぶさって、つながって見える
            b.Tail = UiKit.Img(b.Root, "Tail", "bubble_tail", new Vector2(16f, 23.5f), new Vector2(64, 64));
            b.Text = UiKit.Text(b.Body, "Text", "", TextSize, UiKit.Ink, bold: false);
            b.Text.rectTransform.pivot = new Vector2(0, 1);
            b.Text.alignment = TextAlignmentOptions.TopLeft;
            b.Text.lineSpacing = 6f;
            b.Tag = UiKit.Sliced(b.Body, "Tag", "plate_tag", Vector2.zero, new Vector2(100, 46), 0.34f, PlatePad);
            b.Name = UiKit.Text(b.Body, "Name", "", 26f, Color.white);
            b.Name.alignment = TextAlignmentOptions.Center;
            b.Name.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            b.More = UiKit.Img(b.Body, "More", "ui_more", Vector2.zero, new Vector2(40, 40));
            b.Root.gameObject.SetActive(false);
            return b;
        }

        void LateUpdate()
        {
            if (canvas == null) return;
            canvas.enabled = GameFlow.State != FlowState.Title;
            var cam = Cam != null ? Cam : Camera.main;
            ShowingCount = 0;
            foreach (var v in Villager.All)
            {
                if (!bubbles.TryGetValue(v, out var b)) bubbles[v] = b = Make(v);
                string text = v.PageText;
                bool show = text != null && cam != null;
                Vector2 local = Vector2.zero;
                if (show)
                {
                    var sp = cam.WorldToScreenPoint(v.HeadPosition);
                    show = sp.z > 0.1f;
                    var uiCam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
                    if (show) RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, sp, uiCam, out local);
                }
                if (b.Root.gameObject.activeSelf != show)
                {
                    b.Root.gameObject.SetActive(show);
                    if (show) { b.Pop = 1f; b.Page = -1; }
                }
                if (!show) continue;
                ShowingCount++;
                if (b.Page != v.Logic.Page || b.Shown != text)
                {
                    if (b.Page >= 0) b.Pop = Mathf.Max(b.Pop, 0.6f);
                    b.Page = v.Logic.Page;
                    b.Shown = text;
                    Layout(b, text, v.NameText);
                }
                b.More.gameObject.SetActive(v.HasMore);
                // 画面の外へはみ出さない（体の大きさぶん内側へ）
                var half = canvasRect.rect.size * 0.5f;
                var size = b.Body.sizeDelta;
                float bodyLeft = b.Body.anchoredPosition.x, bodyBottom = b.Body.anchoredPosition.y;
                local.x = Mathf.Clamp(local.x, -half.x + 20f - bodyLeft, half.x - 20f - bodyLeft - size.x);
                local.y = Mathf.Clamp(local.y, -half.y + 20f, half.y - 30f - bodyBottom - size.y - 40f);
                b.Root.anchoredPosition = local;
                b.Pop = Mathf.Max(0, b.Pop - Time.unscaledDeltaTime * 5f);
                float s = 1f + 0.12f * Mathf.Sin(b.Pop * Mathf.PI) - 0.25f * b.Pop * b.Pop;
                b.Root.localScale = Vector3.one * s;
            }
            // いなくなった村人の吹き出しを片付ける
            if (bubbles.Count > Villager.All.Count)
            {
                var gone = new List<Villager>();
                foreach (var kv in bubbles) if (kv.Key == null || !Villager.All.Contains(kv.Key)) gone.Add(kv.Key);
                foreach (var g in gone) { if (bubbles[g].Root != null) Destroy(bubbles[g].Root.gameObject); bubbles.Remove(g); }
            }
        }

        void Layout(Bubble b, string text, string name)
        {
            b.Text.text = text;
            var pref = b.Text.GetPreferredValues(text, MaxTextWidth, 0);
            float w = Mathf.Max(pref.x + PadX * 2, 220f);   // 行は文の表で区切ってある（長さはテストで確かめる）
            float h = pref.y + PadY * 2 + 8f;
            // 体の左下（しっぽの上）。しっぽは板の左から 3割ほどの所
            float left = -Mathf.Min(w * 0.3f, 90f), bottom = 23.5f + 29f * 0.25f * 4f - 8f;   // しっぽの上の辺 − かぶせる分
            b.Body.anchoredPosition = new Vector2(left, bottom);
            b.Body.sizeDelta = new Vector2(w, h);
            UiKit.Place(b.Plate, new Vector2(0, h), new Vector2(w, h), K, PlatePad);
            b.Text.rectTransform.sizeDelta = new Vector2(w - PadX * 2, h - PadY * 2);
            b.Text.rectTransform.anchorMin = b.Text.rectTransform.anchorMax = new Vector2(0, 0);
            b.Text.rectTransform.anchoredPosition = new Vector2(PadX, h - PadY + 4f);
            b.Name.text = name;
            float nw = b.Name.GetPreferredValues(name).x + 40f;
            UiKit.Place(b.Tag, new Vector2(22f, h + 30f), new Vector2(nw, 50f), 0.34f, PlatePad);
            b.Tag.rectTransform.anchorMin = b.Tag.rectTransform.anchorMax = new Vector2(0, 0);
            b.Plate.rectTransform.anchorMin = b.Plate.rectTransform.anchorMax = new Vector2(0, 0);
            b.Name.rectTransform.anchorMin = b.Name.rectTransform.anchorMax = new Vector2(0, 0);
            b.Name.rectTransform.sizeDelta = new Vector2(nw, 40f);
            b.Name.rectTransform.anchoredPosition = new Vector2(22f + nw * 0.5f, h + 5f);
            b.More.rectTransform.anchorMin = b.More.rectTransform.anchorMax = new Vector2(0, 0);
            b.More.rectTransform.anchoredPosition = new Vector2(w - 30f, 26f);
            b.Text.ForceMeshUpdate();
        }

        /// <summary>場面ができるたびに UiAttach から呼ぶ（本物の操作のときだけ）。</summary>
        public static void AutoAttach()
        {
            if (SimLoop.Instance == null || !(SimLoop.Instance.Source is LiveInput)) return;
            new GameObject("SpeechBubbles").AddComponent<SpeechBubbles>();
        }
    }
}
