using Nendo.Core;
using UnityEngine;

namespace Nendo.Game
{
    /// <summary>ゲームでの保存先：PlayerPrefs（WebGL では IndexedDB に入る）。</summary>
    public sealed class PlayerPrefsSaveStore : ISaveStore
    {
        public const string Key = "nendo.save";
        public string Read() => PlayerPrefs.HasKey(Key) ? PlayerPrefs.GetString(Key) : null;
        public void Write(string json) { PlayerPrefs.SetString(Key, json); PlayerPrefs.Save(); }
        public void Delete() { PlayerPrefs.DeleteKey(Key); PlayerPrefs.Save(); }
    }

    /// <summary>
    /// 自動保存と、続きから遊ぶための読み込み（R-SAVE-03、設計 9、T-114）。
    /// 保存するとき：粘土の泉に触れる、型・色の泉・色のしずくを取る（メニューの「タイトルへ」は T-115 でつなぐ）。
    /// 読み込むと：持っている型・道具・ハート・粘土・取った物・色の戻った地方がそろい、最後に触った粘土の泉から始まる。
    /// 練習を最後まで終えていなければ、練習は最初からやり直す（柵や的を、途中の形に戻さないため）。
    /// </summary>
    public class SaveSystem : MonoBehaviour
    {
        public static SaveSystem Instance { get; private set; }
        public static System.Action OnSaved;

        public ISaveStore Store;
        public PlayerMotor Player;
        public VillageTutorial Tutorial;
        public int Saves { get; private set; }
        public LoadStatus LastLoad { get; private set; } = LoadStatus.None;

        PlayerKnead knead;
        int lastToolsMade;

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        void OnEnable()
        {
            GameState.OnMold += SaveOn;
            GameState.OnDrop += SaveOn;
            GameState.OnFountain += SaveOn;
            ClaySpring.OnTouched += OnSpring;
            Enemy.OnDefeated += OnEnemy;
            BossDekahei.OnDefeated += OnBoss;
            BossWataame.OnDefeated += OnBoss2;
            BossBuriki.OnDefeated += OnBoss3;
            BossRaiun.OnDefeated += OnBoss4;
            BossNigoriOu.OnDefeated += OnBoss5;
        }

        void OnDisable()
        {
            GameState.OnMold -= SaveOn;
            GameState.OnDrop -= SaveOn;
            GameState.OnFountain -= SaveOn;
            ClaySpring.OnTouched -= OnSpring;
            Enemy.OnDefeated -= OnEnemy;
            BossDekahei.OnDefeated -= OnBoss;
            BossWataame.OnDefeated -= OnBoss2;
            BossBuriki.OnDefeated -= OnBoss3;
            BossRaiun.OnDefeated -= OnBoss4;
            BossNigoriOu.OnDefeated -= OnBoss5;
        }

        void SaveOn(string _) => Save();
        void OnSpring(ClaySpring s) => Save();
        void OnEnemy(Enemy e) { var p = Progress; if (p != null) p.EnemiesDefeated++; }
        void OnBoss(BossDekahei b) { var p = Progress; if (p != null) p.EnemiesDefeated++; }
        void OnBoss2(BossWataame b) { var p = Progress; if (p != null) p.EnemiesDefeated++; }
        void OnBoss3(BossBuriki b) { var p = Progress; if (p != null) p.EnemiesDefeated++; }
        void OnBoss4(BossRaiun b) { var p = Progress; if (p != null) p.EnemiesDefeated++; }
        /// <summary>にごり王を倒した：クリアを記録して保存（エンディングは GameScreens）。</summary>
        void OnBoss5(BossNigoriOu b) { var p = Progress; if (p == null) return; p.EnemiesDefeated++; Save(); }

        static GameProgress Progress => GameState.Instance != null ? GameState.Instance.Progress : null;

        void Update()
        {
            var p = Progress;
            if (p == null) return;
            if (GameFlow.State != FlowState.Playing) return;   // タイトルとメニューの間は数えない
            p.PlaySeconds += Time.unscaledDeltaTime;
            // 行ったことのある地方（地図）
            if (Player != null && RegionRules.Distance(Region1.Area, Player.transform.position.x, Player.transform.position.z) <= 0f) p.Visit("1");
            if (Player != null && RegionRules.Distance(Region2.Area, Player.transform.position.x, Player.transform.position.z) <= 0f) p.Visit("2");
            if (Player != null && RegionRules.Distance(Region3.Area, Player.transform.position.x, Player.transform.position.z) <= 0f) p.Visit("3");
            if (Player != null && RegionRules.Distance(Region4.Area, Player.transform.position.x, Player.transform.position.z) <= 0f) p.Visit("4");
            if (Player != null && RegionRules.Distance(Region5.Area, Player.transform.position.x, Player.transform.position.z) <= 0f) p.Visit("5");
            // 作った道具の数（こねて作れた分だけ数える）
            if (knead == null && Player != null) knead = Player.GetComponent<PlayerKnead>();
            if (knead != null && knead.ToolsMade != lastToolsMade) { p.ToolsMade += knead.ToolsMade - lastToolsMade; lastToolsMade = knead.ToolsMade; }
        }

        public static string Encode(SaveData d) => JsonUtility.ToJson(d);

        public static LoadStatus Decode(string json, out SaveData data)
        {
            data = null;
            if (string.IsNullOrWhiteSpace(json)) return LoadStatus.None;
            SaveData raw;
            try { raw = JsonUtility.FromJson<SaveData>(json); }
            catch (System.Exception) { return LoadStatus.Broken; }
            return SaveCodec.Check(raw, Tune.Data.player.hearts, Tune.Data.clay.max, out data);
        }

        /// <summary>いまの状態を書き出す。</summary>
        public void Save()
        {
            var p = Progress;
            if (Store == null || p == null || Player == null) return;
            Update();   // 作った道具の数を最新に
            var health = Player.GetComponent<PlayerHealth>();
            var clay = Player.GetComponent<PlayerClay>();
            var k = Player.GetComponent<PlayerKnead>();
            var step = Tutorial != null ? Tutorial.Logic.Step : TutorialStep.Done;
            var d = SaveCodec.Capture(p, health != null && health.Logic != null ? health.Logic.Hearts : 3,
                clay != null && clay.Gauge != null ? clay.Gauge.Amount : 0, k != null ? k.Held : null, step);
            Store.Write(Encode(d));
            Saves++;
            OnSaved?.Invoke();
        }

        /// <summary>
        /// 保存があれば読み込んで、村と主人公に入れる。村を作り、主人公を置いた直後（どの Start よりも前）に呼ぶ。
        /// 地方1 の中身（取った物、番人）は、地方を作るときに進み具合を見て合わせる（Region1.BuildSteps）。
        /// </summary>
        public LoadStatus Load(Village.Layout village)
        {
            LastLoad = Decode(Store?.Read(), out var d);
            if (LastLoad == LoadStatus.Broken || LastLoad == LoadStatus.OtherVersion)
                Debug.LogWarning($"[Save] 保存データを読めなかった（{LastLoad}）。はじめから遊ぶ");
            if (LastLoad != LoadStatus.Ok) return LastLoad;
            var p = Progress;
            if (p != null) SaveCodec.Apply(d, p);
            var health = Player.GetComponent<PlayerHealth>();
            health.Logic.SetHearts(d.hearts);
            Player.GetComponent<PlayerClay>().Gauge.Add(d.clay);
            Player.GetComponent<PlayerKnead>().StartTool = SaveCodec.HeldTool(d);
            if (d.TutorialDone && Tutorial != null)
            {
                Tutorial.Logic.Finish();
                foreach (var f in village.Fences) f.SetBroken();
                if (village.PracticeEnemy != null) village.PracticeEnemy.gameObject.SetActive(false);
            }
            // 色の戻った地方は、はじめから色がある
            foreach (var f in d.fountains)
                if (FountainPoint(f, out var at)) ColorWorld.Instance?.Restore(f, at, 70f, instant: true);
            // 最後に触った粘土の泉から
            if (SpringPoint(d.lastSpring, out var pos))
            {
                Player.transform.position = pos;
                var body = Player.GetComponent<Rigidbody>();
                if (body != null) body.position = pos;
                health.RespawnPoint = pos;
            }
            return LastLoad;
        }

        /// <summary>保存を消す（「はじめから」。T-115 でつなぐ）。</summary>
        public void Clear() => Store?.Delete();

        /// <summary>粘土の泉の名前から、その上の位置。</summary>
        public static bool SpringPoint(string id, out Vector3 pos)
        {
            pos = default;
            if (id == Village.SpringId) { pos = Village.SpringWorld + Vector3.up * 0.05f; return true; }
            if (id != null && id.StartsWith("r1.spring") && int.TryParse(id.Substring(9), out int n) && n >= 1 && n <= Region1.Springs.Length)
            {
                pos = Region1.World(Region1.Springs[n - 1]) + Vector3.up * 0.05f;
                return true;
            }
            if (id != null && id.StartsWith("r2.spring") && int.TryParse(id.Substring(9), out int n2) && n2 >= 1 && n2 <= Region2.Springs.Length)
            {
                pos = Region2.World(Region2.Springs[n2 - 1]) + Vector3.up * 0.05f;
                return true;
            }
            if (id != null && id.StartsWith("r3.spring") && int.TryParse(id.Substring(9), out int n3) && n3 >= 1 && n3 <= Region3.Springs.Length)
            {
                pos = Region3.World(Region3.Springs[n3 - 1]) + Vector3.up * 0.05f;
                return true;
            }
            if (id != null && id.StartsWith("r5.spring") && int.TryParse(id.Substring(9), out int n5) && n5 >= 1 && n5 <= Region5.Springs.Length)
            {
                pos = Region5.World(Region5.Springs[n5 - 1]) + Vector3.up * 0.05f;
                return true;
            }
            if (id != null && id.StartsWith("r4.spring") && int.TryParse(id.Substring(9), out int n4) && n4 >= 1 && n4 <= Region4.Springs.Length)
            {
                pos = Region4.World(Region4.Springs[n4 - 1]) + Vector3.up * 0.05f;
                return true;
            }
            return false;
        }

        /// <summary>色の泉の名前から、その位置（地方2〜4 は、作ったら足す）。</summary>
        public static bool FountainPoint(string id, out Vector3 pos)
        {
            pos = default;
            if (id == "green") { pos = Region1.World(Region1.Fountain); return true; }
            if (id == "pink") { pos = Region2.World(Region2.Fountain); return true; }
            if (id == "yellow") { pos = Region3.World(Region3.Fountain); return true; }
            if (id == "blue") { pos = Region4.World(Region4.Fountain); return true; }
            return false;
        }
    }
}
