using System.Collections.Generic;
using Nendo.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nendo.Game
{
    /// <summary>主人公が攻撃を受ける口（T-014 でハートを減らす）。</summary>
    public interface IPlayerHurt
    {
        void Hurt(int damage, Vector3 from);
    }

    /// <summary>
    /// 敵（T-013 は仮の箱のにごり兵）。動きは EnemyBrain（設計 6.1）。
    /// 攻撃の前に「ため」で体が明るく光ってふくらむ。倒すと、ぺたんとつぶれて粘土だまりになる。
    /// </summary>
    public class Enemy : MonoBehaviour, ISimulated, ITargetable
    {
        public string Kind = "nigori";
        public EnemyBrain Brain { get; private set; }
        public int AttacksLanded { get; private set; }
        public bool Alive => Brain != null && Brain.Alive;
        public Vector3 AimPoint => transform.position + Vector3.up * 0.7f;
        public Vector3 MarkerPoint => transform.position + Vector3.up * 1.75f;
        public static System.Action<Enemy> OnDefeated;

        EnemyTuning t;
        Rigidbody body;
        Transform player;
        Transform visual;
        Material bodyMat;
        Color baseColor;
        Vector3 wanderDir;
        float wanderTimer;
        Vector3 facing = Vector3.forward;
        Vector3 knock;

        static readonly Dictionary<Scene, AttackTokens> tokens = new Dictionary<Scene, AttackTokens>();
        AttackTokens Tokens
        {
            get
            {
                var s = gameObject.scene;
                if (!tokens.TryGetValue(s, out var tk)) tokens[s] = tk = new AttackTokens();
                return tk;
            }
        }

        public static Enemy Spawn(Transform parent, Vector3 pos, string kind)
        {
            var g = new GameObject("Enemy_" + kind);
            g.SetActive(false);
            g.transform.SetParent(parent, false);
            g.transform.position = pos;
            var e = g.AddComponent<Enemy>();
            e.Kind = kind;
            g.SetActive(true);
            return e;
        }

        void Awake()
        {
            t = Tune.Data.Enemy(Kind);
            Brain = new EnemyBrain(t);
            body = gameObject.AddComponent<Rigidbody>();
            body.constraints = RigidbodyConstraints.FreezeRotation;
            body.mass = 2f;
            var cap = gameObject.AddComponent<CapsuleCollider>();
            cap.height = 1.3f;
            cap.radius = 0.4f;
            cap.center = new Vector3(0, 0.65f, 0);
            BuildVisual();
        }

        void OnEnable() => Targets.Add(this);
        void Start()
        {
            var p = FindPlayerInScene();
            if (p) player = p.transform;
            SimLoop.Instance?.Register(this);
        }
        void OnDisable()
        {
            Targets.Remove(this);
            SimLoop.Instance?.Unregister(this);
            if (Brain != null && Brain.HoldsToken) Tokens.Give();
        }

        PlayerMotor FindPlayerInScene()
        {
            foreach (var m in FindObjectsOfType<PlayerMotor>()) if (m.gameObject.scene == gameObject.scene) return m;
            return null;
        }

        public void SimStep(in InputFrame input, float dt)
        {
            if (player == null) return;
            var to = player.position - transform.position;
            to.y = 0;
            float dist = to.magnitude;
            var dir = dist > 0.001f ? to / dist : facing;
            Brain.Step(dt, dist, Tokens.TryTake, Tokens.Give);

            if (Brain.BecameClayNow) { BecomeClay(); return; }

            Vector3 want = Vector3.zero;
            switch (Brain.State)
            {
                case EnemyState.Chase:
                    want = dir * t.speed * Brain.MoveFactor;
                    facing = dir;
                    break;
                case EnemyState.Wander:
                    wanderTimer -= dt;
                    if (wanderTimer <= 0)
                    {
                        var rng = SimLoop.Instance.Rng;
                        float a = rng.Range(0f, 360f) * Mathf.Deg2Rad;
                        wanderDir = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                        wanderTimer = rng.Range(1.5f, 3f);
                    }
                    want = wanderDir * t.speed * Brain.MoveFactor;
                    if (want.sqrMagnitude > 0.01f) facing = wanderDir;
                    break;
                case EnemyState.Wait:
                    facing = dir;
                    if (dist < EnemyBrain.WaitDistance) want = -dir * t.speed * 0.5f;
                    break;
                case EnemyState.Windup:
                case EnemyState.Recover:
                    facing = dir;
                    break;
                case EnemyState.Attack:
                    want = facing * t.speed * 1.5f; // 少し踏み込む
                    break;
            }
            if (Brain.AttackFiresNow) TryHitPlayer();

            var v = body.velocity;
            var horiz = Vector3.MoveTowards(new Vector3(v.x, 0, v.z), want + knock, 25f * dt);
            body.velocity = new Vector3(horiz.x, v.y, horiz.z);
            knock = Vector3.MoveTowards(knock, Vector3.zero, 12f * dt);
            if (facing.sqrMagnitude > 0.01f) body.MoveRotation(Quaternion.LookRotation(facing, Vector3.up));
        }

        void TryHitPlayer()
        {
            var center = transform.position + Vector3.up * 0.8f + facing * (t.attackRange * 0.6f);
            var hits = new Collider[8];
            int n = gameObject.scene.GetPhysicsScene().OverlapSphere(center, t.attackRange * 0.6f, hits, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (hits[i].transform != player) continue;
                AttacksLanded++;
                player.GetComponent<IPlayerHurt>()?.Hurt(t.damage, transform.position);
                break;
            }
        }

        public void TakeHit(int damage, Vector3 from)
        {
            if (!Alive) return;
            var away = transform.position - from;
            away.y = 0;
            knock = away.sqrMagnitude > 0.001f ? away.normalized * 4f : Vector3.zero;
            if (Brain.TakeHit(damage, Tokens.Give))
            {
                Fx.RaiseDefeat(transform.position);
                Targets.Remove(this);
                body.velocity = Vector3.zero;
                knock = Vector3.zero;
            }
            flash = 1f;
        }

        void BecomeClay()
        {
            SimLoop.Instance?.Unregister(this);
            var clay = player ? player.GetComponent<PlayerClay>() : null;
            if (t.clayDrop > 0)
                ClayPuddle.Spawn(transform.parent, transform.position + Vector3.up * 0.02f, clay, t.clayDrop, true);
            OnDefeated?.Invoke(this);
            Destroy(gameObject);
        }

        // ------------------------------------------------------------ 見た目（結果には関わらない）
        float flash;

        void BuildVisual()
        {
            visual = new GameObject("Visual").transform;
            visual.SetParent(transform, false);
            var bodyCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(bodyCube.GetComponent<Collider>());
            bodyCube.transform.SetParent(visual, false);
            bodyCube.transform.localPosition = new Vector3(0, 0.65f, 0);
            bodyCube.transform.localScale = new Vector3(0.85f, 1.3f, 0.85f);
            bodyMat = Greybox.Grey(0.5f);
            baseColor = Kind == "practice" ? new Color(0.62f, 0.6f, 0.68f) : new Color(0.44f, 0.42f, 0.5f);
            bodyMat.color = baseColor;
            bodyCube.GetComponent<Renderer>().sharedMaterial = bodyMat;
            for (int s = -1; s <= 1; s += 2)
            {
                var eye = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(eye.GetComponent<Collider>());
                eye.transform.SetParent(visual, false);
                eye.transform.localPosition = new Vector3(s * 0.17f, 1.05f, 0.43f);
                eye.transform.localScale = new Vector3(0.14f, 0.08f, 0.04f);
                var em = Greybox.Grey(1f);
                em.color = new Color(1f, 0.83f, 0.42f);
                eye.GetComponent<Renderer>().sharedMaterial = em;
            }
        }

        void Update()
        {
            if (Brain == null || visual == null) return;
            flash = Mathf.Max(0, flash - Time.unscaledDeltaTime * 4f);
            Vector3 scale = Vector3.one;
            Color c = baseColor;
            switch (Brain.State)
            {
                case EnemyState.Windup:
                    float k = Mathf.Clamp01(Brain.StateTime / t.windupSeconds);
                    c = Color.Lerp(baseColor, new Color(0.95f, 0.9f, 1f), k);   // ため：明るく光る
                    scale = new Vector3(1f + 0.15f * k, 1f - 0.1f * k, 1f + 0.15f * k);
                    break;
                case EnemyState.Attack:
                    scale = new Vector3(0.9f, 1.15f, 1.1f);
                    break;
                case EnemyState.Dying:
                    float d = Mathf.Clamp01(Brain.StateTime / EnemyBrain.DyingSeconds);
                    scale = new Vector3(1f + 0.8f * d, Mathf.Lerp(1f, 0.08f, d), 1f + 0.8f * d); // ぺたん
                    break;
            }
            if (flash > 0) c = Color.Lerp(c, Color.white, flash * 0.7f);
            bodyMat.color = c;
            visual.localScale = scale;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { tokens.Clear(); OnDefeated = null; }
    }
}
