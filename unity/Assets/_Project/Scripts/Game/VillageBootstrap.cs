using UnityEngine;

namespace Nendo.Game
{
    /// <summary>地方0：村（練習の広場）の場面の入り口（T-106）。</summary>
    public class VillageBootstrap : MonoBehaviour
    {
        public Village.Layout Layout { get; private set; }
        public PlayerMotor Player { get; private set; }
        public VillageTutorial Tutorial { get; private set; }

        void Awake()
        {
            var loop = new GameObject("SimLoop").AddComponent<SimLoop>();
            new GameObject("Fx").AddComponent<FxPresenter>();
            new GameObject("PerfProbe").AddComponent<PerfProbe>();
            new GameObject("ColorWorld").AddComponent<ColorWorld>().GreyWorld = false;   // 村は色を奪われていない
            loop.Source = new LiveInput();
            var art = ArtSet.Load();
            Atmosphere.Apply(art != null ? art.sky : null);
            var root = new GameObject("World").transform;
            Layout = Village.Build(root, art);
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
        void LateUpdate() => Layout?.Grass?.Draw(cam);
    }
}
