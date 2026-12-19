using Nendo.Core;
using Nendo.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Nendo.UI
{
    /// <summary>
    /// こねる中の円形メニュー（T-010、T-112 で見た目をモックにそろえた）。
    /// 9つの型が 40°ずつ円に並ぶ。選んでいる型は黄色の板で大きく、持っていない型は「？」（隠れた型の形は見せない）。
    /// まん中に型の名前と、大きさの印「・○◯」（今の大きさだけ粘土色、粘土が足りない大きさには ×）と、使う粘土の量。
    /// </summary>
    public class KneadMenu : MonoBehaviour
    {
        public PlayerKnead Knead;
        public PlayerClay Clay;
        Canvas canvas;
        Image tint;
        Image[] plates, icons;
        TextMeshProUGUI[] qs;
        RectTransform[] slotRoots;
        Image[] sizeDots;
        TextMeshProUGUI[] sizeNo;
        TextMeshProUGUI centerName, costText;
        RectTransform center;
        int lastSize = -1;
        float puff;
        const float Radius = 230f;

        public bool Showing => canvas != null && canvas.enabled;

        void Start()
        {
            if (Knead == null) Knead = FindObjectOfType<PlayerKnead>();
            if (Clay == null) Clay = FindObjectOfType<PlayerClay>();
            Build();
        }

        void Build()
        {
            canvas = UiKit.MakeCanvas(transform, "KneadCanvas", 90);
            var root = canvas.transform;
            // 時間がゆっくりの間、画面を少し暗く（「ゆっくり」の文字は出さない）
            tint = UiKit.Img(root, "Tint", null, Vector2.zero, Vector2.zero);
            tint.rectTransform.anchorMin = Vector2.zero;
            tint.rectTransform.anchorMax = Vector2.one;
            tint.rectTransform.sizeDelta = Vector2.zero;
            tint.color = new Color(0.12f, 0.1f, 0.08f, 0.35f);
            var ring = UiKit.Group(root, "Ring", new Vector2(0.5f, 0.5f), Vector2.zero);
            UiKit.Img(ring, "Disk", "ring_soft", Vector2.zero, Vector2.one * 640f);

            int n = Molds.Ring.Length;
            plates = new Image[n]; icons = new Image[n]; qs = new TextMeshProUGUI[n]; slotRoots = new RectTransform[n];
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.Deg2Rad * (i * Molds.StepDeg);
                var s = UiKit.Group(ring, "Slot" + i, new Vector2(0.5f, 0.5f), new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * Radius);
                slotRoots[i] = s;
                plates[i] = UiKit.Round(s, "Plate", "plate_round", Vector2.zero, 124);
                icons[i] = UiKit.Img(s, "Icon", "mold_" + Molds.Ring[i], Vector2.zero, new Vector2(88, 88));
                var q = UiKit.Text(s, "Q", "？", 58, new Color32(0x6E, 0x5E, 0x52, 255));
                q.alignment = TextAlignmentOptions.Center;
                q.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                q.rectTransform.sizeDelta = new Vector2(100, 80);
                qs[i] = q;
                // PC：数字キーの番号（1〜9）を、板の右下に小さく（スマホでは出さない）
                var key = UiKit.Text(s, "Key", (i + 1).ToString(), 30, Color.white, true, true);
                key.alignment = TextAlignmentOptions.Center;
                key.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                key.rectTransform.sizeDelta = new Vector2(40, 40);
                key.rectTransform.anchoredPosition = new Vector2(46, -44);
                key.gameObject.SetActive(!TouchControls.ShouldShow());
            }
            center = UiKit.Group(ring, "Center", new Vector2(0.5f, 0.5f), Vector2.zero);
            UiKit.Round(center, "Plate", "plate_round", Vector2.zero, 230);
            centerName = UiKit.Text(center, "Name", "", 38, UiKit.Ink);
            centerName.alignment = TextAlignmentOptions.Center;
            centerName.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            centerName.rectTransform.sizeDelta = new Vector2(220, 50);
            centerName.rectTransform.anchoredPosition = new Vector2(0, 46);
            sizeDots = new Image[3];
            sizeNo = new TextMeshProUGUI[3];
            float[] d = { 22, 31, 42 };
            float x = -(d[0] + d[1] + d[2] + 16) * 0.5f;
            for (int s = 0; s < 3; s++)
            {
                x += d[s] * 0.5f;
                float k = d[s] / 100f;
                sizeDots[s] = UiKit.Img(center, "Size" + s, "dot_off", new Vector2(x, -6 + (d[s] - d[2]) * 0.5f - 4 * k), Vector2.one * 128 * k);
                var no = UiKit.Text(sizeDots[s].transform, "No", "×", d[s] * 1.3f, UiKit.Warn, true, true);
                no.alignment = TextAlignmentOptions.Center;
                no.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                no.rectTransform.sizeDelta = new Vector2(80, 80);
                no.rectTransform.anchoredPosition = Vector2.zero;
                sizeNo[s] = no;
                x += d[s] * 0.5f + 8;
            }
            costText = UiKit.Text(center, "Cost", "", 28, UiKit.Ink);
            costText.alignment = TextAlignmentOptions.Center;
            costText.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            costText.rectTransform.sizeDelta = new Vector2(220, 40);
            costText.rectTransform.anchoredPosition = new Vector2(0, -56);
            canvas.enabled = false;
        }

        void LateUpdate()
        {
            if (Knead == null || Knead.Logic == null || canvas == null) return;
            var k = Knead.Logic;
            canvas.enabled = k.Active;
            if (!k.Active) { lastSize = -1; return; }
            for (int i = 0; i < plates.Length; i++)
            {
                bool owned = k.Owns(i), sel = i == k.Selected;
                plates[i].sprite = UiKit.S(!owned ? "plate_round_missing" : sel ? "plate_round_sel" : "plate_round");
                icons[i].gameObject.SetActive(owned);
                qs[i].gameObject.SetActive(!owned);
                slotRoots[i].localScale = Vector3.one * (sel ? 1.2f : 1f);
            }
            centerName.text = Tune.T("tool." + Molds.Ring[k.Selected]);
            var gauge = Clay != null ? Clay.Gauge : null;
            for (int s = 0; s < 3; s++)
            {
                sizeDots[s].sprite = UiKit.S(s == k.Size ? "dot_on" : "dot_off");
                sizeNo[s].gameObject.SetActive(gauge != null && !gauge.CanAfford(s));
            }
            costText.text = $"{Tune.T("size." + k.Size)}・{Tune.Data.clay.sizeCost[Mathf.Clamp(k.Size, 0, 2)]}";
            // 大きさが上がったとき、まん中がぷくっと弾む
            if (lastSize >= 0 && k.Size > lastSize) puff = 1f;
            lastSize = k.Size;
            puff = Mathf.Max(0, puff - Time.unscaledDeltaTime * 3f);
            center.localScale = Vector3.one * (1f + 0.12f * Mathf.Sin(puff * Mathf.PI));
        }

        /// <summary>場面ができるたびに UiAttach から呼ぶ（本物の操作のときだけ）。</summary>
        public static void AutoAttach()
        {
            if (SimLoop.Instance == null || !(SimLoop.Instance.Source is LiveInput)) return;
            new GameObject("KneadMenu").AddComponent<KneadMenu>();
        }
    }
}
