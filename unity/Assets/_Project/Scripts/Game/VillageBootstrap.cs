using UnityEngine;

namespace Nendo.Game
{
    /// <summary>島の場面の入り口：地方0 村（T-106）と地方1 村のまわり（T-107）。地方の読み込みの分け方は T-111。</summary>
    public class VillageBootstrap : MonoBehaviour
    {
        public Village.Layout Layout { get; private set; }
        public PlayerMotor Player { get; private set; }
        public VillageTutorial Tutorial { get; private set; }
        public Region1.Layout Region1Layout { get; private set; }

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
            Layout = Village.Build(root, art);
            Region1Layout = Region1.Build(root, art);
            Player = Greybox.SpawnPlayer(root, Layout.PlayerStart);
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
            Layout?.Grass?.Draw(cam);
            Region1Layout?.Grass?.Draw(cam);
        }
    }
}
