using System.Collections.Generic;
using Nendo.Core;
using Nendo.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Nendo.UI
{
    /// <summary>
    /// ゲーム中の表示（T-112、R-UX-06〜09、R-UI-02）。見た目は Docs/UI_SPEC.md と、HUD のモック（Docs/mockups/UI_HUD_円形メニュー.html）。
    /// 常に出すのは3つだけ：左上のハートと粘土ゲージ（1つのまとまり）、左下の持っている道具（スマホでは「使う」ボタンの中に出すので消す）、右上のメニュー。
    /// 出てすぐ消える表示：練習の目的と操作の説明（上のまん中）、型・しずく・色の泉を取った知らせ。
    /// 見た目だけ（ゲームの結果には関わらない）。
    /// </summary>
    public class Hud : MonoBehaviour
    {
        public PlayerHealth Health;
        public PlayerClay Clay;
        public PlayerKnead Knead;
        public VillageTutorial Tutorial;
        public bool ForceMobile;

        public bool Mobile => ForceMobile || TouchControls.ShouldShow();
        /// <summary>常に出している表示の数（テスト用。R-UX-06：3つまで）。</summary>
        public int AlwaysOnCount => (vitals.gameObject.activeSelf ? 1 : 0) + (held.gameObject.activeSelf ? 1 : 0) + (menu.gameObject.activeSelf ? 1 : 0);
        public bool GoalShowing => goal.gameObject.activeSelf;
        public int NoticeCount => notices.Count;
        public string GoalText => goalText.text;
        public int HeartsShown { get { int n = 0; foreach (var h in hearts) if (h.sprite == UiKit.S("ui_heart")) n++; return n; } }
        public bool CrackShown => crack != null && crack.gameObject.activeInHierarchy;
        public bool GaugeWarning { get; private set; }
        public bool GaugeFull { get; private set; }
        public float CostShownWidth => cost.gameObject.activeSelf ? cost.rectTransform.sizeDelta.x : 0f;

        // SPEC-QUESTION: Q023 「残りが少ない」の決め方と、知らせを出す長さは仕様にない。仮の値
        public const float LowUsesRatio = 0.3f;
        public const float NoticeSeconds = 2.8f;

        Canvas canvas;
        RectTransform vitals, held, menu, notes;
        readonly Image[] hearts = new Image[3];
        readonly float[] heartBounce = new float[3];
        int lastHearts = -1;
        RectTransform gaugeRoot;
        Image gaugeFill, cost, costEdge, gaugeGlow, warnIcon;
        Image[] stars;
        TextMeshProUGUI gaugeNum;
        Image badge, badgeIcon, crack;
        readonly Image[] dots = new Image[3];
        Image saveMark;
        float saveTime;
        // 数字キー・ホイールで選んだ型（左下の道具の上に、少しの間だけ）
        RectTransform pickChip;
        Image pickPlate, pickIcon;
        TextMeshProUGUI pickText;
        float pickTime = -10f;
        public const float PickShowSeconds = 1.6f;
        public bool PickShowing => pickChip != null && pickChip.gameObject.activeSelf;
        public string PickText => pickText != null ? pickText.text : "";
        RectTransform goal, tip;
        TextMeshProUGUI goalText, tipText;
        Image goalPlate, tipPlate, tipIcon;

        class Notice { public RectTransform Root; public float Age; }
        readonly List<Notice> notices = new List<Notice>();

        const float GaugeLeft = 102f, GaugeTop = -86f, GaugeW = 330f, GaugeH = 50f;
        const float InnerLeft = GaugeLeft + 10f, InnerW = GaugeW - 20f, InnerH = 30f, GaugeY = GaugeTop - GaugeH * 0.5f;

        void Start()
        {
            if (Health == null) Health = FindObjectOfType<PlayerHealth>();
            if (Clay == null) Clay = FindObjectOfType<PlayerClay>();
            if (Knead == null) Knead = FindObjectOfType<PlayerKnead>();
            if (Tutorial == null) Tutorial = FindObjectOfType<VillageTutorial>();
            if (Tutorial != null) Tutorial.ShowText = false;   // 仮の表示（OnGUI）をやめて、HUD に出す
            Build();
        }

        void OnEnable()
        {
            GameState.OnMold += OnMold;
            GameState.OnDrop += OnDrop;
            GameState.OnFountain += OnFountain;
            SaveSystem.OnSaved += ShowSaved;
            PlayerKnead.Picked += ShowPick;
            PlayerKnead.NotEnoughClay += OnNoClay;
        }

        void OnDisable()
        {
            GameState.OnMold -= OnMold;
            GameState.OnDrop -= OnDrop;
            GameState.OnFountain -= OnFountain;
            SaveSystem.OnSaved -= ShowSaved;
            PlayerKnead.Picked -= ShowPick;
            PlayerKnead.NotEnoughClay -= OnNoClay;
        }

        // ------------------------------------------------------------ 作る
        void Build()
        {
            canvas = UiKit.MakeCanvas(transform, "HudCanvas", 80);
            var root = canvas.transform;

            // 左上：ハート3つ＋粘土ゲージ
            vitals = UiKit.Group(root, "Vitals", new Vector2(0, 1), Vector2.zero);
            for (int i = 0; i < 3; i++) hearts[i] = UiKit.Img(vitals, "Heart" + i, "ui_heart", new Vector2(73 + i * 70, -54), new Vector2(76, 76));
            UiKit.Img(vitals, "ClayMark", "ui_blob", new Vector2(67, GaugeY), new Vector2(64, 64));
            gaugeRoot = UiKit.Group(vitals, "Gauge", new Vector2(0.5f, 0.5f), Vector2.zero);
            gaugeGlow = UiKit.Pill(gaugeRoot, "Glow", "plate_pill_sel", new Vector2(GaugeLeft - 8, GaugeTop + 8), new Vector2(GaugeW + 16, GaugeH + 16));
            gaugeGlow.color = new Color(1f, 0.83f, 0.42f, 0.55f);
            UiKit.Pill(gaugeRoot, "Plate", "plate_pill", new Vector2(GaugeLeft, GaugeTop), new Vector2(GaugeW, GaugeH));
            gaugeFill = Bar(gaugeRoot, "Fill", "gauge_fill");
            cost = UiKit.Img(gaugeRoot, "Cost", "gauge_hatch", Vector2.zero, Vector2.zero);
            cost.type = Image.Type.Tiled;
            cost.pixelsPerUnitMultiplier = 2.2f;
            cost.rectTransform.pivot = new Vector2(0, 0.5f);
            costEdge = UiKit.Img(gaugeRoot, "CostEdge", null, Vector2.zero, new Vector2(5, InnerH + 4));
            costEdge.color = UiKit.Ink;
            gaugeNum = UiKit.Text(gaugeRoot, "Number", "0", 42, Color.white, true, true);
            gaugeNum.rectTransform.anchoredPosition = new Vector2(GaugeLeft + GaugeW + 14, GaugeY);
            warnIcon = UiKit.Img(gaugeRoot, "Warn", "ui_warn", new Vector2(GaugeLeft + GaugeW + 120, GaugeY), new Vector2(54, 54));
            stars = new[] {
                UiKit.Img(gaugeRoot, "Star0", "ui_star", new Vector2(GaugeLeft + 150, GaugeTop + 4), new Vector2(34, 34)),
                UiKit.Img(gaugeRoot, "Star1", "ui_star", new Vector2(GaugeLeft + 300, GaugeTop + 10), new Vector2(24, 24)),
            };

            // 左下：持っている道具（スマホでは使うボタンに出す）
            held = UiKit.Group(root, "Held", new Vector2(0, 0), Vector2.zero);
            pickChip = UiKit.Group(root, "Pick", new Vector2(0, 0), Vector2.zero);
            pickPlate = UiKit.Pill(pickChip, "Plate", "plate_pill_sel", new Vector2(40, 262), new Vector2(300, 68));
            pickIcon = UiKit.Img(pickChip, "Icon", "mold_ladder", new Vector2(82, 228), new Vector2(56, 56));
            pickText = UiKit.Text(pickChip, "Text", "", 32, UiKit.Ink);
            pickText.rectTransform.anchoredPosition = new Vector2(118, 228);
            pickChip.gameObject.SetActive(false);
            badge = UiKit.Round(held, "Badge", "plate_round", new Vector2(110, 110), 140);
            badgeIcon = UiKit.Img(held, "Icon", "mold_hammer", new Vector2(110, 110), new Vector2(104, 104));
            crack = UiKit.Img(held, "Crack", "ui_crack", new Vector2(146, 146), new Vector2(84, 84));   // 板の右上の縁に小さく（型の絵を隠さない）
            float[] d = { 29, 42, 57 };
            float x = 192;
            for (int i = 0; i < 3; i++)
            {
                x += d[i] * 0.5f;
                dots[i] = Dot(held, new Vector2(x, 52 + d[i] * 0.5f), d[i]);
                x += d[i] * 0.5f + 10;
            }

            // 右上：メニュー（スマホの操作のメニューと同じ場所。TouchLayout の Menu）と、自動保存の印
            menu = UiKit.Group(root, "Menu", new Vector2(1, 1), Vector2.zero);
            var menuPlate = UiKit.Round(menu, "Plate", "plate_round", new Vector2(-100, -100), 104);
            // 押すとメニュー（T-115）。PC はクリック、スマホはタップ
            menuPlate.raycastTarget = true;
            canvas.gameObject.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            menuPlate.gameObject.AddComponent<UnityEngine.UI.Button>().onClick.AddListener(() => MenuPressed?.Invoke());
            UiKit.Img(menu, "Icon", "ui_menu", new Vector2(-100, -100), new Vector2(66, 66));
            saveMark = UiKit.Round(menu, "SavePlate", "plate_round", new Vector2(-210, -100), 84);
            UiKit.Img(saveMark.transform, "Icon", "ui_save", new Vector2(10, -5), new Vector2(64, 64));
            saveMark.gameObject.SetActive(false);

            // 上のまん中：練習の目的と、操作の説明（出てすぐ消える）
            notes = UiKit.Group(root, "Notices", new Vector2(0.5f, 1), Vector2.zero);
            goal = Line(notes, "Goal", "ui_flag", -150, 64, 36, out goalPlate, out goalText, out _);
            tip = Line(notes, "Tip", null, -232, 52, 30, out tipPlate, out tipText, out tipIcon);
            goal.gameObject.SetActive(false);
            tip.gameObject.SetActive(false);
        }

        /// <summary>ゲージの中の塗り（左の端を基準に、幅を変える）。</summary>
        Image Bar(Transform parent, string name, string sprite)
        {
            var img = UiKit.Img(parent, name, sprite, Vector2.zero, Vector2.zero);
            img.type = Image.Type.Sliced;
            float k = InnerH / 80f;
            img.pixelsPerUnitMultiplier = 1f / k;
            img.rectTransform.pivot = new Vector2(0, 0.5f);
            img.rectTransform.anchoredPosition = new Vector2(InnerLeft - 8 * k, GaugeY);
            return img;
        }

        static Image Dot(Transform parent, Vector2 center, float diameter)
        {
            float k = diameter / 100f;
            return UiKit.Img(parent, "Dot", "dot_off", center + new Vector2(0, -4 * k), Vector2.one * 128 * k);
        }

        /// <summary>1行の知らせ（クリーム色の横長の板＋アイコン＋文字）。</summary>
        static RectTransform Line(Transform parent, string name, string icon, float y, float h, float font, out Image plate, out TextMeshProUGUI text, out Image iconImg)
        {
            var g = UiKit.Group(parent, name, new Vector2(0.5f, 0.5f), new Vector2(0, y));
            plate = UiKit.Pill(g, "Plate", "plate_pill", new Vector2(-300, h * 0.5f), new Vector2(600, h));
            iconImg = UiKit.Img(g, "Icon", icon, new Vector2(-260, 0), new Vector2(h * 0.95f, h * 0.95f));
            iconImg.gameObject.SetActive(icon != null);
            text = UiKit.Text(g, "Text", "", font, UiKit.Ink);
            return g;
        }

        /// <summary>文の長さに合わせて、板の幅とアイコン・文字の位置を決める（まん中ぞろえ）。</summary>
        static void Fit(RectTransform g, Image plate, TextMeshProUGUI text, Image icon, float h)
        {
            float tw = text.GetPreferredValues(text.text).x;
            bool hasIcon = icon != null && icon.gameObject.activeSelf;
            float iw = hasIcon ? h * 0.95f + 14 : 0;
            float w = tw + iw + 64;
            float left = -w * 0.5f;
            float k = h / 160f;
            plate.rectTransform.anchoredPosition = new Vector2(left - 24 * k, h * 0.5f + 22 * k);
            plate.rectTransform.sizeDelta = new Vector2(w + 24 * k, h + 32 * k);
            if (hasIcon) icon.rectTransform.anchoredPosition = new Vector2(left + 32 + h * 0.475f, 0);
            text.rectTransform.anchoredPosition = new Vector2(left + 32 + iw, 0);
        }

        // ------------------------------------------------------------ 毎フレーム
        void LateUpdate()
        {
            if (canvas == null) return;
            canvas.enabled = GameFlow.State == FlowState.Playing;   // タイトルとメニューの間は出さない（メニューの板とかさならない）
            float dt = Time.unscaledDeltaTime, now = Time.unscaledTime;
            held.gameObject.SetActive(!Mobile);
            UpdateHearts(dt, now);
            UpdateGauge(now);
            UpdateHeld();
            UpdateTutorial();
            UpdateNotices(dt);
            UpdateHints(now);
            if (saveMark.gameObject.activeSelf)
            {
                saveMark.transform.GetChild(0).localRotation = Quaternion.Euler(0, 0, -now * 300f);
                if (now - saveTime > 1.6f) saveMark.gameObject.SetActive(false);
            }
            if (pickChip.gameObject.activeSelf)
            {
                float age = now - pickTime;
                if (age > PickShowSeconds) pickChip.gameObject.SetActive(false);
                else pickChip.localScale = Vector3.one * (age < 0.15f ? 1f + 0.12f * Mathf.Sin(age / 0.15f * Mathf.PI) : 1f);
            }
        }

        void UpdateHearts(float dt, float now)
        {
            int n = Health != null && Health.Logic != null ? Health.Logic.Hearts : 3;
            if (lastHearts >= 0 && n < lastHearts) for (int i = n; i < lastHearts && i < 3; i++) heartBounce[i] = 1f;
            lastHearts = n;
            for (int i = 0; i < 3; i++)
            {
                hearts[i].sprite = UiKit.S(i < n ? "ui_heart" : "ui_heart_empty");
                heartBounce[i] = Mathf.Max(0, heartBounce[i] - dt * 2.2f);
                float s = 1f + 0.35f * Mathf.Sin(heartBounce[i] * Mathf.PI);
                if (n == 1 && i == 0) s *= 1f + 0.12f * Mathf.Abs(Mathf.Sin(now * 3.5f));   // 残り1：ふくらんで知らせる
                hearts[i].rectTransform.localScale = Vector3.one * s;
            }
        }

        void UpdateGauge(float now)
        {
            var g = Clay != null ? Clay.Gauge : null;
            int amount = g != null ? g.Amount : 0, max = g != null ? g.Max : 100;
            int spend = 0;
            var k = Knead != null ? Knead.Logic : null;
            if (k != null && k.Active) spend = Tune.Data.clay.sizeCost[Mathf.Clamp(k.Size, 0, 2)];
            spend = Mathf.Min(spend, amount);
            float keepW = InnerW * (amount - spend) / max, costW = InnerW * spend / max;
            float kk = InnerH / 80f;
            gaugeFill.gameObject.SetActive(amount - spend > 0);
            gaugeFill.rectTransform.sizeDelta = new Vector2(keepW + 16 * kk, 96 * kk);
            cost.gameObject.SetActive(spend > 0);
            costEdge.gameObject.SetActive(spend > 0);
            if (spend > 0)
            {
                cost.rectTransform.anchoredPosition = new Vector2(InnerLeft + keepW, GaugeY);
                cost.rectTransform.sizeDelta = new Vector2(costW, InnerH);
                costEdge.rectTransform.anchoredPosition = new Vector2(InnerLeft + keepW, GaugeY);
            }
            gaugeNum.text = amount.ToString();
            int small = Tune.Data.clay.sizeCost[0];
            GaugeWarning = amount < small;
            GaugeFull = amount >= max;
            warnIcon.gameObject.SetActive(GaugeWarning);
            gaugeGlow.gameObject.SetActive(GaugeFull);
            foreach (var s in stars)
            {
                s.gameObject.SetActive(GaugeFull);
                s.rectTransform.localScale = Vector3.one * (0.8f + 0.25f * Mathf.Abs(Mathf.Sin(now * 3f + s.rectTransform.anchoredPosition.x)));
            }
            // 小も作れない：揺れて知らせる
            gaugeRoot.anchoredPosition = GaugeWarning ? new Vector2(Mathf.Sin(now * 40f) * 3f, 0) : Vector2.zero;
        }

        void UpdateHeld()
        {
            var tool = Knead != null ? Knead.Held : null;
            bool has = tool != null;
            badge.sprite = UiKit.S(has ? "plate_round" : "plate_round_empty");
            badgeIcon.gameObject.SetActive(has);
            for (int i = 0; i < 3; i++)
            {
                dots[i].gameObject.SetActive(has);
                dots[i].sprite = UiKit.S(has && i == tool.size ? "dot_on" : "dot_off");
            }
            crack.gameObject.SetActive(has && LowUses(tool));
            if (has) badgeIcon.sprite = UiKit.S("mold_" + tool.type);
        }

        /// <summary>残りが少ない（使える回数が決まっている道具で、はじめの 3割以下）。</summary>
        public static bool LowUses(ToolInstance tool)
        {
            if (tool == null || tool.usesLeft < 0) return false;
            var t = Tune.Data.Tool(tool.type);
            int full = t.uses[Mathf.Clamp(tool.size, 0, 2)];
            return full > 1 && tool.usesLeft <= Mathf.Max(1, Mathf.CeilToInt(full * LowUsesRatio));
        }

        void UpdateTutorial()
        {
            bool show = Tutorial != null && Tutorial.Logic != null && Tutorial.Logic.ShowingGoal;
            if (goal.gameObject.activeSelf != show) goal.gameObject.SetActive(show);
            if (!show) { tip.gameObject.SetActive(false); return; }
            var step = Tutorial.Logic.Step;
            string g = Tune.T(TutorialLogic.GoalKey(step));
            if (goalText.text != g) { goalText.text = g; Fit(goal, goalPlate, goalText, null, 64); Fit(goal, goalPlate, goalText, goal.Find("Icon").GetComponent<Image>(), 64); }
            var tipKey = TutorialLogic.TipKey(step, Mobile);
            tip.gameObject.SetActive(tipKey != null);
            if (tipKey != null)
            {
                string t = Tune.T(tipKey);
                if (tipText.text != t) { tipText.text = t; Fit(tip, tipPlate, tipText, tipIcon, 52); }
            }
        }

        // ------------------------------------------------------------ 取った知らせ
        void OnMold(string id) => Push(string.Format(Tune.T("notice.mold"), Tune.T("tool." + id)), "mold_" + id, true);
        void OnDrop(string id) => Push(string.Format(Tune.T("notice.drop"), GameState.Instance != null ? GameState.Instance.Progress.ColorPercent : 0), "ui_drop", false);
        void OnFountain(string id) => Push(string.Format(Tune.T("notice.fountain"), GameState.Instance != null ? GameState.Instance.Progress.ColorPercent : 0), "ui_fountainOn", true);

        /// <summary>知らせを出す（大きい知らせは黄色の板）。古いものから順に下へずれる。</summary>
        public void Push(string text, string icon, bool big)
        {
            if (canvas == null) Build();
            float h = big ? 88 : 64;
            var g = Line(notes, "Notice", icon, 0, h, big ? 40 : 34, out var plate, out var t, out var ic);
            if (big) plate.sprite = UiKit.S("plate_pill_sel");
            t.text = text;
            Fit(g, plate, t, ic, h);
            notices.Insert(0, new Notice { Root = g });
        }

        void UpdateNotices(float dt)
        {
            float y = goal.gameObject.activeSelf ? -330 : -170;
            for (int i = 0; i < notices.Count; i++)
            {
                var n = notices[i];
                n.Age += dt;
                float a = Mathf.Clamp01(n.Age / 0.2f) * Mathf.Clamp01((NoticeSeconds - n.Age) / 0.4f);
                foreach (var g in n.Root.GetComponentsInChildren<Graphic>()) { var c = g.color; c.a = a; g.color = c; }
                float pop = n.Age < 0.25f ? 1f + 0.15f * Mathf.Sin(n.Age / 0.25f * Mathf.PI) : 1f;
                n.Root.localScale = Vector3.one * pop;
                n.Root.anchoredPosition = new Vector2(0, y);
                y -= 100;
            }
            for (int i = notices.Count - 1; i >= 0; i--)
                if (notices[i].Age >= NoticeSeconds) { Destroy(notices[i].Root.gameObject); notices.RemoveAt(i); }
        }

        void OnNoClay(int ringIndex)
        {
            Push(Tune.T("notice.noclay"), "ui_warn", false);
        }

        // ------------------------------------------------------------ 次の手の案内（操作の改善）
        // 番人の「すき」や、道具で越える所で、何をすればよいかを短く出す（出てすぐ消える。R-UX-07）
        float hintCheck;
        readonly System.Collections.Generic.Dictionary<string, float> hintAt = new System.Collections.Generic.Dictionary<string, float>();
        readonly System.Collections.Generic.Dictionary<object, int> hintSeen = new System.Collections.Generic.Dictionary<object, int>();
        public string LastHint { get; private set; }
        public const float HintCooldown = 25f;

        /// <summary>案内を出す。once が前と同じなら出さない（1回の「すき」に1回）。</summary>
        void Hint(string key, object who = null, int once = -1, bool big = true)
        {
            if (who != null && hintSeen.TryGetValue(who, out int seen) && seen == once) return;
            if (who == null && hintAt.TryGetValue(key, out float at) && Time.unscaledTime - at < HintCooldown) return;
            if (who != null) hintSeen[who] = once; else hintAt[key] = Time.unscaledTime;
            LastHint = key;
            Push(Tune.T(key), big ? "ui_flag" : null, big);
        }

        void UpdateHints(float now)
        {
            if (now < hintCheck) return;
            hintCheck = now + 0.25f;
            var player = Health != null ? Health.transform : null;
            if (player == null) return;
            var held = Knead != null ? Knead.Held : null;
            foreach (var b in FindObjectsOfType<BossDekahei>())
            {
                if (b.Brain == null || b.Brain.State != BossState.Stuck) continue;
                if (!b.PlayerOnTop) Hint("hint.dekahei.climb", b, b.Brain.Slams * 2);
                else if (held == null || held.type != "hammer") Hint("hint.dekahei.hit", b, b.Brain.Slams * 2 + 1);
            }
            foreach (var w in FindObjectsOfType<BossWataame>())
                if (w.Brain != null && w.Brain.MouthOpen) Hint("hint.wataame.mouth", w, w.Brain.Throws);
            foreach (var r in FindObjectsOfType<BossBuriki>())
                if (r.Brain != null && r.Brain.Vulnerable) Hint("hint.buriki.key", r, r.Brain.Crashes);
            foreach (var c in FindObjectsOfType<BossRaiun>())
            {
                if (c.Brain == null || !c.Brain.Vulnerable) continue;
                bool high = player.position.y > c.Center.y + Region4.TowerHeight - 1f;
                Hint(high ? "hint.raiun.throw" : "hint.raiun.climb", c, c.Brain.Rests * 2 + (high ? 1 : 0));
            }
            foreach (var e in FindObjectsOfType<Enemy>())
            {
                if (!e.Alive) continue;
                if (e.Kind == "katabutsu" && e.Blocks > 0) Hint("hint.katabutsu", null, -1, false);
                if (e.Flies && e.Brain.State == EnemyState.Attack) Hint("hint.irosui", null, -1, false);
            }
            foreach (var k in FindObjectsOfType<BossNigoriOu>())
            {
                var kb = k.Brain;
                if (kb == null || !kb.Alive) continue;
                switch (kb.State)
                {
                    case NigoriOuState.Guard: Hint("hint.king.minions", k, kb.Summons * 10); break;
                    case NigoriOuState.Stunned: Hint("hint.king.down", k, kb.Summons * 10 + 1); break;
                    case NigoriOuState.Windup:
                        if (kb.Waves == 0) Hint("hint.king.moat", k, 100);
                        break;
                    case NigoriOuState.Pant: Hint("hint.king.pant", k, 200 + kb.Waves); break;
                    case NigoriOuState.Tired: Hint("hint.king.sky", k, 300 + kb.Rests); break;
                }
            }
            var gs = GameState.Instance;
            if (gs == null) return;
            var p = player.position;
            // 地方1 の崖の下（はしごの型を持っていて、はしごを持っていない）
            float lz1 = p.z - Region1.CenterZ;
            if (Mathf.Abs(p.x) < Region1.WallHalf && lz1 > Region1.CliffLZ - 4f && lz1 < Region1.CliffLZ && p.y < Region1.Base + 1f &&
                gs.Progress.HasMold("ladder") && (held == null || held.type != "ladder"))
                Hint("hint.cliff", null, -1, false);
            // 地方2 のチョコの川の手前（板の型を持っていて、板を持っていない）
            float lx2 = p.x - Region2.CenterX, lz2 = p.z - Region2.CenterZ;
            if (Mathf.Abs(lz2) < Region2.WallHalf && lx2 < Region2.RiverX - 3.3f && lx2 > Region2.RiverX - 8f &&
                gs.Progress.HasMold("board") && (held == null || held.type != "board"))
                Hint("hint.river", null, -1, false);
            // 地方5 の溶岩の川の手前・崖の下
            float lx5 = p.x - Region5.CenterX, lz5 = p.z - Region5.CenterZ;
            if (Mathf.Abs(lx5) < Region5.WallHalf && lz5 > Region5.RiverZ + 3.3f && lz5 < Region5.RiverZ + 8f &&
                gs.Progress.HasMold("board") && (held == null || held.type != "board"))
                Hint("hint.lava", null, -1, false);
            if (Mathf.Abs(lx5) < Region5.WallHalf && lz5 > Region5.CliffZ && lz5 < Region5.CliffZ + 4f && p.y < Region5.Top - 1f &&
                gs.Progress.HasMold("ladder") && (held == null || held.type != "ladder"))
                Hint("hint.cliff", null, -1, false);
            // 地方4 の上昇気流の足元（かさの型を持っていて、かさを開いていない）
            var use = Health.GetComponent<PlayerToolUse>();
            if (gs.Progress.HasMold("umbrella") && (use == null || !use.UmbrellaOpen))
            {
                var wind = WindColumn.Near(p, 0.8f);
                if (wind != null && p.y < wind.BottomY + 1.5f) Hint("hint.wind", null, -1, false);
            }
        }

        /// <summary>数字キー・ホイールで型を選んだ：「③ はしご」のように、左下に少しの間だけ出す。</summary>
        public void ShowPick(int ringIndex)
        {
            if (pickChip == null || ringIndex < 0 || ringIndex >= Molds.Ring.Length) return;
            string id = Molds.Ring[ringIndex];
            pickIcon.sprite = UiKit.S("mold_" + id);
            int size = Knead != null && Knead.Logic != null ? Knead.Logic.RememberedSize(ringIndex) : 1;
            pickText.text = $"<color=#B97A50>{ringIndex + 1}</color>  {Tune.T("tool." + id)}・{Tune.T("size." + size)}";   // キーの番号・型の名前・大きさ
            float w = 78 + pickText.GetPreferredValues(pickText.text).x + 30;
            UiKit.Place(pickPlate, new Vector2(40, 262), new Vector2(w, 68), 68f / 160f, new Vector4(24, 22, 0, 10));
            pickTime = Time.unscaledTime;
            pickChip.gameObject.SetActive(true);
        }

        /// <summary>右上のメニューを押した（GameScreens が開く）。</summary>
        public static System.Action MenuPressed;

        /// <summary>設定の「説明をもう一度見る」：操作の説明を、もう一度順に出す。</summary>
        public void ReplayTips()
        {
            foreach (var k in new[] { "tip.move", "tip.jump", "tip.use", "tip.knead" })
                Push(Tune.T(Mobile ? k + ".touch" : k), null, false);
        }

        /// <summary>自動保存の印（右上、メニューの左横）を少しの間だけ出す。保存は T-114。</summary>
        public void ShowSaved()
        {
            if (saveMark == null) return;
            saveTime = Time.unscaledTime;
            saveMark.gameObject.SetActive(true);
        }

        /// <summary>場面ができるたびに UiAttach から呼ぶ（本物の操作のときだけ）。</summary>
        public static void AutoAttach()
        {
            if (SimLoop.Instance == null || !(SimLoop.Instance.Source is LiveInput)) return;
            new GameObject("Hud").AddComponent<Hud>();
        }
    }
}
