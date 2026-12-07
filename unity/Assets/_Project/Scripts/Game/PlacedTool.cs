using System.Collections.Generic;
using Nendo.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nendo.Game
{
    /// <summary>
    /// 置いた道具（T-108、設計 5.2, 5.3）。置いてから lifeSeconds（90秒）たつと崩れて消える。
    /// はしご：壁に立てかける。壁の方へ進むと登れる（登るのは PlayerMotor）。
    /// 板：前に平らに置く。谷や川の上の足場になる。
    /// ばね：前の地面に置く。乗ると高く跳ぶ（3／4／5 m）。
    /// </summary>
    public class PlacedTool : MonoBehaviour, ISimulated
    {
        public static readonly List<PlacedTool> All = new List<PlacedTool>();

        public string Type;
        public int Size;
        public float Life;
        public int Launches { get; private set; }

        // はしご：壁の面の点、壁から外向きの向き、横の向き、下と上の高さ
        public Vector3 WallPoint, Normal, Right;
        public float BaseY, TopY;

        PlayerMotor player;
        float cooldown;

        // 置いたステップのうちに動き始める（Start を待つと、次の描画まで数えない）
        void OnEnable()
        {
            All.Add(this);
            SimLoop.Instance?.Register(this);
        }

        void OnDisable()
        {
            All.Remove(this);
            SimLoop.Instance?.Unregister(this);
        }

        PlayerMotor FindPlayer()
        {
            if (player == null)
                foreach (var m in FindObjectsOfType<PlayerMotor>()) if (m.gameObject.scene == gameObject.scene) player = m;
            return player;
        }

        public void SimStep(in InputFrame input, float dt)
        {
            Life -= dt;
            if (Life <= 0)
            {
                gameObject.SetActive(false);
                Destroy(gameObject);
                return;
            }
            if (Type != "spring" || FindPlayer() == null) return;
            cooldown -= dt;
            if (cooldown > 0) return;
            var hp = player.GetComponent<PlayerHealth>();
            if (hp != null && !hp.CanAct) return;
            var d = player.transform.position - transform.position;
            // 乗った（ばねの上に足がある）
            if (new Vector2(d.x, d.z).sqrMagnitude > 0.6f * 0.6f || d.y < -0.15f || d.y > 0.6f) return;
            player.Launch(ToolRules.SpringLaunchSpeed(Tune.Data.Tool("spring"), Size));
            cooldown = 0.5f;
            Launches++;
            Fx.Land?.Invoke(transform.position, 6f);       // ぼよんと縮む（見た目だけ）
        }

        /// <summary>登れるはしご（主人公の場所と、進む向きから）。壁の方へ進んでいるときだけ。</summary>
        public static PlacedTool LadderFor(Scene scene, Vector3 feet, Vector3 move)
        {
            foreach (var p in All)
            {
                if (p.Type != "ladder" || p.gameObject.scene != scene) continue;
                if (Vector3.Dot(move, -p.Normal) < 0.3f) continue;
                var rel = feet - p.WallPoint;
                float out_ = Vector3.Dot(rel, p.Normal), side = Mathf.Abs(Vector3.Dot(rel, p.Right));
                if (out_ < -0.2f || out_ > 1.1f || side > 0.7f) continue;
                if (feet.y < p.BaseY - 0.2f || feet.y > p.TopY + 0.05f) continue;
                return p;
            }
            return null;
        }

        /// <summary>置く。置けないとき（前に壁がない、足もとがない）は null。</summary>
        public static PlacedTool TryPlace(Transform parent, Transform who, ToolInstance tool, Vector3 dir)
        {
            var tt = Tune.Data.Tool(tool.type);
            var phys = who.gameObject.scene.GetPhysicsScene();
            var feet = who.position;
            dir.y = 0;
            dir.Normalize();
            if (tool.type == "ladder")
            {
                if (!phys.Raycast(feet + Vector3.up * 1.0f, dir, out var hit, ToolRules.LadderReach, ~0, QueryTriggerInteraction.Ignore)) return null;
                if (Mathf.Abs(hit.normal.y) > 0.35f) return null;
                var n = hit.normal; n.y = 0; n.Normalize();
                return SpawnAt(parent, "ladder", tool.size, new Vector3(hit.point.x, feet.y, hit.point.z), -n);
            }
            if (tool.type == "board")
                return SpawnAt(parent, "board", tool.size, feet + dir * (0.45f + ToolRules.PlaceLength(tt, tool.size) * 0.5f) + Vector3.down * 0.08f, dir);
            if (tool.type == "spring")
            {
                if (!phys.Raycast(feet + dir * 1.1f + Vector3.up * 1.5f, Vector3.down, out var g, 3.5f, ~0, QueryTriggerInteraction.Ignore)) return null;
                return SpawnAt(parent, "spring", tool.size, g.point, dir);
            }
            return null;
        }

        /// <summary>決まった場所に置く。はしごは pos が壁の面の足もと、dir が壁へ向かう向き。板は pos がまん中。</summary>
        public static PlacedTool SpawnAt(Transform parent, string type, int size, Vector3 pos, Vector3 dir)
        {
            var tt = Tune.Data.Tool(type);
            dir.y = 0;
            dir.Normalize();
            var p = Make(parent, type, size, pos);
            if (type == "ladder")
            {
                p.Normal = -dir;
                p.Right = Vector3.Cross(Vector3.up, p.Normal);
                p.WallPoint = pos;
                p.BaseY = pos.y;
                p.TopY = pos.y + ToolRules.PlaceLength(tt, size);
                BuildLadder(p, ToolRules.PlaceLength(tt, size));
            }
            else if (type == "board")
            {
                p.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
                Part(PrimitiveType.Cube, p.transform, Vector3.zero, new Vector3(1.4f, 0.16f, ToolRules.PlaceLength(tt, size)), ClayColor, keepCollider: true).name = "Board";
            }
            else BuildSpring(p);
            return p;
        }

        static readonly Color ClayColor = new Color(0.62f, 0.5f, 0.4f);

        static PlacedTool Make(Transform parent, string type, int size, Vector3 pos)
        {
            var g = new GameObject("Placed_" + type);
            g.SetActive(false);
            g.transform.SetParent(parent, false);
            g.transform.position = pos;
            var p = g.AddComponent<PlacedTool>();
            p.Type = type;
            p.Size = size;
            p.Life = Tune.Data.Tool(type).lifeSeconds;
            g.SetActive(true);
            return p;
        }

        static void BuildLadder(PlacedTool p, float len)
        {
            // 下は壁から 0.45m 離し、上は壁につける（立てかける）
            var bottom = p.Normal * 0.45f;
            var top = p.Normal * 0.08f + Vector3.up * len;
            var along = top - bottom;
            var rot = Quaternion.LookRotation(p.Normal, along.normalized);
            foreach (float s in new[] { -0.3f, 0.3f })
            {
                var rail = Part(PrimitiveType.Cube, p.transform, (bottom + top) * 0.5f + p.Right * s, new Vector3(0.09f, along.magnitude, 0.09f), ClayColor);
                rail.transform.rotation = rot;
            }
            int rungs = Mathf.FloorToInt(len / 0.35f);
            for (int i = 1; i <= rungs; i++)
            {
                var r = Part(PrimitiveType.Cube, p.transform, Vector3.Lerp(bottom, top, i / (rungs + 0.5f)), new Vector3(0.6f, 0.07f, 0.07f), ClayColor);
                r.transform.rotation = rot;
            }
        }

        static void BuildSpring(PlacedTool p)
        {
            float k = 1f + 0.15f * p.Size;
            Part(PrimitiveType.Cylinder, p.transform, new Vector3(0, 0.04f, 0), new Vector3(0.9f, 0.04f, 0.9f) * k, ClayColor);
            for (int i = 0; i < 4; i++)
                Part(PrimitiveType.Cylinder, p.transform, new Vector3(0, 0.1f + i * 0.07f, 0), new Vector3(0.55f - (i % 2) * 0.12f, 0.025f, 0.55f - (i % 2) * 0.12f) * k, ClayColor * 0.85f);
            Part(PrimitiveType.Cylinder, p.transform, new Vector3(0, 0.38f, 0), new Vector3(0.8f, 0.035f, 0.8f) * k, new Color(0.85f, 0.55f, 0.45f));
        }

        static GameObject Part(PrimitiveType t, Transform parent, Vector3 pos, Vector3 scale, Color c, bool keepCollider = false)
        {
            var g = GameObject.CreatePrimitive(t);
            if (!keepCollider) Object.DestroyImmediate(g.GetComponent<Collider>());   // すぐ消す（同じステップのうちに、足をとられないように）
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = scale;
            var m = Greybox.Grey(0.5f);
            m.color = c;
            g.GetComponent<Renderer>().sharedMaterial = m;
            return g;
        }
    }
}
