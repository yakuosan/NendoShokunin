using Nendo.Core;
using Nendo.Game;
using UnityEngine;
using UnityEngine.UI;

namespace Nendo.UI
{
    /// <summary>
    /// こねる中の円形メニュー（T-010、モックの「こねる」画面）。
    /// 型が円に並び、選んだ型が大きく光る。まん中の3つの点が 小・中・大。
    /// 日本語のフォントが入るまで（T-118）、型の名前は英語で出す。
    /// </summary>
    public class KneadMenu : MonoBehaviour
    {
        public PlayerKnead Knead;
        Canvas canvas;
        Image tint;
        Image[] slots;
        Text[] labels;
        Image[] sizeDots;
        Text centerName;
        const float Radius = 300f;

        void Start()
        {
            if (Knead == null) Knead = FindObjectOfType<PlayerKnead>();
            Build();
        }

        void Build()
        {
            TouchControls.EnsureSprites();
            var go = new GameObject("KneadCanvas");
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 90;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(TouchLayout.RefW, TouchLayout.RefH);
            scaler.matchWidthOrHeight = 1f;

            // 時間がゆっくりの間、画面を少し暗く
            tint = TouchControls.MakeImage(go.transform, "Tint", null, new Vector2(0.5f, 0.5f));
            tint.rectTransform.anchorMin = Vector2.zero;
            tint.rectTransform.anchorMax = Vector2.one;
            tint.rectTransform.sizeDelta = Vector2.zero;
            tint.color = new Color(0.15f, 0.12f, 0.1f, 0.35f);

            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            int n = Molds.Ring.Length;
            slots = new Image[n];
            labels = new Text[n];
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.Deg2Rad * (i * Molds.StepDeg);
                var img = TouchControls.MakeImage(go.transform, "Slot" + i, TouchControls.circle, new Vector2(0.5f, 0.5f));
                img.rectTransform.anchoredPosition = new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * Radius;
                img.rectTransform.sizeDelta = Vector2.one * 140f;
                slots[i] = img;
                var t = new GameObject("Label", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
                t.transform.SetParent(img.transform, false);
                t.font = font;
                t.fontSize = 28;
                t.alignment = TextAnchor.MiddleCenter;
                t.color = new Color(0.29f, 0.23f, 0.19f);
                t.rectTransform.sizeDelta = new Vector2(180, 60);
                t.text = Tune.Text.Get("tool." + Molds.Ring[i], TextTable.Lang.En);
                labels[i] = t;
            }
            var center = TouchControls.MakeImage(go.transform, "Center", TouchControls.circle, new Vector2(0.5f, 0.5f));
            center.rectTransform.sizeDelta = Vector2.one * 300f;
            center.color = new Color(1f, 0.98f, 0.95f, 0.95f);
            centerName = new GameObject("Name", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            centerName.transform.SetParent(center.transform, false);
            centerName.font = font;
            centerName.fontSize = 40;
            centerName.alignment = TextAnchor.MiddleCenter;
            centerName.color = new Color(0.29f, 0.23f, 0.19f);
            centerName.rectTransform.sizeDelta = new Vector2(280, 80);
            centerName.rectTransform.anchoredPosition = new Vector2(0, 40);
            sizeDots = new Image[3];
            for (int s = 0; s < 3; s++)
            {
                var dot = TouchControls.MakeImage(center.transform, "Size" + s, TouchControls.circle, new Vector2(0.5f, 0.5f));
                dot.rectTransform.sizeDelta = Vector2.one * (36f + s * 14f);
                dot.rectTransform.anchoredPosition = new Vector2(-70 + s * 70, -50);
                sizeDots[s] = dot;
            }
            canvas.enabled = false;
        }

        void LateUpdate()
        {
            if (Knead == null || Knead.Logic == null) return;
            var k = Knead.Logic;
            canvas.enabled = k.Active;
            if (!k.Active) return;
            var accent = new Color(0.91f, 0.63f, 0.24f);
            for (int i = 0; i < slots.Length; i++)
            {
                bool owned = k.Owns(i), sel = i == k.Selected;
                slots[i].color = sel ? new Color(1f, 0.93f, 0.77f) : owned ? new Color(1f, 0.98f, 0.95f, 0.9f) : new Color(0.85f, 0.82f, 0.79f, 0.6f);
                slots[i].rectTransform.sizeDelta = Vector2.one * (sel ? 170f : 140f);
                labels[i].text = owned ? Tune.Text.Get("tool." + Molds.Ring[i], TextTable.Lang.En) : "?";
            }
            centerName.text = Tune.Text.Get("tool." + Molds.Ring[k.Selected], TextTable.Lang.En) + " " + Tune.Text.Get("size." + k.Size, TextTable.Lang.En);
            for (int s = 0; s < 3; s++) sizeDots[s].color = s <= k.Size ? accent : new Color(0.85f, 0.8f, 0.75f);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoAttach()
        {
            if (SimLoop.Instance == null || !(SimLoop.Instance.Source is LiveInput)) return;
            new GameObject("KneadMenu").AddComponent<KneadMenu>();
        }
    }
}
