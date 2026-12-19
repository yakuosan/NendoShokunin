using Nendo.Core;
using UnityEngine;

namespace Nendo.Game
{
    /// <summary>
    /// 泉の番人「ブリキ将軍」（地方3、T-202、設計 6.4）。決まりは BurikiBrain。
    /// ねらってから、まっすぐ突進する。壁にぶつかると目を回し、その間に背中のゼンマイをハンマーで叩く。3回で倒れて、色の泉が開く。
    /// 突進に当たると、ハート1つ減って、はねとばされる。動きは固定ステップ（物理の体は使わず、前を確かめて進む）。
    /// </summary>
    public class BossBuriki : MonoBehaviour, ISimulated
    {
        public BurikiBrain Brain { get; private set; }
        public ColorFountain Guards;
        public static System.Action<BossBuriki> OnDefeated;
        public const float BodyHeight = 2.6f, BodyRadius = 1.0f;
        public bool Defeated => Brain != null && Brain.State == BurikiState.Dead;
        public Transform Key => key;

        Transform player, visual, key, keyLook;
        Vector3 facing = Vector3.back, chargeDir;
        CapsuleCollider body;
        readonly RaycastHit[] hits = new RaycastHit[8];

        public static BossBuriki Spawn(Transform parent, Vector3 pos, ColorFountain guards = null, ArtSet art = null)
        {
            var g = new GameObject("Boss_Buriki");
            g.SetActive(false);
            NavBake.Ignore(g);
            g.transform.SetParent(parent, false);
            g.transform.position = pos;
            var b = g.AddComponent<BossBuriki>();
            b.Guards = guards;
            if (guards != null) guards.Locked = true;
            b.BuildLook(art ?? ArtSet.Load());
            g.SetActive(true);
            return b;
        }

        void Awake()
        {
            Brain = new BurikiBrain();
            body = gameObject.AddComponent<CapsuleCollider>();
            body.radius = BodyRadius;
            body.height = BodyHeight;
            body.center = new Vector3(0, BodyHeight * 0.5f, 0);
            var k = new GameObject("Key");
            k.transform.SetParent(transform, false);
            k.transform.localPosition = new Vector3(0, 1.6f, -(BodyRadius + 0.35f));
            k.AddComponent<SphereCollider>().radius = 0.55f;
            k.AddComponent<BossKey>().Boss = this;
            key = k.transform;
        }

        void BuildLook(ArtSet art)
        {
            visual = new GameObject("Visual").transform;
            visual.SetParent(transform, false);
            var prefab = art != null ? art.Model("Boss_Buriki") : null;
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
                var c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                DestroyImmediate(c.GetComponent<Collider>());
                c.transform.SetParent(visual, false);
                c.transform.localPosition = new Vector3(0, BodyHeight * 0.5f, 0);
                c.transform.localScale = new Vector3(BodyRadius * 2f, BodyHeight * 0.5f, BodyRadius * 2f);
                c.GetComponent<Renderer>().sharedMaterial = Greybox.Grey(0.7f);
            }
            // 背中の大きなゼンマイ（叩く所）
            var kl = GameObject.CreatePrimitive(PrimitiveType.Cube);
            DestroyImmediate(kl.GetComponent<Collider>());
            kl.name = "KeyLook";
            kl.transform.SetParent(transform, false);
            kl.transform.localPosition = new Vector3(0, 1.6f, -(BodyRadius + 0.3f));
            kl.transform.localScale = new Vector3(0.9f, 0.5f, 0.12f);
            kl.GetComponent<Renderer>().sharedMaterial = Greybox.Grey(0.9f);
            keyLook = kl.transform;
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
            if (player == null || Brain.State == BurikiState.Dead) return;
            var to = player.position - transform.position;
            to.y = 0;
            Brain.Step(dt, to.magnitude);
            if (Brain.State == BurikiState.Aim && to.sqrMagnitude > 0.01f)
                facing = Vector3.RotateTowards(facing, to.normalized, 240f * Mathf.Deg2Rad * dt, 0f);
            if (Brain.ChargeStartNow) chargeDir = facing;
            if (Brain.Charging) ChargeStep(dt);
            transform.rotation = Quaternion.LookRotation(facing, Vector3.up);
            if (Brain.DiedNow) Defeat();
        }

        void ChargeStep(float dt)
        {
            float step = BurikiBrain.ChargeSpeed * dt;
            var origin = transform.position + Vector3.up * 1.2f;
            int n = gameObject.scene.GetPhysicsScene().SphereCast(origin, BodyRadius * 0.8f, chargeDir, hits, step + 0.15f, ~0, QueryTriggerInteraction.Ignore);
            float wallAt = float.MaxValue;
            bool hitPlayer = false;
            for (int i = 0; i < n; i++)
            {
                var c = hits[i].collider;
                if (c == null || c.transform.IsChildOf(transform)) continue;
                if (c.GetComponentInParent<PlayerMotor>() != null) { hitPlayer = true; continue; }
                if (c.GetComponentInParent<IHittable>() != null || c.GetComponentInParent<Pickup>() != null) continue;
                if (hits[i].normal.y > 0.6f) continue;   // 床・坂はぶつからない
                wallAt = Mathf.Min(wallAt, hits[i].distance);
            }
            if (hitPlayer)
            {
                var hp = player.GetComponent<PlayerHealth>();
                if (hp != null) hp.Hurt(1, transform.position - chargeDir);
                Brain.HitPlayer();
                return;
            }
            if (wallAt < float.MaxValue)
            {
                transform.position += chargeDir * Mathf.Max(0, wallAt - 0.05f);
                Brain.Crash();
                Fx.RaiseHit(transform.position + Vector3.up * 1.2f + chargeDir * BodyRadius, 3);
                return;
            }
            transform.position += chargeDir * step;
        }

        /// <summary>背中のゼンマイを叩かれた（BossKey から）。</summary>
        public void KeyHit(Vector3 from)
        {
            if (Brain.KeyHit()) Fx.RaiseHit(key.position, 2);
        }

        void Defeat()
        {
            Fx.RaiseDefeat(transform.position + Vector3.up * 1.2f);
            if (Guards != null) Guards.Locked = false;
            var clay = player != null ? player.GetComponent<PlayerClay>() : null;
            ClayPuddle.Spawn(transform.parent, transform.position + facing * 2f + Vector3.up * 0.02f, clay, BurikiBrain.ClayDrop, true);
            OnDefeated?.Invoke(this);
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
        }

        void Update()
        {
            if (visual == null) return;
            float t = Brain.StateTime, lean = 0f, wobble = 0f, squash = 1f;
            switch (Brain.State)
            {
                case BurikiState.Aim: lean = -6f; wobble = 3f * Mathf.Sin(t * 25f); break;
                case BurikiState.Charge: lean = 14f; break;
                case BurikiState.Stunned: wobble = 12f * Mathf.Sin(t * 8f); lean = -8f; break;
                case BurikiState.Dying: squash = Mathf.Lerp(1f, 0.3f, t / BurikiBrain.DyingSeconds); break;
                case BurikiState.Dead: squash = 0.3f; break;
            }
            visual.localRotation = Quaternion.Euler(lean, 0, wobble);
            visual.localScale = new Vector3(1f, squash, 1f);
            // ゼンマイは、ねらう間は速く回り、目を回している間は止まる
            float spin = Brain.State == BurikiState.Aim ? 720f : Brain.State == BurikiState.Charge ? 360f : Brain.State == BurikiState.Stunned ? 0f : 60f;
            keyLook.localRotation *= Quaternion.Euler(0, 0, spin * Time.deltaTime);
            keyLook.gameObject.SetActive(Brain.Alive);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { OnDefeated = null; }
    }

    /// <summary>ブリキ将軍の背中のゼンマイ（ハンマーで叩く所）。目を回している時だけ数える。</summary>
    public class BossKey : MonoBehaviour, IHittable
    {
        public BossBuriki Boss;
        public bool Alive => Boss != null && Boss.Brain != null && Boss.Brain.Alive;
        public void TakeHit(int damage, Vector3 from) => Boss?.KeyHit(from);
    }
}
