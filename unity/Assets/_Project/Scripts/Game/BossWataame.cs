using Nendo.Core;
using UnityEngine;

namespace Nendo.Game
{
    /// <summary>
    /// 泉の番人「綿あめ巨人」（地方2、T-201、設計 6.4）。決まりは WataameBrain。
    /// 綿あめを投げる（当たると少しの間遅くなる。盾で防げる）。3回投げると口を大きく開ける。その間に、ボールを口に当てる。3回で倒れる。
    /// 倒れると、守っていた色の泉が開き、粘土を落とす。
    /// </summary>
    public class BossWataame : MonoBehaviour, ISimulated
    {
        public WataameBrain Brain { get; private set; }
        public ColorFountain Guards;
        public static System.Action<BossWataame> OnDefeated;
        public const float BodyHeight = 4.2f, BodyRadius = 1.5f, MouthHeight = 3.1f;
        public bool Defeated => Brain != null && Brain.State == WataameState.Dead;
        public int CandiesThrown { get; private set; }
        public Transform Mouth => mouth;

        Transform player, visual, mouth, mouthLook;
        Vector3 facing = Vector3.back;
        float baseY;

        public static BossWataame Spawn(Transform parent, Vector3 pos, ColorFountain guards = null, ArtSet art = null)
        {
            var g = new GameObject("Boss_Wataame");
            g.SetActive(false);
            NavBake.Ignore(g);
            g.transform.SetParent(parent, false);
            g.transform.position = pos;
            var b = g.AddComponent<BossWataame>();
            b.Guards = guards;
            if (guards != null) guards.Locked = true;
            b.BuildLook(art ?? ArtSet.Load());
            g.SetActive(true);
            return b;
        }

        void Awake()
        {
            Brain = new WataameBrain();
            baseY = transform.position.y;
            var col = gameObject.AddComponent<CapsuleCollider>();
            col.radius = BodyRadius;
            col.height = BodyHeight;
            col.center = new Vector3(0, BodyHeight * 0.5f, 0);
            var m = new GameObject("Mouth");
            m.transform.SetParent(transform, false);
            m.transform.localPosition = new Vector3(0, MouthHeight, BodyRadius * 0.85f);
            var mc = m.AddComponent<SphereCollider>();
            mc.radius = 0.7f;
            m.AddComponent<BossMouth>().Boss = this;
            mouth = m.transform;
        }

        void BuildLook(ArtSet art)
        {
            visual = new GameObject("Visual").transform;
            visual.SetParent(transform, false);
            var prefab = art != null ? art.Model("Boss_Wataame") : null;
            if (prefab != null)
            {
                var go = Instantiate(prefab, visual, false);
                foreach (var c in go.GetComponentsInChildren<Collider>()) DestroyImmediate(c);
                var b = new Bounds(); bool any = false;
                foreach (var r in go.GetComponentsInChildren<Renderer>()) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
                if (any) go.transform.localScale = Vector3.one * (BodyHeight / Mathf.Max(0.1f, b.size.y));
            }
            else
            {
                var body = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                DestroyImmediate(body.GetComponent<Collider>());
                body.transform.SetParent(visual, false);
                body.transform.localPosition = new Vector3(0, BodyHeight * 0.5f, 0);
                body.transform.localScale = new Vector3(BodyRadius * 2.2f, BodyHeight, BodyRadius * 2.2f);
                body.GetComponent<Renderer>().sharedMaterial = Greybox.Grey(0.85f);
            }
            // 口（開いている間だけ見える、暗い穴）
            var hole = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            DestroyImmediate(hole.GetComponent<Collider>());
            hole.name = "MouthLook";
            hole.transform.SetParent(transform, false);
            hole.transform.localPosition = new Vector3(0, MouthHeight, BodyRadius * 0.95f);
            hole.transform.localScale = new Vector3(0.9f, 0.7f, 0.3f);
            hole.GetComponent<Renderer>().sharedMaterial = Greybox.Grey(0.08f);
            mouthLook = hole.transform;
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
            if (player == null || Brain.State == WataameState.Dead) return;
            var to = player.position - transform.position;
            to.y = 0;
            Brain.Step(dt, to.magnitude);
            if (Brain.Alive && to.sqrMagnitude > 0.01f)
            {
                facing = Vector3.RotateTowards(facing, to.normalized, 100f * Mathf.Deg2Rad * dt, 0f);
                transform.rotation = Quaternion.LookRotation(facing, Vector3.up);
            }
            if (Brain.ThrowNow)
            {
                var hand = transform.position + Vector3.up * (BodyHeight * 0.85f) + transform.right * 1.2f + facing * 0.6f;
                CottonCandy.Spawn(transform.parent, hand, player.position + Vector3.up * 0.7f);
                CandiesThrown++;
            }
            if (Brain.DiedNow) Defeat();
        }

        /// <summary>口にボールが当たった（BossMouth から）。</summary>
        public void MouthHit(Vector3 from)
        {
            if (Brain.MouthHit()) Fx.RaiseHit(mouth.position, 2);
        }

        void Defeat()
        {
            Fx.RaiseDefeat(transform.position + Vector3.up * 1.5f);
            if (Guards != null) Guards.Locked = false;
            var clay = player != null ? player.GetComponent<PlayerClay>() : null;
            ClayPuddle.Spawn(transform.parent, transform.position + facing * 2.5f + Vector3.up * 0.02f, clay, WataameBrain.ClayDrop, true);
            OnDefeated?.Invoke(this);
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            Targets.Remove(mouth.GetComponent<BossMouth>());
        }

        void Update()
        {
            if (visual == null) return;
            float t = Brain.StateTime;
            float squash = 1f, lean = 0f, open = 0f;
            switch (Brain.State)
            {
                case WataameState.Stand: squash = 1f + 0.03f * Mathf.Sin(Time.time * 3f); break;
                case WataameState.Windup: squash = 1f + 0.08f * Mathf.Clamp01(t / WataameBrain.WindupSeconds); lean = -10f; break;
                case WataameState.Gape: open = 1f; squash = 0.96f + 0.04f * Mathf.Sin(Time.time * 6f); break;
                case WataameState.Hurt: lean = 8f * Mathf.Sin(t * 30f) * (1f - t); break;
                case WataameState.Dying: squash = Mathf.Lerp(1f, 0.2f, t / WataameBrain.DyingSeconds); break;
                case WataameState.Dead: squash = 0.2f; break;
            }
            visual.localScale = new Vector3(1f / Mathf.Sqrt(squash), squash, 1f / Mathf.Sqrt(squash));
            visual.localRotation = Quaternion.Euler(lean, 0, 0);
            mouthLook.localScale = Vector3.Lerp(new Vector3(0.5f, 0.08f, 0.2f), new Vector3(1.1f, 0.9f, 0.35f), open);
            mouthLook.gameObject.SetActive(Brain.State != WataameState.Dead && Brain.State != WataameState.Dying);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { OnDefeated = null; }
    }

    /// <summary>綿あめ巨人の口（ボールを当てる所）。口が開いている時だけ、当たりを数える。</summary>
    public class BossMouth : MonoBehaviour, ITargetable
    {
        public BossWataame Boss;
        public Vector3 AimPoint => transform.position;
        public Vector3 MarkerPoint => transform.position + Vector3.up * 1.3f;
        public bool Alive => Boss != null && Boss.Brain != null && Boss.Brain.Alive;
        void OnEnable() => Targets.Add(this);
        void OnDisable() => Targets.Remove(this);
        public void TakeHit(int damage, Vector3 from) => Boss?.MouthHit(from);
    }

    /// <summary>
    /// 綿あめ（綿あめ巨人が投げる）。放物線で主人公のいた所へ飛ぶ。当たると少しの間遅くなる（ハートは減らない）。盾で防げる。
    /// 地面に落ちると消える。動きは固定ステップ（物理の体は使わない）。
    /// </summary>
    public class CottonCandy : MonoBehaviour, ISimulated
    {
        public const float FlightSpeed = 11f;       // 横の速さ（m/秒）
        public const float HitRadius = 0.9f;
        public static int Landed, Blocked, Slowed;
        Vector3 vel;
        float age;
        PlayerMotor player;
        bool done;

        public static CottonCandy Spawn(Transform parent, Vector3 from, Vector3 to)
        {
            var g = new GameObject("CottonCandy");
            NavBake.Ignore(g);
            g.transform.SetParent(parent, false);
            g.transform.position = from;
            var c = g.AddComponent<CottonCandy>();
            var d = to - from;
            var flat = new Vector3(d.x, 0, d.z);
            float t = Mathf.Max(0.35f, flat.magnitude / FlightSpeed);
            c.vel = flat / t + Vector3.up * ((d.y - 0.5f * Physics.gravity.y * t * t) / t);
            var look = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            DestroyImmediate(look.GetComponent<Collider>());
            look.transform.SetParent(g.transform, false);
            look.transform.localScale = Vector3.one * 0.7f;
            look.GetComponent<Renderer>().sharedMaterial = PinkMat();
            foreach (var m in FindObjectsOfType<PlayerMotor>()) if (m.gameObject.scene == g.scene) c.player = m;
            SimLoop.Instance?.Register(c);
            return c;
        }

        static Material pink;
        static Material PinkMat()
        {
            if (pink != null) return pink;
            pink = new Material(Greybox.Grey(0.9f));
            var col = new Color(1f, 0.72f, 0.84f);
            if (pink.HasProperty("_BaseColor")) pink.SetColor("_BaseColor", col);
            pink.color = col;
            return pink;
        }

        void OnDisable() => SimLoop.Instance?.Unregister(this);

        public void SimStep(in InputFrame input, float dt)
        {
            if (done) return;
            age += dt;
            var p = transform.position;
            vel += Physics.gravity * dt;
            var next = p + vel * dt;
            if (player != null)
            {
                var center = player.transform.position + Vector3.up * 0.6f;
                if ((center - next).sqrMagnitude < HitRadius * HitRadius)
                {
                    var use = player.GetComponent<PlayerToolUse>();
                    if (use != null && use.TryBlock(p)) Blocked++;
                    else { player.Slow(WataameBrain.SlowSeconds, WataameBrain.SlowFactor); Slowed++; }
                    Fx.RaiseHit(next, 1);
                    End();
                    return;
                }
            }
            if (gameObject.scene.GetPhysicsScene().Raycast(p, vel.normalized, out var hit, (next - p).magnitude + 0.2f, ~0, QueryTriggerInteraction.Ignore) &&
                hit.collider.GetComponentInParent<BossWataame>() == null)
            {
                Landed++;
                End();
                return;
            }
            transform.position = next;
            if (age > 5f) End();
        }

        void End()
        {
            done = true;
            SimLoop.Instance?.Unregister(this);
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Landed = Blocked = Slowed = 0; }
    }
}
