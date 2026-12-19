using System.Collections.Generic;
using Nendo.Core;
using Nendo.Game;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

namespace Nendo.UI
{
    /// <summary>
    /// スマホの操作（T-008、R-UX-02, 10、設計 4）。
    /// 左半分：触れた所が中心になるスティック。右半分：なぞって見回す。
    /// 右下：使う・こねる・ジャンプ。右上：メニュー。こねるを押したまま指をすべらせると型を選ぶ。
    /// 見た目は HUD のモックと同じ粘土の板とアイコン（T-112）。メニューのボタンは HUD が出す。
    /// </summary>
    public class TouchControls : MonoBehaviour
    {
        public LiveInput Live;
        public bool ForceVisible;            // テストや、PC で確かめるとき
        public float LookPixelsToInput = 3f; // SPEC-QUESTION: Q004 指で見回す速さ（仕様にない。仮の値）

        class Finger { public TouchZone Zone; public Vector2 Start; public Vector2 Last; }
        readonly Dictionary<int, Finger> fingers = new Dictionary<int, Finger>();
        readonly Dictionary<TouchZone, Image> buttonImages = new Dictionary<TouchZone, Image>();
        Canvas canvas;
        RectTransform stickBase, stickKnob;
        internal static Sprite circle, ring;

        // WebGL では最初に触るまで Touchscreen ができないことがあるので、ボタンを出すかどうかは端末の種類で決める
        public static bool ShouldShow() => Application.isMobilePlatform;

        void Start()
        {
            if (Live == null && SimLoop.Instance != null) Live = SimLoop.Instance.Source as LiveInput;
            BuildCanvas();
            canvas.enabled = ForceVisible || ShouldShow();
        }

        void Update()
        {
            if (Live == null) return;
            if ((!ForceVisible && !ShouldShow()) || GameFlow.State != FlowState.Playing) { if (canvas.enabled) canvas.enabled = false; return; }   // タイトルとメニューの間も出さない
            canvas.enabled = true;
            var ts = Touchscreen.current;
            Vector2 move = Vector2.zero;
            int held = 0;
            var seen = new HashSet<int>();
            if (ts != null)
            {
                foreach (TouchControl t in ts.touches)
                {
                    bool tapOnly = !t.press.isPressed && t.press.wasPressedThisFrame; // 1フレームの間に押して離した
                    if (!t.press.isPressed && !tapOnly) continue;
                    int id = t.touchId.ReadValue();
                    if (tapOnly)
                    {
                        var p0 = t.position.ReadValue();
                        Live.TouchTapped |= (int)TouchLayout.ToButton(TouchLayout.Classify(p0.x, p0.y, Screen.width, Screen.height));
                        continue;
                    }
                    seen.Add(id);
                    Vector2 pos = t.position.ReadValue();
                    if (!fingers.TryGetValue(id, out var f))
                    {
                        f = new Finger { Zone = TouchLayout.Classify(pos.x, pos.y, Screen.width, Screen.height), Start = pos, Last = pos };
                        fingers[id] = f;
                        Live.TouchTapped |= (int)TouchLayout.ToButton(f.Zone);
                    }
                    Vector2 delta = pos - f.Last;
                    f.Last = pos;
                    switch (f.Zone)
                    {
                        case TouchZone.Stick:
                            TouchLayout.StickValue(pos.x - f.Start.x, pos.y - f.Start.y, Screen.height, out var mx, out var my);
                            move = new Vector2(mx, my);
                            break;
                        case TouchZone.Look:
                            Live.TouchLook += delta * LookPixelsToInput;
                            break;
                        case TouchZone.Knead:
                            held |= (int)Buttons.Knead;
                            Live.TouchSel += delta;   // 押したまま動かした向きで、型を選ぶ（R-UX-05）
                            break;
                        default:
                            held |= (int)TouchLayout.ToButton(f.Zone);
                            break;
                    }
                }
            }
            // 離れた指を忘れる
            var gone = new List<int>();
            foreach (var kv in fingers) if (!seen.Contains(kv.Key)) gone.Add(kv.Key);
            foreach (var id in gone) fingers.Remove(id);

            Live.TouchMove = move;
            Live.TouchButtons = held;
            UpdateVisuals(held);
        }

        // ------------------------------------------------------------ 見た目（T-112：モックの粘土の板とアイコン）
        class Btn { public TouchZone Zone; public RectTransform Root; public Image Plate, Icon; public Image[] Dots; public GameObject Mark; public float Diameter; }
        readonly List<Btn> btns = new List<Btn>();
        RectTransform stickHint;
        bool walked;
        public PlayerKnead Knead;
        public PlayerClay Clay;

        void UpdateVisuals(int held)
        {
            if (Knead == null) Knead = FindObjectOfType<PlayerKnead>();
            if (Clay == null) Clay = FindObjectOfType<PlayerClay>();
            bool kneading = Knead != null && Knead.Logic != null && Knead.Logic.Active;
            var tool = Knead != null ? Knead.Held : null;
            bool noClay = Clay != null && Clay.Gauge != null && !Clay.Gauge.CanAfford(0);
            foreach (var b in btns)
            {
                bool on = (held & (int)TouchLayout.ToButton(b.Zone)) != 0;
                // こねている間は、ほかのボタンを完全に隠す（押し間違いを防ぐ）
                bool hide = kneading && b.Zone != TouchZone.Knead;
                b.Root.gameObject.SetActive(!hide);
                b.Root.localScale = Vector3.one * (on ? 0.96f : 1f);
                b.Root.anchoredPosition = b.Root.anchoredPosition;
                var c = on ? new Color(0.9f, 0.9f, 0.9f, 1f) : Color.white;
                if (b.Zone == TouchZone.Use)
                {
                    bool has = tool != null;
                    b.Plate.sprite = UiKit.S(has ? "plate_round_use" : "plate_round_empty");
                    c.a = has ? 1f : 0.45f;
                    b.Icon.gameObject.SetActive(has);
                    if (has) b.Icon.sprite = UiKit.S("mold_" + tool.type);
                    for (int i = 0; i < 3; i++)
                    {
                        b.Dots[i].gameObject.SetActive(has);
                        b.Dots[i].sprite = UiKit.S(has && i == tool.size ? "dot_on" : "dot_off");
                    }
                }
                if (b.Zone == TouchZone.Knead)
                {
                    b.Plate.sprite = UiKit.S(on ? "plate_round_sel" : "plate_round");
                    b.Mark.SetActive(noClay);   // 粘土が足りない：右上に「！」、アイコンは灰色
                    b.Icon.color = noClay ? new Color(0.6f, 0.6f, 0.6f, 0.6f) : Color.white;
                }
                b.Plate.color = c;
            }
            Finger stick = null;
            foreach (var f in fingers.Values) if (f.Zone == TouchZone.Stick) { stick = f; break; }
            stickBase.gameObject.SetActive(stick != null);
            if (stick != null)
            {
                float s = TouchLayout.RefPerPixel(Screen.height);
                stickBase.anchoredPosition = stick.Start * s;
                var d = (stick.Last - stick.Start) * s;
                stickKnob.anchoredPosition = Vector2.ClampMagnitude(d, TouchLayout.StickRadius);
                if (d.magnitude > 20f) walked = true;
            }
            // スティックの点線の輪は、一度歩くまでだけ出す
            stickHint.gameObject.SetActive(!walked && stick == null);
        }

        void BuildCanvas()
        {
            canvas = UiKit.MakeCanvas(transform, "TouchCanvas", 100);
            var root = canvas.transform;
            EnsureSprites();
            foreach (var b in TouchLayout.Buttons)
            {
                if (b.Zone == TouchZone.Menu) continue;   // メニューは HUD が右上に出す（同じ場所）
                var g = UiKit.Group(root, b.Zone.ToString(), new Vector2(1, 0), new Vector2(-b.FromRight, b.FromBottom));
                var btn = new Btn { Zone = b.Zone, Root = g, Diameter = b.Diameter };
                btn.Plate = UiKit.Round(g, "Plate", b.Zone == TouchZone.Use ? "plate_round_use" : "plate_round", Vector2.zero, b.Diameter);
                string icon = b.Zone == TouchZone.Knead ? "ui_knead" : b.Zone == TouchZone.Jump ? "ui_jump" : "mold_hammer";
                float iy = b.Zone == TouchZone.Use ? b.Diameter * 0.2f : b.Diameter * 0.1f;
                btn.Icon = UiKit.Img(g, "Icon", icon, new Vector2(0, iy), Vector2.one * b.Diameter * (b.Zone == TouchZone.Use ? 0.5f : 0.52f));
                string key = b.Zone == TouchZone.Use ? "button.use" : b.Zone == TouchZone.Knead ? "button.knead" : "button.jump";
                var label = UiKit.Localize(UiKit.Text(g, "Label", "", 28, UiKit.Ink), key);
                label.alignment = TMPro.TextAlignmentOptions.Center;
                label.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                label.rectTransform.sizeDelta = new Vector2(b.Diameter * 0.74f, 40);   // 板の内側に収める（長い言葉は小さくする）
                label.enableAutoSizing = true;
                label.fontSizeMin = 18;
                label.fontSizeMax = 28;
                label.rectTransform.anchoredPosition = new Vector2(0, b.Zone == TouchZone.Use ? -b.Diameter * 0.07f : -b.Diameter * 0.24f);
                if (b.Zone == TouchZone.Use)
                {
                    btn.Dots = new Image[3];
                    float[] d = { 18, 26, 35 };
                    float x = -(d[0] + d[1] + d[2] + 12) * 0.5f;
                    for (int i = 0; i < 3; i++)
                    {
                        x += d[i] * 0.5f;
                        float k = d[i] / 100f;
                        btn.Dots[i] = UiKit.Img(g, "Dot" + i, "dot_off", new Vector2(x, -b.Diameter * 0.36f + d[i] * 0.5f - 4 * k), Vector2.one * 128 * k);
                        x += d[i] * 0.5f + 6;
                    }
                }
                if (b.Zone == TouchZone.Knead)
                {
                    var m = UiKit.Img(g, "Mark", "ui_warn", new Vector2(b.Diameter * 0.36f, b.Diameter * 0.36f), Vector2.one * 56);
                    btn.Mark = m.gameObject;
                    m.gameObject.SetActive(false);
                }
                btns.Add(btn);
                buttonImages[b.Zone] = btn.Plate;
            }

            var hint = UiKit.Img(root, "StickHint", "stick_hint", Vector2.zero, Vector2.one * 190);
            hint.rectTransform.anchorMin = hint.rectTransform.anchorMax = new Vector2(0, 0);
            hint.rectTransform.anchoredPosition = new Vector2(330, 260);
            stickHint = hint.rectTransform;

            var sb = MakeImage(root, "StickBase", ring, new Vector2(0, 0));
            sb.color = new Color(1, 0.98f, 0.95f, 0.7f);
            stickBase = sb.rectTransform;
            stickBase.sizeDelta = Vector2.one * TouchLayout.StickRadius * 2.4f;
            var knob = UiKit.Img(stickBase, "Knob", "plate_round", Vector2.zero, Vector2.one * 128f);
            stickKnob = knob.rectTransform;
            stickBase.gameObject.SetActive(false);
        }

        internal static Image MakeImage(Transform parent, string name, Sprite sprite, Vector2 anchor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            return img;
        }

        internal static void EnsureSprites()
        {
            if (circle != null) return;
            circle = MakeCircle(256, 0f);
            ring = MakeCircle(256, 0.86f);
        }

        /// <summary>なめらかな円（inner が 0 より大きいと輪）。外の画像を使わずに作る。</summary>
        static Sprite MakeCircle(int size, float inner)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            float c = (size - 1) * 0.5f, R = c, Ri = c * inner;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                float a = Mathf.Clamp01(R - d);
                if (inner > 0) a *= Mathf.Clamp01(d - Ri);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>試作のシーンに、スマホの操作を足す（固定ステップのループが本物の入力を使っているとき）。</summary>
        /// <summary>場面ができるたびに UiAttach から呼ぶ（本物の操作のときだけ）。</summary>
        public static void AutoAttach()
        {
            if (SimLoop.Instance == null || !(SimLoop.Instance.Source is LiveInput live)) return;
            var tc = new GameObject("TouchControls").AddComponent<TouchControls>();
            tc.Live = live;
#if UNITY_EDITOR
            tc.ForceVisible = false;
#endif
        }
    }
}
