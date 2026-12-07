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
    /// 文字は日本語のフォントを入れるまで（T-118）、形のしるしで表す。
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
            if (!ForceVisible && !ShouldShow()) { if (canvas.enabled) canvas.enabled = false; return; }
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

        void UpdateVisuals(int held)
        {
            foreach (var kv in buttonImages)
            {
                bool on = (held & (int)TouchLayout.ToButton(kv.Key)) != 0;
                kv.Value.color = on ? new Color(1f, 0.92f, 0.77f, 0.95f) : new Color(1f, 0.98f, 0.95f, 0.8f);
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
            }
        }

        // ------------------------------------------------------------ 見た目
        void BuildCanvas()
        {
            var go = new GameObject("TouchCanvas");
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(TouchLayout.RefW, TouchLayout.RefH);
            scaler.matchWidthOrHeight = 1f; // 高さに合わせる（TouchLayout と同じ）
            EnsureSprites();

            foreach (var b in TouchLayout.Buttons)
            {
                var img = MakeImage(go.transform, b.Zone.ToString(), circle, new Vector2(1, 0));
                img.rectTransform.anchoredPosition = new Vector2(-b.FromRight, b.FromBottom);
                img.rectTransform.sizeDelta = new Vector2(b.Diameter, b.Diameter);
                var edge = MakeImage(img.transform, "Edge", ring, new Vector2(0.5f, 0.5f));
                edge.rectTransform.sizeDelta = new Vector2(b.Diameter, b.Diameter);
                edge.color = new Color(0.65f, 0.47f, 0.35f, 0.9f);
                AddMark(img.transform, b.Zone, b.Diameter);
                buttonImages[b.Zone] = img;
            }

            var sb = MakeImage(go.transform, "StickBase", ring, new Vector2(0, 0));
            sb.color = new Color(1, 0.98f, 0.95f, 0.7f);
            stickBase = sb.rectTransform;
            stickBase.sizeDelta = Vector2.one * TouchLayout.StickRadius * 2.4f;
            var knob = MakeImage(stickBase, "Knob", circle, new Vector2(0.5f, 0.5f));
            knob.color = new Color(1, 0.98f, 0.95f, 0.85f);
            stickKnob = knob.rectTransform;
            stickKnob.sizeDelta = Vector2.one * 110f;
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

        /// <summary>ボタンのしるし（使う＝こぶし、こねる＝うず、ジャンプ＝上向き、メニュー＝3本線）。</summary>
        static void AddMark(Transform parent, TouchZone z, float d)
        {
            var ink = new Color(0.29f, 0.23f, 0.19f, 0.9f);
            switch (z)
            {
                case TouchZone.Use:
                    Dot(parent, Vector2.zero, d * 0.36f, ink);
                    break;
                case TouchZone.Knead:
                    var r = MakeImage(parent, "Swirl", ring, new Vector2(0.5f, 0.5f));
                    r.rectTransform.sizeDelta = Vector2.one * d * 0.5f;
                    r.color = ink;
                    Dot(parent, Vector2.zero, d * 0.14f, ink);
                    break;
                case TouchZone.Jump:
                    for (int i = 0; i < 3; i++) Dot(parent, new Vector2(0, -d * 0.18f + i * d * 0.16f), d * (0.26f - i * 0.07f), ink);
                    break;
                case TouchZone.Menu:
                    for (int i = -1; i <= 1; i++)
                    {
                        var bar = MakeImage(parent, "Bar", null, new Vector2(0.5f, 0.5f));
                        bar.rectTransform.sizeDelta = new Vector2(d * 0.42f, d * 0.07f);
                        bar.rectTransform.anchoredPosition = new Vector2(0, i * d * 0.16f);
                        bar.color = ink;
                    }
                    break;
            }
        }

        static void Dot(Transform parent, Vector2 pos, float size, Color c)
        {
            var dot = MakeImage(parent, "Dot", circle, new Vector2(0.5f, 0.5f));
            dot.rectTransform.sizeDelta = Vector2.one * size;
            dot.rectTransform.anchoredPosition = pos;
            dot.color = c;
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
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoAttach()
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
