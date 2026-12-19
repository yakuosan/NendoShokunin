using UnityEngine;

namespace Nendo.Game
{
    /// <summary>
    /// 手触りの試作用の、灰色の箱の部屋（T-007）。コードで作るので、テストからも同じ部屋を作れる。
    /// </summary>
    public static class Greybox
    {
        public static Material Grey(float v)
        {
            var m = new Material(Resources.Load<Material>("Mat_Grey"));
            m.color = new Color(v, v, v * 1.02f);
            return m;
        }

        public static GameObject Box(string name, Vector3 pos, Vector3 size, float grey, Transform parent, float rotY = 0)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = size;
            g.transform.localRotation = Quaternion.Euler(0, rotY, 0);
            g.GetComponent<Renderer>().sharedMaterial = Grey(grey);
            return g;
        }

        /// <summary>部屋を作る。主人公の出発点を返す。</summary>
        public static Vector3 BuildRoom(Transform root)
        {
            Box("Floor", new Vector3(0, -0.5f, 0), new Vector3(60, 1, 60), 0.55f, root);
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f;
                var dir = Quaternion.Euler(0, a, 0) * Vector3.forward;
                Box("Wall" + i, dir * 30f + Vector3.up * 2f, new Vector3(60, 4, 1), 0.7f, root, a);
            }
            // 段差、坂、台（ジャンプと高低差を試す）
            Box("Step1", new Vector3(6, 0.25f, 6), new Vector3(3, 0.5f, 3), 0.65f, root);
            Box("Step2", new Vector3(9, 0.5f, 6), new Vector3(3, 1.0f, 3), 0.62f, root);
            var ramp = Box("Ramp", new Vector3(-6, 0.9f, 8), new Vector3(3, 0.3f, 8), 0.6f, root);
            ramp.transform.localRotation = Quaternion.Euler(-14f, 0, 0);
            Box("Pillar", new Vector3(-8, 1.5f, -6), new Vector3(1.5f, 3, 1.5f), 0.45f, root);
            return new Vector3(0, 0.05f, 0);
        }

        public static PlayerMotor SpawnPlayer(Transform root, Vector3 pos)
        {
            var g = new GameObject("Player");
            NavBake.Ignore(g);
            g.transform.SetParent(root, false);
            g.transform.position = pos;
            g.AddComponent<Rigidbody>();
            g.AddComponent<CapsuleCollider>();
            var motor = g.AddComponent<PlayerMotor>();
            g.AddComponent<PlayerHealth>();
            g.AddComponent<PlayerClay>();
            g.AddComponent<PlayerKnead>();
            g.AddComponent<PlayerAim>();
            g.AddComponent<PlayerToolUse>();
            g.AddComponent<ToolVisual>();
            g.AddComponent<AimMarker>().Aim = g.GetComponent<PlayerAim>();
            // 見た目：粘土の主人公（T-102）。プレハブがなければ、仮のカプセル
            // 見た目はステップのあいだで混ぜて動かす子（Smooth）の下に入れる（カメラのガクガク対策）
            var smooth = RenderSmoother.Attach(g);
            var heroPrefab = Resources.Load<GameObject>("Hero/Hero_A");
            if (heroPrefab != null)
            {
                var vis = Object.Instantiate(heroPrefab, smooth, false);
                vis.name = "Visual";
                vis.transform.localPosition = Vector3.zero;
                g.AddComponent<HeroAnimDriver>();
            }
            else
            {
                var vis = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                Object.Destroy(vis.GetComponent<Collider>());
                vis.name = "Visual";
                vis.transform.SetParent(smooth, false);
                float h = Tune.Data.player.capsuleHeight;
                float r = Tune.Data.player.capsuleRadius;
                vis.transform.localPosition = new Vector3(0, h * 0.5f, 0);
                vis.transform.localScale = new Vector3(r * 2, h * 0.5f, r * 2);
                var m = Grey(0.8f);
                m.color = new Color(0.85f, 0.75f, 0.6f);
                vis.GetComponent<Renderer>().sharedMaterial = m;
            }
            g.AddComponent<PlayerHurtFx>();
            return motor;
        }
    }
}
