using UnityEngine;

namespace Nendo.Game
{
    /// <summary>試作のシーンの入り口。部屋・主人公・カメラ・固定ステップのループを作る。</summary>
    public class PrototypeBootstrap : MonoBehaviour
    {
        void Awake()
        {
            var loop = new GameObject("SimLoop").AddComponent<SimLoop>();
            loop.Source = new LiveInput();
            var root = new GameObject("World").transform;
            var start = Greybox.BuildRoom(root);
            var player = Greybox.SpawnPlayer(root, start);
            var cam = Camera.main;
            if (cam == null)
            {
                cam = new GameObject("Main Camera").AddComponent<Camera>();
                cam.tag = "MainCamera";
            }
            var rig = cam.gameObject.AddComponent<CameraRig>();
            rig.Target = player.transform;
        }
    }
}
