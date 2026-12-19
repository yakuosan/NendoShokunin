using System.Collections.Generic;
using Nendo.Core;
using Nendo.Game;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Nendo.UI
{
    /// <summary>
    /// タイトル・メニュー・地図・記録・設定・確認の窓（T-115、R-UI-01・03〜05、UI の画面 S1・S3〜S6・S9）。
    /// 見た目はモック（Docs/mockups/UI_部品カタログ_たたき台.html の ⑤〜⑨）にそろえる。
    /// メニューを開いている間はゲームが止まる（GameFlow）。Esc：ゲーム中はメニューを開く／メニューの中では1つ戻る。
    /// </summary>
    public class GameScreens : MonoBehaviour
    {
        public enum Panel { None, Title, Confirm, Menu, Map, Records, Settings, Ending }

        /// <summary>場面を作り直す（テストでは差しかえる）。</summary>
        public static System.Action Reload = () => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);

        public Panel Current { get; private set; } = Panel.None;
        public bool ContinueShown => continueBtn != null && continueBtn.gameObject.activeSelf;
        public string ContinueRecordText => recordChipText != null ? recordChipText.text + " " + recordMoldsText.text : "";
        public GameObject Selected => EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;

        Canvas canvas;
        RectTransform root;
        Image dim;
        readonly Dictionary<Panel, RectTransform> panels = new Dictionary<Panel, RectTransform>();
        Panel settingsFrom = Panel.Menu;
        bool tipsAgain;

        // タイトル
        Button continueBtn;
        TextMeshProUGUI recordChipText, recordMoldsText;
        Image recordChipPlate, recordMoldsIcon;
        RectTransform recordChip;
        // 確認
        Button confirmCancel;
        // メニュー
        TextMeshProUGUI menuColor;
        // 地図
        RectTransform mapArea;
        readonly List<GameObject> mapDynamic = new List<GameObject>();
        public int MapSpringIcons { get; private set; }
        public int MapFogCount { get; private set; }
        public Vector2 MapPlayerAt { get; private set; }
        // 記録
        Image pieFill;
        TextMeshProUGUI pieText, enemiesText, toolsText, dropsText;
        readonly List<(string mold, Image plate, Image icon, TextMeshProUGUI q)> moldSlots = new List<(string, Image, Image, TextMeshProUGUI)>();
        public string RecordsColorText => pieText != null ? pieText.text : "";
        public string RecordsEnemiesText => enemiesText != null ? enemiesText.text : "";
        // 設定
        readonly List<(string value, Image sel)> langSeg = new List<(string, Image)>();
        readonly List<(string value, Image sel)> qualitySeg = new List<(string, Image)>();
        Slider bgm, se, look;
        public Slider LookSlider => look;
        // エンディング（T-204）
        TextMeshProUGUI endColor, endMolds, endEnemies, endTools, endDrops, endTime, endPerfect;
        public string EndingColorText => endColor != null ? endColor.text : "";
        public bool EndingPerfectShown => endPerfect != null && endPerfect.gameObject.activeSelf;
        /// <summary>にごり王が倒れてから、エンディングを出すまでの秒数（倒れる様子を見せる）。</summary>
        public static float EndingDelay = 3f;

        static readonly Color Dim = new Color(0.16f, 0.12f, 0.09f, 0.72f);   // 色の計算がリニアなので、濃いめにしないと暗く見えない

        void Start()
        {
            EnsureEventSystem();
            Build();
            Hud.MenuPressed += OpenMenuFromHud;
            GameFlow.Changed += OnFlow;
            GameSettings.Changed += RefreshSettings;
            BossNigoriOu.OnDefeated += OnKingDefeated;
            OnFlow();
        }

        void OnDestroy()
        {
            Hud.MenuPressed -= OpenMenuFromHud;
            GameFlow.Changed -= OnFlow;
            GameSettings.Changed -= RefreshSettings;
            BossNigoriOu.OnDefeated -= OnKingDefeated;
        }

        void OnKingDefeated(BossNigoriOu b) { if (b != null && b.gameObject.scene == gameObject.scene) StartCoroutine(ShowEndingLater()); }

        System.Collections.IEnumerator ShowEndingLater()
        {
            yield return new WaitForSecondsRealtime(EndingDelay);
            ShowEnding();
        }

        /// <summary>エンディング（S7、R-UI-06）：ゲームを止めて、記録のまとめを出す。「タイトルへ」だけ。</summary>
        public void ShowEnding()
        {
            GameFlow.Set(FlowState.Paused);
            Show(Panel.Ending);
        }

        static void EnsureEventSystem()
        {
            if (EventSystem.current != null || FindObjectOfType<EventSystem>() != null) return;
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }

        void OnFlow()
        {
            if (GameFlow.State == FlowState.Title && Current != Panel.Title && Current != Panel.Confirm && Current != Panel.Settings) Show(Panel.Title);
        }

        void OpenMenuFromHud() { if (GameFlow.State == FlowState.Playing) OpenMenu(); }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || !kb.escapeKey.wasPressedThisFrame || GameFlow.Blocked) return;   // 「横にしてね」の間は何もしない
            Back();
        }

        /// <summary>Esc・戻る：1つ前へ。ゲーム中ならメニューを開く。</summary>
        public void Back()
        {
            switch (Current)
            {
                case Panel.None: if (GameFlow.State == FlowState.Playing) OpenMenu(); break;
                case Panel.Menu: CloseMenu(); break;
                case Panel.Map: case Panel.Records: Show(Panel.Menu); break;
                case Panel.Settings: Show(settingsFrom); break;
                case Panel.Confirm: Show(Panel.Title); break;
            }
        }

        // ------------------------------------------------------------ 流れ

        public void OpenMenu()
        {
            GameFlow.Set(FlowState.Paused);
            Show(Panel.Menu);
        }

        public void CloseMenu()
        {
            Show(Panel.None);
            GameFlow.Set(FlowState.Playing);
            if (tipsAgain) { tipsAgain = false; FindObjectOfType<Hud>()?.ReplayTips(); }
        }

        /// <summary>タイトルへ：保存してから、場面を作り直してタイトルを出す（確認は出さない：UI レビューの決めたこと 6）。</summary>
        public void ToTitle()
        {
            SaveSystem.Instance?.Save();
            GameFlow.NextBoot = BootMode.Title;
            Time.timeScale = 1f;
            Reload();
        }

        public void Continue()
        {
            GameFlow.NextBoot = BootMode.Continue;
            Reload();
        }

        /// <summary>はじめから：保存があれば確認の窓（はじめは「やめる」を選んでおく）。</summary>
        public void NewGame()
        {
            if (HasSave()) { Show(Panel.Confirm); return; }
            ConfirmNew();
        }

        public void ConfirmNew()
        {
            Show(Panel.None);
            var boot = FindObjectOfType<VillageBootstrap>();
            if (boot != null) boot.StartNew();
            else GameFlow.Set(FlowState.Playing);
        }

        public void OpenSettings(Panel from)
        {
            settingsFrom = from;
            Show(Panel.Settings);
        }

        static bool HasSave() => SaveSystem.Decode(SaveSystem.Instance?.Store?.Read(), out _) == LoadStatus.Ok;

        public void Show(Panel p)
        {
            Current = p;
            foreach (var kv in panels) kv.Value.gameObject.SetActive(kv.Key == p);
            dim.gameObject.SetActive(p != Panel.None && p != Panel.Title);
            dim.color = p == Panel.Confirm ? new Color(Dim.r, Dim.g, Dim.b, 0.6f) : Dim;
            if (p == Panel.Title) panels[Panel.Title].gameObject.SetActive(true);
            if (p == Panel.Confirm) panels[Panel.Title].gameObject.SetActive(true);   // 確認の窓はタイトルの上に重ねる
            if (p == Panel.Settings && settingsFrom == Panel.Title) panels[Panel.Title].gameObject.SetActive(false);
            EventSystem.current?.SetSelectedGameObject(null);
            switch (p)
            {
                case Panel.Title: RefreshTitle(); break;
                case Panel.Confirm: EventSystem.current?.SetSelectedGameObject(confirmCancel.gameObject); break;
                case Panel.Menu: RefreshMenu(); break;
                case Panel.Map: RefreshMap(); break;
                case Panel.Records: RefreshRecords(); break;
                case Panel.Settings: RefreshSettings(); break;
                case Panel.Ending: RefreshEnding(); break;
            }
            // 確認の窓は、タイトルより手前
            if (p == Panel.Confirm) panels[Panel.Confirm].SetAsLastSibling();
        }

        // ------------------------------------------------------------ 作る

        void Build()
        {
            canvas = UiKit.MakeCanvas(transform, "ScreensCanvas", 120);
            canvas.gameObject.AddComponent<GraphicRaycaster>();
            root = (RectTransform)canvas.transform;
            dim = UiKit.Img(root, "Dim", null, Vector2.zero, Vector2.zero);
            dim.rectTransform.anchorMin = Vector2.zero;
            dim.rectTransform.anchorMax = Vector2.one;
            dim.raycastTarget = true;   // 後ろのゲームを押せないように
            dim.color = Dim;
            BuildTitle();
            BuildConfirm();
            BuildMenu();
            BuildMap();
            BuildRecords();
            BuildSettings();
            BuildEnding();
            Show(Panel.None);
        }

        RectTransform NewPanel(Panel p, Vector2 anchor)
        {
            var g = UiKit.Group(root, p.ToString(), anchor, Vector2.zero);
            panels[p] = g;
            return g;
        }

        /// <summary>横長のボタン（通常 → 指を乗せる・選ぶと黄色 → 押すと沈んで暗く）。</summary>
        static Button PillButton(Transform parent, string name, Vector2 center, Vector2 size, string key, string icon, float font, System.Action onClick,
                                 string sprite = "plate_pill", Color? textColor = null)
        {
            var g = UiKit.Group(parent, name, new Vector2(0.5f, 0.5f), center);
            var plate = UiKit.PillAt(g, "Plate", sprite, Vector2.zero, size);
            plate.raycastTarget = true;
            var b = g.gameObject.AddComponent<Button>();
            b.targetGraphic = plate;
            if (sprite == "plate_pill")
            {
                b.transition = Selectable.Transition.SpriteSwap;
                b.spriteState = new SpriteState
                {
                    highlightedSprite = UiKit.S("plate_pill_sel"),
                    selectedSprite = UiKit.S("plate_pill_sel"),
                    pressedSprite = UiKit.S("plate_pill_press"),
                };
            }
            else b.transition = Selectable.Transition.None;
            var label = UiKit.Localize(UiKit.Text(g, "Label", "", font, textColor ?? UiKit.Ink), key);
            label.alignment = TextAlignmentOptions.Center;
            label.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            label.rectTransform.sizeDelta = new Vector2(size.x - 40, size.y);
            float iconSize = size.y * 0.62f;
            if (icon != null)
            {
                label.rectTransform.anchoredPosition = new Vector2(iconSize * 0.5f + 6, 0);
                var ic = UiKit.Img(g, "Icon", icon, Vector2.zero, Vector2.one * iconSize);
                // 文字の左に置く（文字の長さで動かす）
                b.gameObject.AddComponent<IconBeforeLabel>().Init(ic.rectTransform, label, iconSize);
            }
            b.onClick.AddListener(() => onClick());
            return b;
        }

        static Image Board(Transform parent, Vector2 center, Vector2 size) =>
            UiKit.Sliced(parent, "Board", "plate_bubble", center + new Vector2(-size.x * 0.5f, size.y * 0.5f), size, 0.7f, new Vector4(24, 22, 0, 10));

        // ---- S1 タイトル
        void BuildTitle()
        {
            var p = NewPanel(Panel.Title, new Vector2(0, 0.5f));
            var logo = UiKit.Localize(UiKit.Text(p, "Logo", "", 120, Color.white, true, true), "title.name");
            logo.rectTransform.anchoredPosition = new Vector2(110, 300);
            continueBtn = PillButton(p, "Continue", new Vector2(420, 70), new Vector2(540, 116), "title.continue", null, 52, Continue, "plate_pill_sel");
            PillButton(p, "New", new Vector2(420, -70), new Vector2(540, 116), "title.new", null, 50, NewGame);
            PillButton(p, "Settings", new Vector2(420, -210), new Vector2(540, 116), "title.settings", "ui_gear", 50, () => OpenSettings(Panel.Title));
            // 続きからの横に、記録を小さく（色の割合と、見つけた型の数）
            recordChip = UiKit.Group(p, "Record", new Vector2(0.5f, 0.5f), new Vector2(0, 70));
            recordChipPlate = UiKit.PillAt(recordChip, "Plate", "plate_pill", new Vector2(150, 0), new Vector2(300, 74));
            UiKit.Img(recordChip, "Pie", "ui_pie", new Vector2(34, 0), new Vector2(48, 48));
            recordMoldsIcon = UiKit.Img(recordChip, "Molds", "ui_molds", new Vector2(168, 0), new Vector2(48, 48));
            recordChipText = UiKit.Text(recordChip, "Text", "", 34, UiKit.Ink);
            recordChipText.rectTransform.anchoredPosition = new Vector2(64, 0);
            recordMoldsText = UiKit.Text(recordChip, "Molds", "", 34, UiKit.Ink);
            recordChip.anchoredPosition = new Vector2(720, 70);
        }

        void RefreshTitle()
        {
            bool has = SaveSystem.Decode(SaveSystem.Instance?.Store?.Read(), out var d) == LoadStatus.Ok;
            continueBtn.gameObject.SetActive(has);
            recordChip.gameObject.SetActive(has);
            if (has)
            {
                int pct = System.Math.Min(100, d.fountains.Count * 20 + d.drops.Count);
                recordChipText.text = $"{pct}%";
                recordMoldsText.text = $"{d.molds.Count}/{Molds.Ring.Length}";
                // 文字の長さに合わせて、型の印・数・板の幅を決める（かさならないように）
                float x = 64 + recordChipText.GetPreferredValues(recordChipText.text).x + 22;
                recordMoldsIcon.rectTransform.anchoredPosition = new Vector2(x + 24, 0);
                recordMoldsText.rectTransform.anchoredPosition = new Vector2(x + 56, 0);
                float w = x + 56 + recordMoldsText.GetPreferredValues(recordMoldsText.text).x + 26;
                UiKit.Place(recordChipPlate, new Vector2(0, 37), new Vector2(w, 74), 74f / 160f, new Vector4(24, 22, 0, 10));
            }
        }

        // ---- S9 確認の窓
        void BuildConfirm()
        {
            var p = NewPanel(Panel.Confirm, new Vector2(0.5f, 0.5f));
            p.anchoredPosition = new Vector2(430, -10);   // 続きからの横の記録にかぶらない所
            Board(p, Vector2.zero, new Vector2(620, 270));
            var q = UiKit.Localize(UiKit.Text(p, "Q", "", 40, UiKit.Ink), "confirm.new.q");
            q.alignment = TextAlignmentOptions.Center;
            q.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            q.rectTransform.anchoredPosition = new Vector2(0, 82);
            var warn = UiKit.Localize(UiKit.Text(p, "Warn", "", 32, UiKit.Warn), "confirm.new.warn");
            warn.alignment = TextAlignmentOptions.Center;
            warn.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            warn.rectTransform.anchoredPosition = new Vector2(20, 26);
            UiKit.Img(p, "WarnIcon", "ui_warn", new Vector2(-200, 26), new Vector2(44, 44));
            PillButton(p, "Yes", new Vector2(-125, -66), new Vector2(220, 88), "title.new", null, 36, ConfirmNew, "plate_pill_warn", Color.white);
            confirmCancel = PillButton(p, "Cancel", new Vector2(125, -66), new Vector2(220, 88), "confirm.cancel", null, 36, () => Show(Panel.Title));
        }

        // ---- S3 メニュー
        void BuildMenu()
        {
            var p = NewPanel(Panel.Menu, new Vector2(0, 0.5f));
            float x = 420, y = 250, step = 116;
            PillButton(p, "Map", new Vector2(x, y), new Vector2(440, 100), "menu.map", "ui_map", 46, () => Show(Panel.Map));
            PillButton(p, "Records", new Vector2(x, y - step), new Vector2(440, 100), "menu.records", "ui_record", 46, () => Show(Panel.Records));
            PillButton(p, "Settings", new Vector2(x, y - step * 2), new Vector2(440, 100), "menu.settings", "ui_gear", 46, () => OpenSettings(Panel.Menu));
            PillButton(p, "Title", new Vector2(x, y - step * 3), new Vector2(440, 100), "menu.title", "ui_home", 46, ToTitle);
            PillButton(p, "Close", new Vector2(x, y - step * 4 - 6), new Vector2(260, 80), "menu.close", "ui_close", 36, CloseMenu);
            // 今の色の割合（小さく）
            var chip = UiKit.Group(p, "Color", new Vector2(0.5f, 0.5f), new Vector2(x, y + 110));
            UiKit.PillAt(chip, "Plate", "plate_pill", Vector2.zero, new Vector2(200, 64));
            UiKit.Img(chip, "Pie", "ui_pie", new Vector2(-52, 0), new Vector2(44, 44));
            menuColor = UiKit.Text(chip, "Text", "", 32, UiKit.Ink);
            menuColor.rectTransform.anchoredPosition = new Vector2(-22, 0);
        }

        void RefreshMenu()
        {
            var pr = GameState.Instance != null ? GameState.Instance.Progress : null;
            menuColor.text = $"{(pr != null ? pr.ColorPercent : 0)}%";
        }

        // ---- S4 地図
        static readonly Dictionary<string, Color32> RegionColor = new Dictionary<string, Color32>
        {
            ["0"] = new Color32(0x9C, 0xC4, 0x6E, 255), ["1"] = new Color32(0x77, 0xAE, 0x5A, 255), ["2"] = new Color32(0xE8, 0xA9, 0xC0, 255),
            ["3"] = new Color32(0xEB, 0xCB, 0x62, 255), ["4"] = new Color32(0x98, 0xBC, 0xE6, 255), ["5"] = new Color32(0xA0, 0x6E, 0x58, 255),
        };
        const float MapScale = 0.58f;   // 平面図の px → 画面の px

        void BuildMap()
        {
            var p = NewPanel(Panel.Map, new Vector2(0.5f, 0.5f));
            Board(p, new Vector2(0, 10), new Vector2(MapLayout.Width * MapScale + 80, MapLayout.Height * MapScale + 60));
            mapArea = UiKit.Group(p, "Map", new Vector2(0.5f, 0.5f), new Vector2(0, 10));
            mapArea.sizeDelta = new Vector2(MapLayout.Width, MapLayout.Height) * MapScale;
            // 島（砂の色）
            var island = UiKit.Sliced(mapArea, "Island", "plate_bubble", new Vector2(-MapLayout.Width * MapScale * 0.5f + 70, MapLayout.Height * MapScale * 0.5f - 30), new Vector2(MapLayout.Width * MapScale - 160, MapLayout.Height * MapScale - 60), 1.2f, new Vector4(24, 22, 0, 10));
            island.color = new Color32(0xF0, 0xE4, 0xC6, 255);
            PillButton(p, "Back", new Vector2(-MapLayout.Width * MapScale * 0.5f - 170, -MapLayout.Height * MapScale * 0.5f + 40), new Vector2(200, 76), "menu.back", "ui_back", 34, () => Show(Panel.Menu));   // 板の左の外
        }

        Vector2 MapPos(float px, float py) => new Vector2((px - MapLayout.Width * 0.5f) * MapScale, (MapLayout.Height * 0.5f - py) * MapScale);

        Image MapIcon(string sprite, float px, float py, float size, float alpha = 1f)
        {
            var img = UiKit.Img(mapArea, sprite, sprite, MapPos(px, py), Vector2.one * size);
            var c = img.color; c.a = alpha; img.color = c;
            mapDynamic.Add(img.gameObject);
            return img;
        }

        void RefreshMap()
        {
            foreach (var g in mapDynamic) Destroy(g);
            mapDynamic.Clear();
            var pr = GameState.Instance != null ? GameState.Instance.Progress : null;
            MapSpringIcons = 0;
            MapFogCount = 0;
            foreach (var r in MapLayout.Regions)
            {
                bool visited = pr != null && pr.Visited(r.id);
                bool colored = r.id == "0" || (r.fountain != null && pr != null && pr.HasFountain(r.fountain));
                var disc = MapIcon("disc", r.x, r.y, r.r * 2 * MapScale);
                disc.color = !visited ? new Color32(0xC9, 0xC4, 0xBD, 255) : colored ? RegionColor[r.id] : new Color32(0xB8, 0xB0, 0xA6, 255);
                if (!visited)
                {
                    // まだ行っていない地方：霧（色の泉の位置だけ、うっすら）
                    MapIcon("ui_fog", r.x, r.y, r.r * 1.25f * MapScale, 0.8f);
                    MapFogCount++;
                    if (r.fountain != null) MapIcon("ui_fountainOff", r.fx, r.fy, 44, 0.35f);
                    continue;
                }
                var label = UiKit.Text(mapArea, "Label", Tune.T("region." + r.id), 28, UiKit.Ink);
                label.alignment = TextAlignmentOptions.Center;
                label.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                // 名前は円の縁の近く（村は南、ほかは北。粘土の泉や今いる場所とかさならない所）
                label.rectTransform.anchoredPosition = MapPos(r.x, r.y + (r.id == "0" ? 0.62f : -0.62f) * r.r);
                mapDynamic.Add(label.gameObject);
                if (r.fountain != null)
                    MapIcon(pr.HasFountain(r.fountain) ? "ui_fountainOn" : "ui_fountainOff", r.fx, r.fy, 64);
            }
            // 粘土の泉（作ってある地方の分）
            void Spring(string id)
            {
                if (pr == null || !SaveSystem.SpringPoint(id, out var w)) return;
                bool regionVisited = id == Village.SpringId || pr.Visited(id.Substring(1, 1));   // "r1.spring2" → 地方 "1"
                if (!regionVisited) return;
                MapLayout.ToMap(w.x, w.z, out float px, out float py);
                bool here = pr.LastSpring == id, touched = pr.Touched(id);
                MapIcon(here ? "ui_springHere" : "ui_spring", px, py, here ? 62 : 52, touched || here ? 1f : 0.35f);
                MapSpringIcons++;
            }
            Spring(Village.SpringId);
            for (int i = 1; i <= Region1.Springs.Length; i++) Spring("r1.spring" + i);
            for (int i = 1; i <= Region2.Springs.Length; i++) Spring("r2.spring" + i);
            for (int i = 1; i <= Region3.Springs.Length; i++) Spring("r3.spring" + i);
            for (int i = 1; i <= Region4.Springs.Length; i++) Spring("r4.spring" + i);
            for (int i = 1; i <= Region5.Springs.Length; i++) Spring("r5.spring" + i);
            // 今いる場所（向きつき）
            var player = FindObjectOfType<PlayerMotor>();
            if (player != null)
            {
                var t = player.transform;
                MapLayout.ToMap(t.position.x, t.position.z, out float px, out float py);
                var me = MapIcon("ui_here", px, py, 64);
                me.rectTransform.localRotation = Quaternion.Euler(0, 0, -MapLayout.ToMapHeading(t.eulerAngles.y));
                MapPlayerAt = new Vector2(px, py);
            }
        }

        // ---- S5 記録
        void BuildRecords()
        {
            var p = NewPanel(Panel.Records, new Vector2(0.5f, 0.5f));
            Board(p, new Vector2(0, 0), new Vector2(1500, 560));
            // 色の割合（円グラフ）
            var pie = UiKit.Group(p, "Pie", new Vector2(0.5f, 0.5f), new Vector2(-560, 20));
            var back = UiKit.Img(pie, "Edge", "disc", Vector2.zero, Vector2.one * 256);
            back.color = UiKit.Ink;
            var cream = UiKit.Img(pie, "Back", "disc", Vector2.zero, Vector2.one * 232);
            cream.color = UiKit.Cream;
            pieFill = UiKit.Img(pie, "Fill", "disc", Vector2.zero, Vector2.one * 232);
            pieFill.color = new Color32(0x86, 0xD4, 0x6A, 255);
            pieFill.type = Image.Type.Filled;
            pieFill.fillMethod = Image.FillMethod.Radial360;
            pieFill.fillOrigin = (int)Image.Origin360.Top;
            pieFill.fillClockwise = true;
            pieText = UiKit.Text(pie, "Pct", "", 58, Color.white, true, true);
            pieText.alignment = TextAlignmentOptions.Center;
            pieText.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            pieText.rectTransform.anchoredPosition = Vector2.zero;
            Caption(pie, "records.color", new Vector2(0, -160));
            // 見つけた型（5＋4 の2段）
            var molds = UiKit.Group(p, "Molds", new Vector2(0.5f, 0.5f), new Vector2(-110, 20));
            for (int i = 0; i < Molds.Ring.Length; i++)
            {
                int row = i < 5 ? 0 : 1, col = i < 5 ? i : i - 5;
                var c = new Vector2((col - 2) * 112 + (row == 1 ? 56 : 0), row == 0 ? 60 : -60);
                var plate = UiKit.Round(molds, "Plate" + i, "plate_round", c, 100);
                var icon = UiKit.Img(molds, "Icon" + i, "mold_" + Molds.Ring[i], c, new Vector2(72, 72));
                var q = UiKit.Text(molds, "Q" + i, "？", 46, new Color32(0x6E, 0x5E, 0x52, 255));
                q.alignment = TextAlignmentOptions.Center;
                q.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                q.rectTransform.sizeDelta = new Vector2(80, 60);
                q.rectTransform.anchoredPosition = c;
                moldSlots.Add((Molds.Ring[i], plate, icon, q));
            }
            Caption(molds, "records.molds", new Vector2(0, -160));
            // 倒した敵・作った道具・色のしずく
            enemiesText = Stat(p, new Vector2(470, 130), "ui_enemy", "records.enemies");
            toolsText = Stat(p, new Vector2(470, 20), "ui_tool", "records.tools");
            dropsText = Stat(p, new Vector2(470, -90), "ui_drop", "records.drops");
            PillButton(p, "Back", new Vector2(-620, -228), new Vector2(200, 76), "menu.back", "ui_back", 34, () => Show(Panel.Menu));
        }

        static void Caption(Transform parent, string key, Vector2 at)
        {
            var t = UiKit.Localize(UiKit.Text(parent, "Caption", "", 28, UiKit.Ink), key);
            t.alignment = TextAlignmentOptions.Center;
            t.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            t.rectTransform.anchoredPosition = at;
        }

        static TextMeshProUGUI Stat(Transform parent, Vector2 center, string icon, string key)
        {
            var g = UiKit.Group(parent, key, new Vector2(0.5f, 0.5f), center);
            UiKit.PillAt(g, "Plate", "plate_pill", Vector2.zero, new Vector2(440, 92));
            UiKit.Img(g, "Icon", icon, new Vector2(-170, 0), new Vector2(64, 64));
            var label = UiKit.Localize(UiKit.Text(g, "Label", "", 34, UiKit.Ink), key);
            label.rectTransform.anchoredPosition = new Vector2(-128, 0);
            var v = UiKit.Text(g, "Value", "", 42, UiKit.Ink);
            v.alignment = TextAlignmentOptions.MidlineRight;
            v.rectTransform.pivot = new Vector2(1, 0.5f);
            v.rectTransform.anchoredPosition = new Vector2(190, 0);
            return v;
        }

        void RefreshRecords()
        {
            var pr = GameState.Instance != null ? GameState.Instance.Progress : new GameProgress();
            pieFill.fillAmount = RecordRules.ColorFraction(pr);
            pieText.text = $"{pr.ColorPercent}%";
            foreach (var (mold, plate, icon, q) in moldSlots)
            {
                var slot = RecordRules.Slot(pr, mold);
                plate.sprite = UiKit.S(slot == MoldSlot.Owned ? "plate_round" : "plate_round_missing");
                icon.gameObject.SetActive(slot != MoldSlot.Hidden);
                icon.color = slot == MoldSlot.Owned ? Color.white : new Color(0.23f, 0.16f, 0.13f, 0.35f);   // 影
                q.gameObject.SetActive(slot != MoldSlot.Owned);
            }
            enemiesText.text = pr.EnemiesDefeated.ToString();
            toolsText.text = pr.ToolsMade.ToString();
            dropsText.text = $"{pr.DropCount}/{GameProgress.TotalDrops}";
        }

        // ---- S7 エンディング（T-204）
        void BuildEnding()
        {
            var p = NewPanel(Panel.Ending, new Vector2(0.5f, 0.5f));
            Board(p, new Vector2(0, -20), new Vector2(1320, 860));
            var title = UiKit.Localize(UiKit.Text(p, "Title", "", 72, Color.white, true, true), "ending.title");
            title.alignment = TextAlignmentOptions.Center;
            title.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            title.rectTransform.sizeDelta = new Vector2(1200, 100);
            title.rectTransform.anchoredPosition = new Vector2(0, 330);
            var sub = UiKit.Localize(UiKit.Text(p, "Sub", "", 34, UiKit.Ink), "ending.sub");
            sub.alignment = TextAlignmentOptions.Center;
            sub.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            sub.rectTransform.sizeDelta = new Vector2(1200, 60);
            sub.rectTransform.anchoredPosition = new Vector2(0, 250);
            endColor = Stat(p, new Vector2(-250, 150), "ui_drop", "records.color");
            endMolds = Stat(p, new Vector2(250, 150), "ui_tool", "records.molds");
            endEnemies = Stat(p, new Vector2(-250, 40), "ui_enemy", "records.enemies");
            endTools = Stat(p, new Vector2(250, 40), "ui_tool", "records.tools");
            endDrops = Stat(p, new Vector2(-250, -70), "ui_drop", "records.drops");
            endTime = Stat(p, new Vector2(250, -70), "ui_replay", "ending.time");
            endPerfect = UiKit.Localize(UiKit.Text(p, "Perfect", "", 40, new Color32(0xE0, 0x8A, 0x2A, 255), true), "ending.perfect");
            endPerfect.alignment = TextAlignmentOptions.Center;
            endPerfect.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            endPerfect.rectTransform.sizeDelta = new Vector2(1200, 60);
            endPerfect.rectTransform.anchoredPosition = new Vector2(0, -170);
            PillButton(p, "Title", new Vector2(0, -300), new Vector2(440, 100), "menu.title", "ui_home", 46, ToTitle);
        }

        void RefreshEnding()
        {
            var pr = GameState.Instance != null ? GameState.Instance.Progress : new GameProgress();
            endColor.text = $"{pr.ColorPercent}%";
            endMolds.text = $"{pr.MoldCount}/{Molds.Ring.Length}";
            endEnemies.text = pr.EnemiesDefeated.ToString();
            endTools.text = pr.ToolsMade.ToString();
            endDrops.text = $"{pr.DropCount}/{GameProgress.TotalDrops}";
            endTime.text = RecordRules.PlayTime(pr.PlaySeconds);
            endPerfect.gameObject.SetActive(pr.ColorPercent >= 100);
            var btn = panels[Panel.Ending].Find("Title");
            if (btn != null) EventSystem.current?.SetSelectedGameObject(btn.gameObject);
        }

        // ---- S6 設定
        void BuildSettings()
        {
            var p = NewPanel(Panel.Settings, new Vector2(0, 0.5f));
            var c = new Vector2(500, 0);
            Board(p, c, new Vector2(880, 900));
            float y = 360, rowStep = 96, labelX = c.x - 360, ctrlX = c.x + 150;
            Row(p, "ui_lang", "settings.lang", labelX, y);
            Segmented(p, new Vector2(ctrlX, y), new[] { ("ja", "settings.lang.ja"), ("en", "settings.lang.en") }, langSeg, v => GameSettings.Set(s => s.lang = v));
            y -= rowStep;
            Row(p, "ui_music", "settings.bgm", labelX, y);
            bgm = MakeSlider(p, new Vector2(ctrlX, y), 340, 0, 1, v => GameSettings.Set(s => s.bgm = v));
            y -= rowStep * 0.8f;
            Row(p, "ui_sound", "settings.se", labelX, y);
            se = MakeSlider(p, new Vector2(ctrlX, y), 340, 0, 1, v => GameSettings.Set(s => s.se = v));
            y -= rowStep * 0.8f;
            Row(p, "ui_eye", "settings.look", labelX, y);
            look = MakeSlider(p, new Vector2(ctrlX, y), 340, SettingsRules.MinLook, SettingsRules.MaxLook, v => GameSettings.Set(s => s.look = v));
            y -= rowStep;
            Row(p, "ui_quality", "settings.quality", labelX, y);
            Segmented(p, new Vector2(ctrlX, y), new[] { ("auto", "settings.quality.auto"), ("high", "settings.quality.high"), ("low", "settings.quality.low") }, qualitySeg, v => GameSettings.Set(s => s.quality = v));
            y -= rowStep;
            Row(p, "ui_replay", "settings.tips", labelX, y);
            PillButton(p, "Tips", new Vector2(ctrlX, y), new Vector2(330, 80), "settings.tips.button", null, 34, () =>
            {
                tipsAgain = true;
                FindObjectOfType<Hud>()?.Push(Tune.T("settings.tips.done"), "ui_replay", false);
            });
            y -= rowStep + 10;
            // クレジット
            var credits = UiKit.Group(p, "Credits", new Vector2(0.5f, 0.5f), new Vector2(c.x, y - 30));
            UiKit.Sliced(credits, "Box", "seg_bg", new Vector2(-390, 80), new Vector2(780, 160), 0.5f, new Vector4(24, 22, 0, 10)).color = new Color(1, 1, 1, 0.9f);
            float cy = 46;
            foreach (var (k, v) in new[] { ("credits.font", "credits.font.v"), ("credits.se", "credits.pending"), ("credits.bgm", "credits.pending"), ("credits.models", "credits.models.v") })
            {
                var a = UiKit.Localize(UiKit.Text(credits, "K", "", 24, UiKit.Ink), k);
                a.rectTransform.anchoredPosition = new Vector2(-360, cy);
                var b = UiKit.Localize(UiKit.Text(credits, "V", "", 24, UiKit.Ink, bold: false), v);
                b.rectTransform.anchoredPosition = new Vector2(-160, cy);
                cy -= 32;
            }
            PillButton(p, "Back", new Vector2(c.x - 310, -380), new Vector2(200, 76), "menu.back", "ui_back", 34, Back);
        }

        static void Row(Transform p, string icon, string key, float x, float y)
        {
            UiKit.Img(p, "Icon", icon, new Vector2(x, y), new Vector2(56, 56));
            var t = UiKit.Localize(UiKit.Text(p, "Label", "", 34, UiKit.Ink), key);
            t.rectTransform.anchoredPosition = new Vector2(x + 44, y);
            t.rectTransform.sizeDelta = new Vector2(230, 50);   // 英語の長い言葉は小さくする
            t.enableAutoSizing = true;
            t.fontSizeMin = 22;
            t.fontSizeMax = 34;
        }

        static void Segmented(Transform p, Vector2 center, (string value, string key)[] options, List<(string, Image)> into, System.Action<string> pick)
        {
            float w = options.Length == 2 ? 330 : 330, h = 76, ow = (w - 20) / options.Length;
            var g = UiKit.Group(p, "Seg", new Vector2(0.5f, 0.5f), center);
            UiKit.PillAt(g, "Bg", "seg_bg", Vector2.zero, new Vector2(w, h));
            for (int i = 0; i < options.Length; i++)
            {
                var (value, key) = options[i];
                var oc = new Vector2(-w * 0.5f + 10 + ow * (i + 0.5f), 0);
                var sel = UiKit.PillAt(g, "Sel" + i, "plate_pill_sel", oc, new Vector2(ow, h - 14));
                var hit = UiKit.Img(g, "Hit" + i, null, oc, new Vector2(ow, h));
                hit.color = new Color(1, 1, 1, 0);
                hit.raycastTarget = true;
                var b = hit.gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                b.onClick.AddListener(() => pick(value));
                var t = UiKit.Localize(UiKit.Text(g, "Label" + i, "", options.Length == 2 ? 30 : 32, UiKit.Ink), key);
                t.alignment = TextAlignmentOptions.Center;
                t.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                t.rectTransform.sizeDelta = new Vector2(ow, h);
                t.rectTransform.anchoredPosition = oc;
                into.Add((value, sel));
            }
        }

        static Slider MakeSlider(Transform p, Vector2 center, float width, float min, float max, System.Action<float> onChange)
        {
            var g = UiKit.Group(p, "Slider", new Vector2(0.5f, 0.5f), center);
            g.sizeDelta = new Vector2(width, 44);
            UiKit.PillAt(g, "Track", "slider_track", Vector2.zero, new Vector2(width, 44));
            var fillArea = UiKit.Group(g, "FillArea", new Vector2(0.5f, 0.5f), Vector2.zero);
            fillArea.anchorMin = Vector2.zero; fillArea.anchorMax = Vector2.one;
            fillArea.offsetMin = new Vector2(8, 8); fillArea.offsetMax = new Vector2(-8, -8);
            var fill = UiKit.Img(fillArea, "Fill", "gauge_fill", Vector2.zero, Vector2.zero);
            fill.type = Image.Type.Sliced;
            fill.pixelsPerUnitMultiplier = 3.5f;
            var handleArea = UiKit.Group(g, "HandleArea", new Vector2(0.5f, 0.5f), Vector2.zero);
            handleArea.anchorMin = Vector2.zero; handleArea.anchorMax = Vector2.one;
            handleArea.offsetMin = new Vector2(22, 0); handleArea.offsetMax = new Vector2(-22, 0);
            var knob = UiKit.Img(handleArea, "Knob", "knob", Vector2.zero, new Vector2(78, 34));
            knob.preserveAspect = true;
            knob.raycastTarget = true;
            var s = g.gameObject.AddComponent<Slider>();
            s.fillRect = fill.rectTransform;
            s.handleRect = knob.rectTransform;
            s.targetGraphic = knob;
            s.direction = Slider.Direction.LeftToRight;
            s.minValue = min;
            s.maxValue = max;
            s.transition = Selectable.Transition.None;
            s.onValueChanged.AddListener(v => onChange(v));
            return s;
        }

        void RefreshSettings()
        {
            if (bgm == null) return;
            var s = GameSettings.Current;
            foreach (var (v, sel) in langSeg) sel.gameObject.SetActive(v == (s.lang == "" ? (Tune.Text.Current == TextTable.Lang.Ja ? "ja" : "en") : s.lang));
            foreach (var (v, sel) in qualitySeg) sel.gameObject.SetActive(v == s.quality);
            bgm.SetValueWithoutNotify(s.bgm);
            se.SetValueWithoutNotify(s.se);
            look.SetValueWithoutNotify(s.look);
        }

        public static void AutoAttach() => new GameObject("GameScreens").AddComponent<GameScreens>();
    }

    /// <summary>ボタンのアイコンを、文字のすぐ左に置く（言語で文字の長さが変わっても）。</summary>
    public class IconBeforeLabel : MonoBehaviour
    {
        RectTransform icon;
        TextMeshProUGUI label;
        float size;
        string last;

        public void Init(RectTransform icon, TextMeshProUGUI label, float size) { this.icon = icon; this.label = label; this.size = size; Layout(); }

        void LateUpdate() { if (label != null && label.text != last) Layout(); }

        void Layout()
        {
            last = label.text;
            float tw = label.GetPreferredValues(label.text).x;
            float total = size + 12 + tw;
            icon.anchoredPosition = new Vector2(-total * 0.5f + size * 0.5f, 0);
            label.rectTransform.anchoredPosition = new Vector2(-total * 0.5f + size + 12 + tw * 0.5f, 0);
        }
    }
}
