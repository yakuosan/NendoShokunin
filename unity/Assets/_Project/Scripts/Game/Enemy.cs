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
    /// 敵（T-109：にごり兵、どろっこ）。動きは EnemyBrain（設計 6.1）。
    /// 見た目は粘土のモデル（Enemy_Nigori／Enemy_Dorokko、骨はない）を、状態に合わせて傾け・つぶし・光らせて動かす：
    /// うろうろ／追う（にごり兵はよたよた歩く、どろっこはぴょんぴょん跳ねる）、ため（体が光ってふくらむ）、攻撃（踏み込む／体当たり）、
    /// すき（ぐったりする）、ぺたんとつぶれて灰色の粘土に戻る。モデルがないとき（ArtSet がない）は仮の箱。
    /// </summary>
    public class Enemy : MonoBehaviour, ISimulated, ITargetable
    {
        public string Kind = "nigori";
        public EnemyBrain Brain { get; private set; }
        public int AttacksLanded { get; private set; }
        public bool Alive => Brain != null && Brain.Alive;
        public Vector3 AimPoint => transform.position + Vector3.up * (Small ? 0.3f : Flies ? 0.4f : 0.7f);
        public Vector3 MarkerPoint => transform.position + Vector3.up * (Small ? 1.0f : 1.75f);
        /// <summary>小さな敵（どろっこ）。当たりの大きさと、攻撃の高さが変わる。</summary>
        public bool Small => Kind == "dorokko";
        /// <summary>空を飛ぶ敵（いろすい）。</summary>
        public bool Flies => EnemyKinds.Flies(Kind);
        /// <summary>かたぶつの盾が割れた。</summary>
        public bool ShieldBroken { get; private set; }
        public int Blocks { get; private set; }
        public int MudThrown { get; private set; }
        public int Drains { get; private set; }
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
            NavBake.Ignore(g);   // 動く物は、歩ける所を焼く材料にしない
            g.SetActive(true);
            return e;
        }

        /// <summary>どろっこの群れ（設計 6.2：3〜5体）。center のまわりに、決まった並びで置く。</summary>
        public static List<Enemy> SpawnSwarm(Transform parent, Vector3 center, int count, string kind = "dorokko")
        {
            var list = new List<Enemy>();
            for (int i = 0; i < count; i++)
            {
                float a = (i * 360f / count + 20f) * Mathf.Deg2Rad;
                float r = 1.2f + 0.3f * (i % 2);
                list.Add(Spawn(parent, center + new Vector3(Mathf.Sin(a) * r, 0, Mathf.Cos(a) * r), kind));
            }
            return list;
        }

        void Awake()
        {
            t = Tune.Data.Enemy(Kind);
            Brain = new EnemyBrain(t, EnemyKinds.AttackSeconds(Kind));
            body = gameObject.AddComponent<Rigidbody>();
            body.constraints = RigidbodyConstraints.FreezeRotation;
            body.mass = Kind == "katabutsu" ? 6f : 2f;
            body.useGravity = !Flies;
            var cap = gameObject.AddComponent<CapsuleCollider>();
            cap.height = Small ? 0.6f : Flies ? 0.8f : Kind == "katabutsu" ? 1.4f : 1.3f;
            cap.radius = Small ? 0.3f : Kind == "katabutsu" ? 0.55f : 0.4f;
            cap.center = new Vector3(0, Flies ? 0f : cap.height * 0.5f, 0);
            if (Flies) transform.position += Vector3.up * EnemyKinds.FlyHeight;
            BuildVisual();
        }

        bool started;
        void OnEnable()
        {
            if (Brain == null || Alive) Targets.Add(this);
            if (started) SimLoop.Instance?.Register(this);   // 地方をしまって出し直したとき（T-111）も、また動く
        }
        void Start()
        {
            var p = FindPlayerInScene();
            if (p) player = p.transform;
            SimLoop.Instance?.Register(this);
            started = true;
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

        // ---- 回り道（T-120）
        public const float RepathSeconds = 0.25f;   // SPEC-QUESTION: Q026 道を探し直す間かく（仕様にない。仮の値）
        float repath;
        bool hasPath;
        Vector3 corner;
        public bool FollowingPath => hasPath;
        public Vector3 NextCorner => corner;

        /// <summary>寄っていっているおとり人形（なければ null）。</summary>
        public PlacedTool LuredBy { get; private set; }

        Vector3 ChaseDirection(Vector3 straight, Vector3 goal, float dt)
        {
            repath -= dt;
            if (hasPath)
            {
                var c = corner - transform.position; c.y = 0;
                if (c.sqrMagnitude < 0.35f * 0.35f) repath = 0;   // 曲がり角に着いたら、すぐ次を探す
            }
            if (repath <= 0)
            {
                hasPath = NavBake.NextCorner(transform.position, goal, out corner);
                repath = RepathSeconds;
            }
            if (!hasPath) return straight;
            var d = corner - transform.position; d.y = 0;
            return d.sqrMagnitude > 0.04f ? d.normalized : straight;
        }

        public void SimStep(in InputFrame input, float dt)
        {
            if (player == null) return;
            // おとり人形（T-205）が近くにあれば、主人公ではなく、そちらへ寄っていく（攻撃しても主人公には当たらない）
            var decoy = PlacedTool.DecoyNear(gameObject.scene, transform.position);
            LuredBy = decoy;
            var goal = decoy != null ? decoy.transform.position : player.position;
            var to = goal - transform.position;
            to.y = 0;
            float dist = to.magnitude;
            var dir = dist > 0.001f ? to / dist : facing;
            Brain.Step(dt, dist, Tokens.TryTake, Tokens.Give);

            if (Brain.BecameClayNow) { BecomeClay(); return; }

            Vector3 want = Vector3.zero;
            switch (Brain.State)
            {
                case EnemyState.Chase:
                    {
                        if (Kind == "doronage" && decoy == null)
                        {
                            // どろなげ：投げられる距離を保つ。近すぎると下がる（T-206）
                            int m = EnemyKinds.DoronageMove(dist);
                            facing = dir;
                            if (m < 0) { want = -dir * t.speed; break; }
                            if (m == 0) break;
                        }
                        // 歩ける所（NavMesh）があれば、段差や柵を回りこむ道をたどる（T-120）。なければ、まっすぐ。飛ぶ敵はまっすぐ
                        var go = Flies ? dir : ChaseDirection(dir, goal, dt);
                        want = go * t.speed * Brain.MoveFactor;
                        facing = go;
                    }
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
                    if (Kind == "doronage") break;                                    // 投げたら、その場
                    if (Flies) { facing = dir; want = dist > 0.3f ? dir * Mathf.Min(t.speed, dist * 3f) : Vector3.zero; break; }   // 真上について吸う
                    want = facing * t.speed * (Small ? 2.2f : 1.5f); // にごり兵は少し踏み込む、どろっこは体当たり、かたぶつは盾で押す
                    break;
            }
            if (Brain.AttackFiresNow && decoy == null)
            {
                if (Kind == "doronage") { MudBall.Spawn(transform.parent, transform.position + Vector3.up * 1.3f + facing * 0.5f, player.position + Vector3.up * 0.6f, t.damage); MudThrown++; }
                else if (!Flies) TryHitPlayer();
            }
            else if (Brain.AttackFiresNow && !Flies && Kind != "doronage") TryHitPlayer();
            if (Brain.AttackEndsNow && Flies && decoy == null) TryDrain();

            var v = body.velocity;
            var horiz = Vector3.MoveTowards(new Vector3(v.x, 0, v.z), want + knock, 25f * dt);
            float vy = v.y;
            if (Flies)
            {
                // 地面から FlyHeight の高さを保つ（下の面は、まっすぐ下を調べる）
                float ground = transform.position.y - EnemyKinds.FlyHeight;
                if (gameObject.scene.GetPhysicsScene().Raycast(transform.position, Vector3.down, out var gh, 12f, ~0, QueryTriggerInteraction.Ignore)) ground = gh.point.y;
                vy = Mathf.Clamp((ground + EnemyKinds.FlyHeight - transform.position.y) * 4f, -4f, 4f);
            }
            body.velocity = new Vector3(horiz.x, vy, horiz.z);
            knock = Vector3.MoveTowards(knock, Vector3.zero, 12f * dt);
            if (facing.sqrMagnitude > 0.01f) body.MoveRotation(Quaternion.LookRotation(facing, Vector3.up));
        }

        void TryHitPlayer()
        {
            var center = transform.position + Vector3.up * (Small ? 0.5f : 0.8f) + facing * (t.attackRange * 0.6f);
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

        /// <summary>押し返す（盾、T-205）。強さは m/秒。ダメージはない。</summary>
        public void Knock(Vector3 from, float speed)
        {
            if (!Alive) return;
            var away = transform.position - from;
            away.y = 0;
            if (away.sqrMagnitude > 0.001f) knock = away.normalized * speed;
        }

        public void TakeHit(int damage, Vector3 from)
        {
            if (!Alive) return;
            var away = transform.position - from;
            away.y = 0;
            if (Kind == "katabutsu")
            {
                // 正面 120° は盾で防ぐ。大きい道具なら盾が割れる（T-206）
                float ang = away.sqrMagnitude > 0.0001f ? Vector3.Angle(new Vector3(facing.x, 0, facing.z), -away) : 0f;
                var r = EnemyKinds.Katabutsu(ang, damage, ShieldBroken);
                if (r == EnemyKinds.ShieldResult.Blocked)
                {
                    Blocks++;
                    knock = away.sqrMagnitude > 0.001f ? away.normalized * 1.5f : Vector3.zero;
                    Fx.RaiseHit(transform.position + Vector3.up * 0.8f - away.normalized * 0.5f, 1);
                    return;
                }
                if (r == EnemyKinds.ShieldResult.Broken) { ShieldBroken = true; HideShield(); }
            }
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

        /// <summary>いろすい：吸い終わったとき、まだ近くにいれば、粘土を吸われて足もとが灰色になる。</summary>
        void TryDrain()
        {
            var d = player.position - transform.position; d.y = 0;
            if (d.magnitude > EnemyKinds.DrainReach) return;
            var clay = player.GetComponent<PlayerClay>();
            if (clay != null && clay.Gauge != null) clay.Gauge.Drain(EnemyKinds.DrainClay);
            Drains++;
            GreySpot.Spawn(transform.parent, player.position);
            Fx.RaiseHit(player.position + Vector3.up * 0.8f, 1);
        }

        void HideShield()
        {
            if (model == null) return;
            foreach (var r in model.GetComponentsInChildren<Renderer>())
                if (r.name.ToLowerInvariant().Contains("shield")) r.enabled = false;
            Fx.RaiseHit(transform.position + Vector3.up * 0.8f + facing * 0.5f, 3);
        }

        void BecomeClay()
        {
            SimLoop.Instance?.Unregister(this);
            var clay = player ? player.GetComponent<PlayerClay>() : null;
            var at = transform.position;
            if (Flies && gameObject.scene.GetPhysicsScene().Raycast(at + Vector3.down * 0.5f, Vector3.down, out var gh, 12f, ~0, QueryTriggerInteraction.Ignore)) at = gh.point;   // 飛ぶ敵は、下の地面に
            if (t.clayDrop > 0)
                ClayPuddle.Spawn(transform.parent, at + Vector3.up * 0.02f, clay, t.clayDrop, true);
            OnDefeated?.Invoke(this);
            Destroy(gameObject);
        }

        // ------------------------------------------------------------ 見た目（結果には関わらない）
        float flash;
        Transform model;
        Renderer[] bodyRenderers;
        MaterialPropertyBlock mpb;
        float walk;              // 歩いた距離（歩く・跳ねる動きの位相）
        Vector3 lastPos;

        public static string ModelName(string kind)
        {
            switch (kind)
            {
                case "dorokko": return "Enemy_Dorokko";
                case "katabutsu": return "Enemy_Katabutsu";
                case "doronage": return "Enemy_Doronage";
                case "irosui": return "Enemy_Irosui";
                default: return "Enemy_Nigori";
            }
        }
        /// <summary>見た目の部品（テストで形を確かめる）。モデルがないときは null。</summary>
        public Transform Model => model;

        void BuildVisual()
        {
            visual = new GameObject("Visual").transform;
            visual.SetParent(transform, false);
            lastPos = transform.position;
            var prefab = ArtSet.Load()?.Model(ModelName(Kind));
            if (prefab != null)
            {
                var go = Instantiate(prefab, visual, false);
                go.name = ModelName(Kind);
                foreach (var c in go.GetComponentsInChildren<Collider>()) DestroyImmediate(c);
                if (Kind == "practice") go.transform.localScale = Vector3.one * 0.9f;   // 練習用は少し小さい
                model = go.transform;
                // 体（目以外）だけを、ためで光らせる。目（clay__ffffff）はいつも光る
                var list = new List<Renderer>();
                mpb = new MaterialPropertyBlock();
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                {
                    if (r.sharedMaterial != null && r.sharedMaterial.name.StartsWith("clay__ffffff"))
                    {
                        mpb.Clear();
                        mpb.SetColor("_EmissionColor", new Color(1f, 0.83f, 0.42f) * 1.4f);
                        r.SetPropertyBlock(mpb);
                    }
                    else list.Add(r);
                }
                bodyRenderers = list.ToArray();
                return;
            }
            var bodyCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(bodyCube.GetComponent<Collider>());
            bodyCube.transform.SetParent(visual, false);
            float h = Small ? 0.6f : 1.3f;
            bodyCube.transform.localPosition = new Vector3(0, h * 0.5f, 0);
            bodyCube.transform.localScale = new Vector3(Small ? 0.6f : 0.85f, h, Small ? 0.6f : 0.85f);
            bodyMat = Greybox.Grey(0.5f);
            baseColor = Kind == "practice" ? new Color(0.62f, 0.6f, 0.68f) : new Color(0.44f, 0.42f, 0.5f);
            bodyMat.color = baseColor;
            bodyCube.GetComponent<Renderer>().sharedMaterial = bodyMat;
            for (int s = -1; s <= 1; s += 2)
            {
                var eye = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(eye.GetComponent<Collider>());
                eye.transform.SetParent(visual, false);
                eye.transform.localPosition = new Vector3(s * 0.17f, h * 0.8f, Small ? 0.31f : 0.43f);
                eye.transform.localScale = new Vector3(0.14f, 0.08f, 0.04f);
                var em = Greybox.Grey(1f);
                em.color = new Color(1f, 0.83f, 0.42f);
                eye.GetComponent<Renderer>().sharedMaterial = em;
            }
        }

        void Update() => RefreshVisual();

        /// <summary>確かめの絵（エディター）用：Awake が呼ばれない所でも、決まった状態の姿にする。</summary>
        public void Preview(EnemyState state, float stateTime, float walkDistance)
        {
            if (Brain == null) Awake();
            Brain.ForceStateForPreview(state, stateTime);
            walk = walkDistance;
            lastPos = transform.position;
            RefreshVisual();
        }

        void RefreshVisual()
        {
            if (Brain == null || visual == null) return;
            flash = Mathf.Max(0, flash - Time.unscaledDeltaTime * 4f);
            var moved = transform.position - lastPos;
            moved.y = 0;
            lastPos = transform.position;
            walk += moved.magnitude;
            float st = Brain.StateTime;
            Vector3 scale = Vector3.one, pos = Vector3.zero;
            float pitch = 0, roll = 0, glow = 0, grey = 0;
            switch (Brain.State)
            {
                case EnemyState.Wander:
                case EnemyState.Chase:
                case EnemyState.Wait:
                    if (Small)
                    {
                        // ぴょんぴょん跳ねる：0.9m ごとに1回。着地でつぶれる
                        float ph = walk / 0.9f % 1f;
                        float hop = Mathf.Sin(ph * Mathf.PI);
                        pos.y = hop * 0.3f;
                        float squash = Mathf.Clamp01(1f - hop * 3f) * 0.25f;
                        scale = new Vector3(1f + squash, 1f - squash + hop * 0.1f, 1f + squash);
                        pitch = (hop - 0.5f) * -10f;
                    }
                    else
                    {
                        // よたよた歩く：左右に揺れて、上下にはずむ
                        float ph = walk / 0.7f * Mathf.PI;
                        pos.y = Mathf.Abs(Mathf.Sin(ph)) * 0.05f;
                        roll = Mathf.Sin(ph) * 6f;
                        pitch = Brain.State == EnemyState.Chase ? 8f : 2f;
                    }
                    float breathe = Mathf.Sin(Time.time * 2.2f + transform.position.x) * 0.02f;
                    scale += new Vector3(breathe, -breathe, breathe);
                    break;
                case EnemyState.Windup:
                {
                    float k = Mathf.Clamp01(st / t.windupSeconds);
                    glow = k;                                                       // ため：体が光る
                    float d = Small ? 0.3f : 0.12f;                                 // どろっこは深くかがむ
                    scale = new Vector3(1f + 0.15f * k, 1f - d * k, 1f + 0.15f * k);
                    pitch = -14f * k;                                               // のけぞる
                    pos.x = Mathf.Sin(st * 70f) * 0.015f * k;                        // ぷるぷる
                    break;
                }
                case EnemyState.Attack:
                {
                    float k = Mathf.Clamp01(st / EnemyBrain.AttackSeconds);
                    glow = 1f - k;
                    if (Small)
                    {
                        pos.y = Mathf.Sin(k * Mathf.PI) * 0.4f;                     // 体当たり：前へ飛びこむ
                        scale = new Vector3(0.85f, 1.1f, 1.3f);
                        pitch = 25f;
                    }
                    else
                    {
                        pitch = Mathf.Lerp(-14f, 32f, Mathf.SmoothStep(0, 1, k * 1.6f)); // こん棒をふり下ろす
                        scale = new Vector3(0.95f, 1.1f, 1.08f);
                    }
                    break;
                }
                case EnemyState.Recover:
                {
                    // すき：ぐったりと前にたれ、ゆっくり揺れる
                    float k = Mathf.Clamp01(st / 0.2f);
                    pitch = (Small ? 5f : 18f) * k;
                    roll = Mathf.Sin(st * 5f) * 7f * k;
                    scale = new Vector3(1f + 0.06f * k, 1f - 0.1f * k, 1f + 0.06f * k);
                    break;
                }
                case EnemyState.Stagger:
                    pos.x = Mathf.Sin(st * 60f) * 0.06f * (1f - st / EnemyBrain.StaggerSeconds);
                    pitch = -10f;
                    break;
                case EnemyState.Dying:
                {
                    float d = Mathf.Clamp01(st / EnemyBrain.DyingSeconds);
                    scale = new Vector3(1f + 0.8f * d, Mathf.Lerp(1f, 0.08f, d), 1f + 0.8f * d); // ぺたん
                    grey = d;                                                       // 灰色の粘土に戻る
                    break;
                }
            }
            if (Flies) pos.y += -0.4f + 0.12f * Mathf.Sin(Time.time * 3f + transform.position.x);   // 体のまん中が当たりのまん中。ふわふわ
            visual.localPosition = pos;
            visual.localRotation = Quaternion.Euler(pitch, 0, roll);
            visual.localScale = scale;
            if (model != null)
            {
                var e = new Color(0.95f, 0.9f, 1f) * (glow * 0.9f) + Color.white * (flash * 0.6f);
                foreach (var r in bodyRenderers)
                {
                    r.GetPropertyBlock(mpb);
                    mpb.SetColor("_EmissionColor", e);
                    mpb.SetFloat("_Grey", grey);
                    r.SetPropertyBlock(mpb);
                }
                return;
            }
            Color c = Color.Lerp(baseColor, new Color(0.95f, 0.9f, 1f), glow);
            if (flash > 0) c = Color.Lerp(c, Color.white, flash * 0.7f);
            bodyMat.color = c;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { tokens.Clear(); OnDefeated = null; }
    }
}
