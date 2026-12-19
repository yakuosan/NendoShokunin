using UnityEngine;

namespace Nendo.Game
{
    /// <summary>
    /// 島の場面の入り口：地方0 村（T-106）と地方1 村のまわり（T-107）。
    /// 村は最初に作り、地方1 は近づいたら少しずつ作る。遠くの地方はしまう（T-111、RegionStreamer）。
    /// </summary>
    public class VillageBootstrap : MonoBehaviour
    {
        public Village.Layout Layout { get; private set; }
        public PlayerMotor Player { get; private set; }
        public VillageTutorial Tutorial { get; private set; }
        public Region1.Layout Region1Layout { get; private set; }
        public Region2.Layout Region2Layout { get; private set; }
        public Region3.Layout Region3Layout { get; private set; }
        public Region4.Layout Region4Layout { get; private set; }
        public Region5.Layout Region5Layout { get; private set; }
        public RegionStreamer Streamer { get; private set; }
        public SaveSystem Save { get; private set; }
        /// <summary>テスト用：保存先を差しかえる（null ならゲームの保存先）。</summary>
        public static Nendo.Core.ISaveStore StoreOverride;

        /// <summary>何から始めたか（タイトル／続きから／はじめから）。</summary>
        public BootMode Mode { get; private set; }

        void Awake()
        {
            // 何から始めるか（T-115）。次に場面を作り直すときは、言われなければタイトルから
            Mode = GameFlow.NextBoot;
            GameFlow.NextBoot = BootMode.Title;
            var loop = new GameObject("SimLoop").AddComponent<SimLoop>();
            new GameObject("Fx").AddComponent<FxPresenter>();
            new GameObject("PerfProbe").AddComponent<PerfProbe>();
            new GameObject("RenderBudget").AddComponent<RenderBudget>();   // 高い画素の画面では 3D を描く大きさを抑える（T-119）
            new GameObject("GameState").AddComponent<GameState>();
            // 色を奪われた島。村だけは、はじめから色がある（R-WORLD-03）
            var color = new GameObject("ColorWorld").AddComponent<ColorWorld>();
            color.Restore("village", Vector3.zero, VillageColorRadius, instant: true);
            loop.Source = new LiveInput();
            if (StoreOverride == null) GameSettings.Load();   // 言語・視点の速さ・画質（テストでは変えない）
            var art = ArtSet.Load();
            Atmosphere.Apply(art != null ? art.sky : null);
            var root = new GameObject("World").transform;
            var r0 = new GameObject("Region_0").transform;
            r0.SetParent(root, false);
            Layout = Village.Build(r0, art);
            Player = Greybox.SpawnPlayer(root, Layout.PlayerStart);
            Streamer = RegionStreamer.Create(root, Player.transform);
            Streamer.AddBuilt(Village.Area, r0);
            Streamer.AddLazy(Region1.Area, root, t =>
            {
                Region1Layout = new Region1.Layout();
                return Region1.BuildSteps(t, art, true, Region1Layout);
            });
            Streamer.AddLazy(Region2.Area, root, t =>
            {
                Region2Layout = new Region2.Layout();
                return Region2.BuildSteps(t, art, true, Region2Layout);
            });
            Streamer.AddLazy(Region3.Area, root, t =>
            {
                Region3Layout = new Region3.Layout();
                return Region3.BuildSteps(t, art, true, Region3Layout);
            });
            Streamer.AddLazy(Region4.Area, root, t =>
            {
                Region4Layout = new Region4.Layout();
                return Region4.BuildSteps(t, art, true, Region4Layout);
            });
            Streamer.AddLazy(Region5.Area, root, t =>
            {
                Region5Layout = new Region5.Layout();
                return Region5.BuildSteps(t, art, true, Region5Layout);
            });
            var clay = Player.GetComponent<PlayerClay>();
            foreach (var p in Layout.Puddles) p.Player = clay;
            Player.transform.rotation = Quaternion.identity;
            Tutorial = new GameObject("Tutorial").AddComponent<VillageTutorial>();
            Tutorial.Layout = Layout;
            Tutorial.Player = Player;
            // 保存があれば続きから（T-114）。タイトルの「続きから／はじめから」は T-115
            Save = new GameObject("Save").AddComponent<SaveSystem>();
            Save.Store = StoreOverride ?? new PlayerPrefsSaveStore();
            Save.Player = Player;
            Save.Tutorial = Tutorial;
            if (Mode == BootMode.Continue) Save.Load(Layout);
            var cam = Camera.main;
            if (cam == null)
            {
                cam = new GameObject("Main Camera").AddComponent<Camera>();
                cam.tag = "MainCamera";
            }
            cam.farClipPlane = 200;
            var rig = cam.gameObject.AddComponent<CameraRig>();
            rig.Target = Player.transform;
            this.cam = cam;
            // タイトルの間は、村をゆっくり回って見せる（操作はできない）
            if (Mode == BootMode.Title)
            {
                rig.enabled = false;
                titleCam = cam.gameObject.AddComponent<TitleCamera>();
            }
            GameFlow.Set(Mode == BootMode.Title ? FlowState.Title : FlowState.Playing);
        }

        Camera cam;
        TitleCamera titleCam;

        /// <summary>タイトルから「はじめから」：作ってある村のまま遊び始める（保存は消す）。</summary>
        public void StartNew()
        {
            Save.Clear();
            if (titleCam != null) { Destroy(titleCam); titleCam = null; }
            var rig = cam.GetComponent<CameraRig>();
            if (rig != null) rig.enabled = true;
            Mode = BootMode.New;
            GameFlow.Set(FlowState.Playing);
        }
        public const float VillageColorRadius = 40f;

        void LateUpdate()
        {
            // しまってある地方と、作っている途中の地方の草は描かない
            foreach (var r in Streamer.Regions)
            {
                if (!r.Built || !r.Active) continue;
                if (r.Area.id == "0") Layout?.Grass?.Draw(cam);
                if (r.Area.id == "1") Region1Layout?.Grass?.Draw(cam);
            }
        }
    }
}

namespace Nendo.Game
{
    /// <summary>タイトルの背景：村の上をゆっくり回るカメラ（見た目だけ）。</summary>
    public class TitleCamera : MonoBehaviour
    {
        public Vector3 Center = new Vector3(0, 1f, -6f);
        public float Radius = 22f, Height = 9f, DegPerSecond = 4f;
        float angle = 200f;

        void LateUpdate()
        {
            angle += DegPerSecond * Time.unscaledDeltaTime;
            float a = angle * Mathf.Deg2Rad;
            transform.position = Center + new Vector3(Mathf.Sin(a) * Radius, Height, Mathf.Cos(a) * Radius);
            transform.LookAt(Center + Vector3.up * 1.5f);
        }
    }
}
