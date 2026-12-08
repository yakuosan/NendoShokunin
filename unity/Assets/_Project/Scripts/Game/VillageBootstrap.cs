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
        public RegionStreamer Streamer { get; private set; }

        void Awake()
        {
            var loop = new GameObject("SimLoop").AddComponent<SimLoop>();
            new GameObject("Fx").AddComponent<FxPresenter>();
            new GameObject("PerfProbe").AddComponent<PerfProbe>();
            new GameObject("GameState").AddComponent<GameState>();
            // 色を奪われた島。村だけは、はじめから色がある（R-WORLD-03）
            var color = new GameObject("ColorWorld").AddComponent<ColorWorld>();
            color.Restore("village", Vector3.zero, VillageColorRadius, instant: true);
            loop.Source = new LiveInput();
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
            var clay = Player.GetComponent<PlayerClay>();
            foreach (var p in Layout.Puddles) p.Player = clay;
            Player.transform.rotation = Quaternion.identity;
            Tutorial = new GameObject("Tutorial").AddComponent<VillageTutorial>();
            Tutorial.Layout = Layout;
            Tutorial.Player = Player;
            var cam = Camera.main;
            if (cam == null)
            {
                cam = new GameObject("Main Camera").AddComponent<Camera>();
                cam.tag = "MainCamera";
            }
            cam.farClipPlane = 200;
            cam.gameObject.AddComponent<CameraRig>().Target = Player.transform;
            this.cam = cam;
        }

        Camera cam;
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
