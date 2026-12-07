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
            this.player = player;
        }

        PlayerMotor player;

        // 試作の確かめ用の表示（⑥ で消す）
        void OnGUI()
        {
            if (player == null || SimLoop.Instance == null) return;
            var p = player.transform.position;
            var i = SimLoop.Instance.LastInput;
            GUI.color = Color.black;
            GUI.Box(new Rect(8, 8, 640, 28), GUIContent.none);
            GUI.color = Color.white;
            GUI.Label(new Rect(14, 12, 640, 24),
                $"pos {p.x:F2},{p.y:F2},{p.z:F2}  yaw {i.camYaw:F0} pitch {i.camPitch:F0}  grounded {player.Grounded}  step {SimLoop.Instance.StepCount}");
        }

        int lastLogged = -1;

        void Update()
        {
            // 確かめ用：100ステップごとに位置と入力をコンソールに出す（⑥ で消す）
            if (player != null && SimLoop.Instance != null)
            {
                int st = SimLoop.Instance.StepCount;
                if (st / 100 != lastLogged)
                {
                    lastLogged = st / 100;
                    var p = player.transform.position;
                    var i = SimLoop.Instance.LastInput;
                    Debug.Log($"[proto] step {st} pos {p.x:F2},{p.y:F2},{p.z:F2} move {i.moveX:F1},{i.moveY:F1} btn {i.buttons} grounded {player.Grounded}");
                }
            }
            // マウスで見回すために、クリックでポインタを固定する（設計 4）
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
                Cursor.lockState = CursorLockMode.Locked;
        }
    }
}
