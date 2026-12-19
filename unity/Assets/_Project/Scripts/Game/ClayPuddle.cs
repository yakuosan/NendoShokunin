using Nendo.Core;
using UnityEngine;

namespace Nendo.Game
{
    /// <summary>粘土だまり（R-CLAY-01, R-UX-04）。上にいると自動ですくう。量に合わせて小さくなる。</summary>
    public class ClayPuddle : MonoBehaviour, ISimulated
    {
        public float Radius = 1.0f;     // SPEC-QUESTION: Q005 粘土だまりの大きさ（仕様にない。仮の値）
        public int Capacity = -1;       // -1 なら tuning の puddleAmount
        public bool Temporary;          // 道具が崩れてできた粘土だまり（使い切ると消える）
        public PlayerClay Player;
        public ClayPuddleLogic Logic { get; private set; }
        Transform visual;
        Vector3 fullScale;

        void Awake()
        {
            Logic = new ClayPuddleLogic(Tune.Data.clay, Capacity, Temporary);
            visual = transform.childCount > 0 ? transform.GetChild(0) : null;
            if (visual) fullScale = visual.localScale;
        }

        void Start()
        {
            if (Player == null) Player = FindObjectOfType<PlayerClay>();
            SimLoop.Instance?.Register(this);
            started = true;
        }

        // 地方をしまって出し直したとき（T-111）も、また動く
        bool started;
        void OnEnable() { if (started) SimLoop.Instance?.Register(this); }
        void OnDisable() => SimLoop.Instance?.Unregister(this);

        public void SimStep(in InputFrame input, float dt)
        {
            if (Player == null) return;
            var d = Player.transform.position - transform.position;
            bool onTop = new Vector2(d.x, d.z).sqrMagnitude <= Radius * Radius && Mathf.Abs(d.y) < 0.6f;
            int got = Logic.Step(dt, onTop, Player.Gauge);
            if (got > 0) Fx.Scoop?.Invoke(transform.position, got);
            if (Temporary && Logic.IsEmpty) { SimLoop.Instance?.Unregister(this); Destroy(gameObject); return; }
            if (visual)
            {
                float k = Logic.IsEmpty ? 0.15f : 0.35f + 0.65f * Logic.Amount / Logic.Capacity;
                visual.localScale = new Vector3(fullScale.x * k, fullScale.y, fullScale.z * k);
            }
        }

        /// <summary>灰色の部屋に置く、試作用の粘土だまり。</summary>
        public static ClayPuddle Spawn(Transform parent, Vector3 pos, PlayerClay player, int capacity = -1, bool temporary = false)
        {
            var g = new GameObject("ClayPuddle");
            g.SetActive(false);
            g.transform.SetParent(parent, false);
            g.transform.position = pos;
            var vis = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(vis.GetComponent<Collider>());   // すぐ消す（同じフレームで物理が進むと、当たりが残って敵がつかえる）
            vis.transform.SetParent(g.transform, false);
            vis.transform.localScale = new Vector3(2f, 0.04f, 2f);
            var m = Greybox.Grey(0.5f);
            m.color = new Color(0.65f, 0.47f, 0.35f);
            vis.GetComponent<Renderer>().sharedMaterial = m;
            var p = g.AddComponent<ClayPuddle>();
            p.Player = player;
            p.Capacity = capacity;
            p.Temporary = temporary;
            if (temporary) vis.transform.localScale = new Vector3(1.2f, 0.04f, 1.2f);
            g.SetActive(true); // Awake は、値を入れてから
            return p;
        }
    }
}
