using UnityEngine;

namespace Nendo.Game
{
    /// <summary>試作のシーンの入り口。部屋・主人公・カメラ・固定ステップのループを作る。</summary>
    public class PrototypeBootstrap : MonoBehaviour
    {
        void Awake()
        {
            var loop = new GameObject("SimLoop").AddComponent<SimLoop>();
            new GameObject("Fx").AddComponent<FxPresenter>();
            new GameObject("PerfProbe").AddComponent<PerfProbe>();
            new GameObject("ColorWorld").AddComponent<ColorWorld>().GreyWorld = false;   // 練習の部屋は灰色の質感を使わない
            loop.Source = new LiveInput();
            var root = new GameObject("World").transform;
            var start = Greybox.BuildRoom(root);
            var player = Greybox.SpawnPlayer(root, start);
            var clay = player.GetComponent<PlayerClay>();
            ClayPuddle.Spawn(root, new Vector3(3, 0.02f, -3), clay);
            ClayPuddle.Spawn(root, new Vector3(-4, 0.02f, -2), clay);
            // 粘土の泉（復活の場所）。泉のそばには必ず粘土だまり（R-CLAY-08）
            ClaySpring.Spawn(root, new Vector3(0, 0, -6));
            ClaySpring.Spawn(root, new Vector3(10, 1.0f, 6));
            // 的あて（練習の広場）
            firstTarget = PracticeTarget.Spawn(root, new Vector3(4.2f, 0, -1.4f)); // 粘土だまりの近く
            PracticeTarget.Spawn(root, new Vector3(-3, 0, 10));
            PracticeTarget.Spawn(root, new Vector3(4, 0, 14));
            // 仮の敵（練習用の弱いにごり兵と、ふつうのにごり兵）
            Enemy.Spawn(root, new Vector3(-10, 0.05f, 14), "practice");
            Enemy.Spawn(root, new Vector3(12, 0.05f, 16), "nigori");
            Enemy.Spawn(root, new Vector3(14, 0.05f, 12), "nigori");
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
        PracticeTarget firstTarget;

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
                $"pos {p.x:F2},{p.y:F2},{p.z:F2}  yaw {i.camYaw:F0} pitch {i.camPitch:F0}  grounded {player.Grounded}  step {SimLoop.Instance.StepCount}  clay {player.GetComponent<PlayerClay>().Gauge.Amount}  hearts {player.GetComponent<PlayerHealth>().Logic.Hearts}  tool {HeldText()} swings {player.GetComponent<PlayerToolUse>().Swings} hits {firstTarget?.Hits}");
        }

        string HeldText()
        {
            var k = player.GetComponent<PlayerKnead>();
            if (k == null || k.Logic == null) return "-";
            if (k.Logic.Active) return $"kneading {Nendo.Core.Molds.Ring[k.Logic.Selected]} size {k.Logic.Size}";
            return k.Held == null ? "none" : $"{k.Held.type} size {k.Held.size} uses {k.Held.usesLeft}";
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
                    Debug.Log($"[proto] step {st} pos {p.x:F2},{p.y:F2},{p.z:F2} move {i.moveX:F1},{i.moveY:F1} btn {i.buttons} grounded {player.Grounded} clay {player.GetComponent<PlayerClay>().Gauge.Amount} hearts {player.GetComponent<PlayerHealth>().Logic.Hearts} life {player.GetComponent<PlayerHealth>().Logic.Life} respawns {player.GetComponent<PlayerHealth>().Respawns} tool {HeldText()} swings {player.GetComponent<PlayerToolUse>().Swings} hits {firstTarget?.Hits}");
                }
            }
            // マウスで見回すために、クリックでポインタを固定する（設計 4）
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
                Cursor.lockState = CursorLockMode.Locked;
        }
    }
}
