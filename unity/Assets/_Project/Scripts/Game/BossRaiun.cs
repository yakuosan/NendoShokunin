using Nendo.Core;
using UnityEngine;

namespace Nendo.Game
{
    /// <summary>
    /// 泉の番人「雷雲」（地方4、T-203、設計 6.4）。決まりは RaiunBrain。
    /// 庭の上の空を回り、主人公のいる所に黒い印を出してから雷を落とす（印の中にいるとハート1）。3回落とすと疲れて、庭のまん中の上に下りてくる。
    /// 下りても地面から投げたボールは届かない高さ。上昇気流にかさで乗って雲の塔に上がり、そこからボールを中心に当てる。5回で倒れる。
    /// 動きは固定ステップで、時間から位置を決める（物理の体は使わない）。
    /// </summary>
    public class BossRaiun : MonoBehaviour, ISimulated
    {
        public RaiunBrain Brain { get; private set; }
        public ColorFountain Guards;
        public static System.Action<BossRaiun> OnDefeated;
        public const float DriftHeight = 17f;     // 回っている高さ（庭の地面から）
        public const float LowHeight = 14f;       // 疲れて下りた高さ。地面からのボール（いちばん高くて 10m）は届かない
        public const float DriftRadius = 7f;
        public const float DriftDegPerSec = 28f;
        public const float StrikeRadius = 1.7f;   // 雷の印の半径
        public const float CoreRadius = 1.3f;
        public const float Width = 6.5f;

        public bool Defeated => Brain != null && Brain.State == RaiunState.Dead;
        /// <summary>雷の印の場所（ねらっている間だけ意味がある）。</summary>
        public Vector3 StrikeSpot { get; private set; }
        public bool Aiming => Brain != null && Brain.State == RaiunState.Aim;
        public int StrikeHits { get; private set; }
        public Transform Core => core;
        public Vector3 Center { get; private set; }

        Transform player, visual, core, coreLook, marker, bolt;
        float angle, lowBlend, boltTime;

        public static BossRaiun Spawn(Transform parent, Vector3 center, ColorFountain guards = null, ArtSet art = null)
        {
            var g = new GameObject("Boss_Raiun");
            g.SetActive(false);
            NavBake.Ignore(g);
            g.transform.SetParent(parent, false);
            var b = g.AddComponent<BossRaiun>();
            b.Center = center;
            g.transform.position = b.DriftPoint(0);
            b.Guards = guards;
            if (guards != null) guards.Locked = true;
            b.BuildLook(art ?? ArtSet.Load());
            g.SetActive(true);
            return b;
        }

        void Awake()
        {
            Brain = new RaiunBrain();
            var c = new GameObject("Core");
            c.transform.SetParent(transform, false);
            var sc = c.AddComponent<SphereCollider>();
            sc.radius = CoreRadius;
            c.AddComponent<RaiunCore>().Boss = this;
            core = c.transform;
        }

        Vector3 DriftPoint(float deg)
        {
            float a = deg * Mathf.Deg2Rad;
            return Center + new Vector3(Mathf.Cos(a) * DriftRadius, DriftHeight, Mathf.Sin(a) * DriftRadius);
        }

        void BuildLook(ArtSet art)
        {
            visual = new GameObject("Visual").transform;
            visual.SetParent(transform, false);
            var prefab = art != null ? art.Model("Boss_Raiun") : null;
            if (prefab != null)
            {
                var go = Instantiate(prefab, visual, false);
                foreach (var col in go.GetComponentsInChildren<Collider>()) DestroyImmediate(col);
                var bb = new Bounds(); bool any = false;
                foreach (var r in go.GetComponentsInChildren<Renderer>()) { if (!any) { bb = r.bounds; any = true; } else bb.Encapsulate(r.bounds); }
                if (any)
                {
                    float s = Width / Mathf.Max(0.1f, Mathf.Max(bb.size.x, bb.size.z));
                    go.transform.localScale = Vector3.one * s;
                    // 雲のまん中（ボールを当てる所）が、見た目のまん中に来るように
                    var mid = (bb.center - go.transform.position) * s;
                    go.transform.localPosition = -mid;
                }
            }
            else
            {
                var m = Greybox.Grey(0.45f);
                for (int i = 0; i < 5; i++)
                {
                    var p = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    DestroyImmediate(p.GetComponent<Collider>());
                    p.transform.SetParent(visual, false);
                    float a = i * 72f * Mathf.Deg2Rad;
                    p.transform.localPosition = new Vector3(Mathf.Cos(a) * 1.8f, 0.2f * (i % 2), Mathf.Sin(a) * 1.8f);
                    p.transform.localScale = new Vector3(2.8f, 1.8f, 2.8f);
                    p.GetComponent<Renderer>().sharedMaterial = m;
                }
            }
            // 中心の光（疲れている間だけ見える。ボールを当てる所）
            var glow = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            DestroyImmediate(glow.GetComponent<Collider>());
            glow.name = "CoreLook";
            glow.transform.SetParent(transform, false);
            glow.transform.localPosition = Vector3.down * 0.6f;
            glow.transform.localScale = Vector3.one * 1.4f;
            glow.GetComponent<Renderer>().sharedMaterial = Tinted(new Color(1f, 0.88f, 0.3f), 0.95f);
            coreLook = glow.transform;
            // 雷の印（地面の黒い円）と、雷（細い柱）
            marker = Flat("StrikeMark", Tinted(new Color(0.12f, 0.12f, 0.18f), 0.2f)).transform;
            marker.localScale = new Vector3(StrikeRadius * 2f, 0.02f, StrikeRadius * 2f);
            marker.gameObject.SetActive(false);
            var bl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            DestroyImmediate(bl.GetComponent<Collider>());
            bl.name = "Bolt";
            bl.transform.SetParent(transform.parent, false);
            bl.GetComponent<Renderer>().sharedMaterial = Tinted(new Color(1f, 0.95f, 0.55f), 1f);
            bolt = bl.transform;
            bolt.gameObject.SetActive(false);
        }

        GameObject Flat(string name, Material m)
        {
            var f = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            DestroyImmediate(f.GetComponent<Collider>());
            f.name = name;
            f.transform.SetParent(transform.parent, false);
            f.GetComponent<Renderer>().sharedMaterial = m;
            return f;
        }

        static Material Tinted(Color c, float grey)
        {
            var m = new Material(Greybox.Grey(grey));
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            m.color = c;
            return m;
        }

        void Start()
        {
            foreach (var m in FindObjectsOfType<PlayerMotor>()) if (m.gameObject.scene == gameObject.scene) player = m.transform;
            SimLoop.Instance?.Register(this);
            started = true;
        }

        bool started;
        void OnEnable() { if (started) SimLoop.Instance?.Register(this); }
        void OnDisable() => SimLoop.Instance?.Unregister(this);

        public void SimStep(in InputFrame input, float dt)
        {
            if (player == null || Brain.State == RaiunState.Dead) return;
            var to = player.position - Center;
            to.y = 0;
            Brain.Step(dt, to.magnitude);
            if (Brain.AimNow) StrikeSpot = GroundUnder(player.position);
            if (Brain.StrikeNow) Strike();
            // 位置：回るか、下りるか
            bool low = Brain.Low || Brain.State == RaiunState.Dying || Brain.State == RaiunState.Dead;
            lowBlend = Mathf.MoveTowards(lowBlend, low ? 1f : 0f, dt / 1.2f);
            if (!low && Brain.State != RaiunState.Idle) angle += DriftDegPerSec * dt;
            var high = DriftPoint(angle);
            var down = Center + Vector3.up * LowHeight;
            if (Brain.State == RaiunState.Dying || Brain.State == RaiunState.Dead)
                down = Center + Vector3.up * Mathf.Lerp(LowHeight, 2f, Brain.StateTime / RaiunBrain.DyingSeconds);
            float k = lowBlend * lowBlend * (3f - 2f * lowBlend);
            transform.position = Vector3.Lerp(high, down, k);
            if (Brain.DiedNow) Defeat();
        }

        /// <summary>その場所の下の、立てる面（地面や塔の上）。</summary>
        Vector3 GroundUnder(Vector3 p)
        {
            var ps = gameObject.scene.GetPhysicsScene();
            if (ps.Raycast(p + Vector3.up * 0.6f, Vector3.down, out var hit, 30f, ~0, QueryTriggerInteraction.Ignore)) return hit.point;
            return p;
        }

        void Strike()
        {
            boltTime = 0.3f;
            var d = player.position - StrikeSpot;
            float flat = new Vector2(d.x, d.z).magnitude;
            if (flat <= StrikeRadius && d.y > -0.6f && d.y < 2.5f)
            {
                var hp = player.GetComponent<PlayerHealth>();
                if (hp != null) hp.Hurt(1, player.position + Vector3.up);   // 真上から（盾では防げない）
                StrikeHits++;
            }
            Fx.RaiseHit(StrikeSpot + Vector3.up * 0.2f, 3);
        }

        /// <summary>中心にボールが当たった（RaiunCore から）。</summary>
        public void CoreHit(Vector3 from)
        {
            if (Brain.CoreHit()) Fx.RaiseHit(core.position, 2);
        }

        void Defeat()
        {
            Fx.RaiseDefeat(transform.position);
            if (Guards != null) Guards.Locked = false;
            var clay = player != null ? player.GetComponent<PlayerClay>() : null;
            ClayPuddle.Spawn(transform.parent, GroundUnder(Center + new Vector3(3f, 1f, 0f)) + Vector3.up * 0.02f, clay, RaiunBrain.ClayDrop, true);
            OnDefeated?.Invoke(this);
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            Targets.Remove(core.GetComponent<RaiunCore>());
            if (marker != null) marker.gameObject.SetActive(false);
        }

        void Update()
        {
            if (visual == null) return;
            float t = Brain.StateTime, squash = 1f, shake = 0f;
            switch (Brain.State)
            {
                case RaiunState.Aim: squash = 1f + 0.08f * Mathf.Clamp01(t / RaiunBrain.AimSeconds); shake = 0.08f * Mathf.Sin(t * 60f); break;
                case RaiunState.Tired: squash = 0.92f + 0.04f * Mathf.Sin(Time.time * 2.5f); break;
                case RaiunState.Hurt: shake = 0.25f * Mathf.Sin(t * 50f) * (1f - t / RaiunBrain.HurtSeconds); break;
                case RaiunState.Dying: squash = Mathf.Lerp(1f, 0.2f, t / RaiunBrain.DyingSeconds); break;
                case RaiunState.Dead: squash = 0.2f; break;
            }
            visual.localScale = new Vector3(1f / Mathf.Sqrt(squash), squash, 1f / Mathf.Sqrt(squash));
            visual.localPosition = new Vector3(shake, 0, 0);
            visual.Rotate(0, 12f * Time.deltaTime, 0, Space.Self);
            coreLook.gameObject.SetActive(Brain.Low);
            coreLook.localScale = Vector3.one * (1.3f + 0.15f * Mathf.Sin(Time.time * 6f));
            bool aiming = Brain.State == RaiunState.Aim;
            marker.gameObject.SetActive(aiming);
            if (aiming)
            {
                marker.position = StrikeSpot + Vector3.up * 0.03f;
                float grow = Mathf.Clamp01(t / RaiunBrain.AimSeconds);
                marker.localScale = new Vector3(StrikeRadius * 2f * (0.5f + 0.5f * grow), 0.02f, StrikeRadius * 2f * (0.5f + 0.5f * grow));
            }
            if (boltTime > 0)
            {
                boltTime -= Time.deltaTime;
                var top = transform.position;
                var mid = (top + StrikeSpot) * 0.5f;
                bolt.position = mid;
                bolt.localScale = new Vector3(0.35f, Mathf.Max(0.1f, (top.y - StrikeSpot.y) * 0.5f), 0.35f);
                bolt.gameObject.SetActive(true);
            }
            else bolt.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (marker != null) Destroy(marker.gameObject);
            if (bolt != null) Destroy(bolt.gameObject);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { OnDefeated = null; }
    }

    /// <summary>雷雲の中心（ボールを当てる所）。疲れて下りている時だけ、ねらえて、当たりを数える。</summary>
    public class RaiunCore : MonoBehaviour, ITargetable
    {
        public BossRaiun Boss;
        public Vector3 AimPoint => transform.position;
        public Vector3 MarkerPoint => transform.position + Vector3.up * 1.8f;
        public bool Alive => Boss != null && Boss.Brain != null && Boss.Brain.Vulnerable;
        void OnEnable() => Targets.Add(this);
        void OnDisable() => Targets.Remove(this);
        public void TakeHit(int damage, Vector3 from) => Boss?.CoreHit(from);
    }
}
