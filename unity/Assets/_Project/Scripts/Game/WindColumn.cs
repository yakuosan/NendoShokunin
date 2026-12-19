using System.Collections.Generic;
using UnityEngine;

namespace Nendo.Game
{
    /// <summary>
    /// 上昇気流（地方4、T-203、設計 5.2「かさ：風に乗る」）。円柱の中で、開いたかさを持っていると上へ運ばれる。
    /// 上の端に近づくほど弱くなり、上の端で浮いたまま止まる（そこから横へ動いて、高い所に降りる）。かさがないと何も起きない。
    /// 決まりの値はここだけ。持ち上げるのは PlayerMotor（PlayerToolUse が毎ステップ LiftAt を聞く）。
    /// </summary>
    public class WindColumn : MonoBehaviour
    {
        public const float LiftSpeed = 5f;        // 上がる速さ（m/秒）
        public const float SlowZone = 1.2f;       // 上の端の手前で弱くなる長さ
        public float Radius = 1.6f;
        public float BottomY, TopY;

        static readonly List<WindColumn> active = new List<WindColumn>();
        public static IReadOnlyList<WindColumn> Active => active;

        Transform look;
        readonly List<Transform> puffs = new List<Transform>();

        public static WindColumn Spawn(Transform parent, Vector3 foot, float topY, float radius = 1.6f)
        {
            var g = new GameObject("WindColumn");
            NavBake.Ignore(g);
            g.transform.SetParent(parent, false);
            g.transform.position = foot;
            var w = g.AddComponent<WindColumn>();
            w.Radius = radius;
            w.BottomY = foot.y;
            w.TopY = topY;
            w.BuildLook();
            return w;
        }

        void OnEnable() { if (!active.Contains(this)) active.Add(this); }
        void OnDisable() => active.Remove(this);

        /// <summary>その場所で、開いたかさが受ける上向きの速さ（0 なら風の外）。</summary>
        public static float LiftAt(Vector3 p)
        {
            float best = 0;
            for (int i = 0; i < active.Count; i++) best = Mathf.Max(best, active[i].LiftHere(p));
            return best;
        }

        /// <summary>この風だけで受ける上向きの速さ。</summary>
        public float LiftHere(Vector3 p)
        {
            var c = transform.position;
            float dx = p.x - c.x, dz = p.z - c.z;
            if (dx * dx + dz * dz > Radius * Radius) return 0f;
            if (p.y < BottomY - 0.5f || p.y > TopY + 0.5f) return 0f;
            return LiftSpeed * Mathf.Clamp01((TopY - p.y) / SlowZone);
        }

        /// <summary>その場所が風の中か（案内の表示に使う。高さは足元から上の端まで）。</summary>
        public static WindColumn Near(Vector3 p, float extra = 0)
        {
            for (int i = 0; i < active.Count; i++)
            {
                var w = active[i];
                var c = w.transform.position;
                float dx = p.x - c.x, dz = p.z - c.z, r = w.Radius + extra;
                if (dx * dx + dz * dz <= r * r && p.y >= w.BottomY - 1f && p.y <= w.TopY + 0.5f) return w;
            }
            return null;
        }

        static Material puffMat;
        void BuildLook()
        {
            if (puffMat == null)
            {
                puffMat = new Material(Greybox.Grey(0.95f));
                var col = new Color(0.86f, 0.93f, 1f);
                if (puffMat.HasProperty("_BaseColor")) puffMat.SetColor("_BaseColor", col);
                puffMat.color = col;
            }
            look = new GameObject("Look").transform;
            look.SetParent(transform, false);
            // 足元の渦（平たい輪）と、上っていく小さな雲のつぶ
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            DestroyImmediate(ring.GetComponent<Collider>());
            ring.transform.SetParent(look, false);
            ring.transform.localPosition = new Vector3(0, 0.04f, 0);
            ring.transform.localScale = new Vector3(Radius * 2f, 0.03f, Radius * 2f);
            ring.GetComponent<Renderer>().sharedMaterial = puffMat;
            for (int i = 0; i < 8; i++)
            {
                var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                DestroyImmediate(s.GetComponent<Collider>());
                s.transform.SetParent(look, false);
                s.transform.localScale = new Vector3(0.45f, 0.3f, 0.45f);
                s.GetComponent<Renderer>().sharedMaterial = puffMat;
                puffs.Add(s.transform);
            }
        }

        void Update()
        {
            // 見た目だけ（シミュレーションには関係ない）
            float h = Mathf.Max(0.5f, TopY - BottomY + 0.5f);
            for (int i = 0; i < puffs.Count; i++)
            {
                float t = Mathf.Repeat(Time.time * 0.45f + i / (float)puffs.Count, 1f);
                float a = (i * 137f + Time.time * 160f) * Mathf.Deg2Rad;
                float r = Radius * (0.35f + 0.45f * ((i * 7) % 5) / 4f);
                puffs[i].localPosition = new Vector3(Mathf.Cos(a) * r, t * h, Mathf.Sin(a) * r);
                puffs[i].localScale = new Vector3(0.45f, 0.3f, 0.45f) * (1f - 0.6f * t);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => active.Clear();
    }
}
