using System.Collections.Generic;
using Nendo.Core;
using UnityEngine;

namespace Nendo.Game
{
    /// <summary>
    /// 最後のボス「にごり王」（地方5 火山、T-204、設計 6.4）。決まりは NigoriOuBrain。
    /// ① 庭の入口側（Front）に立ち、にごり兵を3体呼ぶ。みんな倒すと倒れこむので、ハンマーで2回。
    /// ② 泥の堀に囲まれた島のまん中（Island）へ跳んで下がり、泥の波（広がる輪。ジャンプで越える）を出す。3回で息切れ。板の橋で堀を渡り、ハンマーで2回。
    /// ③ 空へ逃げる。空を回り、印を出して泥のかたまりを落とす（印の中にいるとハート1。落ちた所は小さな粘土だまりになる）。
    ///    3回落とすと疲れて、主人公のいる側へ少し寄って下りる。塔の上からボールを中心に3回で倒れる。
    /// 倒れると OnDefeated（エンディングへ）。動きは固定ステップで、時間から位置を決める。
    /// </summary>
    public class BossNigoriOu : MonoBehaviour, ISimulated
    {
        public NigoriOuBrain Brain { get; private set; }
        public static System.Action<BossNigoriOu> OnDefeated;
        public const float BodyHeight = 3.4f, BodyRadius = 1.3f;
        public const float MeleeRange = 3.6f;          // ハンマーの当たりと数える近さ
        public const float DriftHeight = 17f, LowHeight = 14f, DriftRadius = 6f, DriftDegPerSec = 26f;
        public const float LowLean = 5f;               // 疲れて下りるとき、主人公の側へ寄る長さ
        public const float DropRadius = 1.7f;
        public const int DropClay = 20;                // 落ちた泥は小さな粘土だまりになる
        public const float CoreRadius = 1.4f;

        public bool Defeated => Brain != null && Brain.State == NigoriOuState.Dead;
        public Vector3 Front { get; private set; }
        public Vector3 Island { get; private set; }
        public Vector3 DropSpot { get; private set; }
        public bool Aiming => Brain != null && Brain.State == NigoriOuState.Aim;
        public readonly List<Enemy> Minions = new List<Enemy>();
        public int WaveHitsOnPlayer { get; private set; }
        public int DropHitsOnPlayer { get; private set; }
        public Transform Core => core;
        public int MinionsLeft { get { int n = 0; foreach (var m in Minions) if (m != null && m.Alive) n++; return n; } }

        Transform player, visual, core, coreLook, marker;
        readonly List<Transform> waveBlobs = new List<Transform>();
        float angle, lowBlend;
        CapsuleCollider bodyCol;
        NigoriOuState prevState = NigoriOuState.Idle;
        Vector3 lowPoint, retreatFrom;
        bool started;

        public static BossNigoriOu Spawn(Transform parent, Vector3 front, Vector3 island, ArtSet art = null)
        {
            var g = new GameObject("Boss_NigoriOu");
            g.SetActive(false);
            NavBake.Ignore(g);
            g.transform.SetParent(parent, false);
            g.transform.position = front;
            var b = g.AddComponent<BossNigoriOu>();
            b.Front = front;
            b.Island = island;
            b.BuildLook(art ?? ArtSet.Load());
            g.SetActive(true);
            return b;
        }

        void Awake()
        {
            Brain = new NigoriOuBrain();
            var col = bodyCol = gameObject.AddComponent<CapsuleCollider>();
            col.radius = BodyRadius;
            col.height = BodyHeight;
            col.center = new Vector3(0, BodyHeight * 0.5f, 0);
            gameObject.AddComponent<NigoriOuBody>().Boss = this;
            var c = new GameObject("Core");
            c.transform.SetParent(transform, false);
            c.transform.localPosition = new Vector3(0, BodyHeight * 0.55f, 0);
            c.AddComponent<SphereCollider>().radius = CoreRadius;
            c.AddComponent<NigoriOuCore>().Boss = this;
            core = c.transform;
        }

        void BuildLook(ArtSet art)
        {
            visual = new GameObject("Visual").transform;
            visual.SetParent(transform, false);
            var prefab = art != null ? art.Model("Boss_NigoriOu") : null;
            if (prefab != null)
            {
                var go = Instantiate(prefab, visual, false);
                foreach (var col in go.GetComponentsInChildren<Collider>()) DestroyImmediate(col);
                var bb = new Bounds(); bool any = false;
                foreach (var r in go.GetComponentsInChildren<Renderer>()) { if (!any) { bb = r.bounds; any = true; } else bb.Encapsulate(r.bounds); }
                if (any) go.transform.localScale = Vector3.one * (BodyHeight / Mathf.Max(0.1f, bb.size.y));
            }
            else
            {
                var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                DestroyImmediate(body.GetComponent<Collider>());
                body.transform.SetParent(visual, false);
                body.transform.localPosition = new Vector3(0, BodyHeight * 0.5f, 0);
                body.transform.localScale = new Vector3(BodyRadius * 2f, BodyHeight * 0.5f, BodyRadius * 2f);
                body.GetComponent<Renderer>().sharedMaterial = Tinted(new Color(0.35f, 0.3f, 0.28f), 0.3f);
            }
            var glow = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            DestroyImmediate(glow.GetComponent<Collider>());
            glow.name = "CoreLook";
            glow.transform.SetParent(transform, false);
            glow.transform.localPosition = new Vector3(0, BodyHeight * 0.55f, BodyRadius * 0.7f);
            glow.transform.localScale = Vector3.one * 0.9f;
            glow.GetComponent<Renderer>().sharedMaterial = Tinted(new Color(1f, 0.6f, 0.25f), 0.95f);
            coreLook = glow.transform;
            var mk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            DestroyImmediate(mk.GetComponent<Collider>());
            mk.name = "DropMark";
            mk.transform.SetParent(transform.parent, false);
            mk.GetComponent<Renderer>().sharedMaterial = Tinted(new Color(0.2f, 0.14f, 0.1f), 0.2f);
            marker = mk.transform;
            marker.gameObject.SetActive(false);
            var mud = Tinted(new Color(0.42f, 0.32f, 0.24f), 0.4f);
            for (int i = 0; i < 28; i++)
            {
                var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                DestroyImmediate(s.GetComponent<Collider>());
                s.name = "WaveBlob";
                s.transform.SetParent(transform.parent, false);
                s.GetComponent<Renderer>().sharedMaterial = mud;
                s.SetActive(false);
                waveBlobs.Add(s.transform);
            }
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

        void OnEnable() { if (started) SimLoop.Instance?.Register(this); }
        void OnDisable() => SimLoop.Instance?.Unregister(this);

        public void SimStep(in InputFrame input, float dt)
        {
            if (player == null || Brain.State == NigoriOuState.Dead) return;
            var to = player.position - (Brain.Phase == 1 ? Front : Island);
            to.y = 0;
            var before = prevState;   // 前のステップの終わり（ハンマーでの変化は、シミュレーションの外で起きるので）
            Brain.Step(dt, to.magnitude, MinionsLeft);
            if (Brain.SummonNow) SummonMinions();
            if (before != NigoriOuState.Retreat && Brain.State == NigoriOuState.Retreat) retreatFrom = transform.position;
            if (before != NigoriOuState.Tired && Brain.State == NigoriOuState.Tired)
            {
                var side = player.position - Island; side.y = 0;
                lowPoint = Island + Vector3.up * LowHeight + (side.sqrMagnitude > 0.01f ? side.normalized * LowLean : Vector3.zero);
            }
            if (before != NigoriOuState.Rise && Brain.State == NigoriOuState.Rise) MakeBridge();
            if (Brain.AimNow) DropSpot = GroundUnder(player.position);
            if (Brain.DropNow) DropMud();
            // 泥の波
            if (Brain.WaveRadius >= 0)
            {
                var d = player.position - Island; d.y = 0;
                var motor = player.GetComponent<PlayerMotor>();
                float height = motor != null && motor.Grounded ? 0f : 1f;
                if (Brain.WaveHits(d.magnitude, height))
                {
                    var hp = player.GetComponent<PlayerHealth>();
                    if (hp != null && hp.CanAct) { hp.Hurt(1, Island); WaveHitsOnPlayer++; }
                }
            }
            Move(dt);
            prevState = Brain.State;
            if (Brain.DiedNow) Defeat();
        }

        void Move(float dt)
        {
            // 空では体の当たりを消す（塔からのボールが、中心より先に体に当たらないように）
            if (bodyCol != null && bodyCol.enabled == (Brain.Phase >= 3)) bodyCol.enabled = Brain.Phase < 3;
            switch (Brain.Phase)
            {
                case 1:
                    transform.position = Front;
                    break;
                case 2:
                    if (Brain.State == NigoriOuState.Retreat)
                    {
                        float k = Mathf.Clamp01(Brain.StateTime / NigoriOuBrain.RetreatSeconds);
                        transform.position = Vector3.Lerp(retreatFrom, Island, k) + Vector3.up * (4f * Mathf.Sin(k * Mathf.PI));
                    }
                    else transform.position = Island;
                    break;
                default:
                    bool low = Brain.Low || Brain.State == NigoriOuState.Dying;
                    lowBlend = Mathf.MoveTowards(lowBlend, low ? 1f : 0f, dt / 1.2f);
                    if (!low && Brain.State != NigoriOuState.Rise) angle += DriftDegPerSec * dt;
                    float a = angle * Mathf.Deg2Rad;
                    var high = Island + new Vector3(Mathf.Cos(a) * DriftRadius, DriftHeight, Mathf.Sin(a) * DriftRadius);
                    if (Brain.State == NigoriOuState.Rise)
                    {
                        float k = Mathf.Clamp01(Brain.StateTime / NigoriOuBrain.RiseSeconds);
                        transform.position = Vector3.Lerp(Island, high, k * k * (3f - 2f * k));
                        return;
                    }
                    var down = lowPoint;
                    if (Brain.State == NigoriOuState.Dying)
                        down = Vector3.Lerp(lowPoint, Island, Brain.StateTime / NigoriOuBrain.DyingSeconds);
                    float s = lowBlend * lowBlend * (3f - 2f * lowBlend);
                    transform.position = Vector3.Lerp(high, down, s);
                    break;
            }
        }

        void SummonMinions()
        {
            Minions.Clear();
            var toward = player.position - Front; toward.y = 0;
            var fwd = toward.sqrMagnitude > 0.01f ? toward.normalized : Vector3.back;
            var right = Vector3.Cross(Vector3.up, fwd);
            for (int i = 0; i < NigoriOuBrain.MinionCount; i++)
            {
                var p = Front + fwd * 2.8f + right * ((i - 1) * 2.4f);
                Minions.Add(Enemy.Spawn(transform.parent, GroundUnder(p + Vector3.up * 3f) + Vector3.up * 0.05f, "nigori"));
            }
            Fx.RaiseHit(Front + Vector3.up * 2f, 3);
        }

        /// <summary>空へ逃げると、王のいた島から庭の入口側へ、泥が固まった道ができる（島から外へ戻れるように）。</summary>
        public GameObject Bridge { get; private set; }
        public const float BridgeFrom = 3f, BridgeTo = 12f, BridgeWidth = 2.4f;
        void MakeBridge()
        {
            if (Bridge != null) return;
            var dir = Front - Island; dir.y = 0;
            dir = dir.sqrMagnitude > 0.01f ? dir.normalized : Vector3.left;
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = "MudBridge";
            g.transform.SetParent(transform.parent, false);
            float len = BridgeTo - BridgeFrom;
            g.transform.position = Island + dir * (BridgeFrom + len * 0.5f) + Vector3.down * 0.25f;
            g.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            g.transform.localScale = new Vector3(BridgeWidth, 0.5f, len);
            g.GetComponent<Renderer>().sharedMaterial = Tinted(new Color(0.5f, 0.4f, 0.32f), 0.45f);
            Bridge = g;
            Fx.RaiseHit(Island + dir * 7f, 3);
        }

        Vector3 GroundUnder(Vector3 p)
        {
            var ps = gameObject.scene.GetPhysicsScene();
            if (ps.Raycast(p + Vector3.up * 0.6f, Vector3.down, out var hit, 30f, ~0, QueryTriggerInteraction.Ignore)) return hit.point;
            return p;
        }

        void DropMud()
        {
            var d = player.position - DropSpot;
            if (new Vector2(d.x, d.z).magnitude <= DropRadius && d.y > -0.6f && d.y < 2.5f)
            {
                var hp = player.GetComponent<PlayerHealth>();
                if (hp != null) hp.Hurt(1, player.position + Vector3.up);
                DropHitsOnPlayer++;
            }
            var clay = player.GetComponent<PlayerClay>();
            ClayPuddle.Spawn(transform.parent, DropSpot + Vector3.up * 0.02f, clay, DropClay, true);
            Fx.RaiseHit(DropSpot + Vector3.up * 0.2f, 3);
        }

        /// <summary>体に当たった（NigoriOuBody から）。近くからの当たり（ハンマー）だけ数える。</summary>
        public void BodyHit(Vector3 from)
        {
            var d = from - transform.position; d.y = 0;
            if (d.magnitude > MeleeRange) return;
            if (Brain.HammerHit()) Fx.RaiseHit(transform.position + Vector3.up * 2f, 3);
        }

        /// <summary>空で、中心にボールが当たった（NigoriOuCore から）。</summary>
        public void CoreHit(Vector3 from)
        {
            if (Brain.BallHit()) Fx.RaiseHit(core.position, 3);
        }

        void Defeat()
        {
            Fx.RaiseDefeat(transform.position);
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            Targets.Remove(core.GetComponent<NigoriOuCore>());
            marker.gameObject.SetActive(false);
            if (GameState.Instance != null) GameState.Instance.Progress.Cleared = true;   // クリア（保存は SaveSystem）
            OnDefeated?.Invoke(this);
        }

        void Update()
        {
            if (visual == null) return;
            float t = Brain.StateTime, squash = 1f, lean = 0f;
            switch (Brain.State)
            {
                case NigoriOuState.Guard: squash = 1f + 0.04f * Mathf.Sin(Time.time * 4f); break;
                case NigoriOuState.Stunned: case NigoriOuState.Pant: squash = 0.75f + 0.05f * Mathf.Sin(Time.time * 6f); lean = 12f; break;
                case NigoriOuState.Windup: squash = 1f + 0.12f * Mathf.Clamp01(t / NigoriOuBrain.WindupSeconds); lean = -8f; break;
                case NigoriOuState.Hurt: lean = 10f * Mathf.Sin(t * 40f); break;
                case NigoriOuState.Dying: squash = Mathf.Lerp(1f, 0.15f, t / NigoriOuBrain.DyingSeconds); break;
                case NigoriOuState.Dead: squash = 0.15f; break;
            }
            visual.localScale = new Vector3(1f / Mathf.Sqrt(squash), squash, 1f / Mathf.Sqrt(squash));
            visual.localRotation = Quaternion.Euler(lean, 0, 0);
            if (player != null)
            {
                var f = player.position - transform.position; f.y = 0;
                if (f.sqrMagnitude > 0.01f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(f), 4f * Time.deltaTime);
            }
            coreLook.gameObject.SetActive(Brain.HammerOpen || Brain.Low);
            bool aiming = Brain.State == NigoriOuState.Aim;
            marker.gameObject.SetActive(aiming);
            if (aiming)
            {
                float grow = 0.5f + 0.5f * Mathf.Clamp01(t / NigoriOuBrain.AimSeconds);
                marker.position = DropSpot + Vector3.up * 0.03f;
                marker.localScale = new Vector3(DropRadius * 2f * grow, 0.02f, DropRadius * 2f * grow);
            }
            float r = Brain.WaveRadius;
            for (int i = 0; i < waveBlobs.Count; i++)
            {
                bool on = r >= 0;
                if (waveBlobs[i].gameObject.activeSelf != on) waveBlobs[i].gameObject.SetActive(on);
                if (!on) continue;
                float a = i * Mathf.PI * 2f / waveBlobs.Count;
                waveBlobs[i].position = Island + new Vector3(Mathf.Cos(a) * r, 0.25f, Mathf.Sin(a) * r);
                waveBlobs[i].localScale = new Vector3(0.9f + r * 0.08f, 0.5f, 0.9f + r * 0.08f);
            }
        }

        void OnDestroy()
        {
            if (marker != null) Destroy(marker.gameObject);
            foreach (var b in waveBlobs) if (b != null) Destroy(b.gameObject);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { OnDefeated = null; }
    }

    /// <summary>にごり王の体（ハンマーで叩く所）。</summary>
    public class NigoriOuBody : MonoBehaviour, IHittable
    {
        public BossNigoriOu Boss;
        public bool Alive => Boss != null && Boss.Brain != null && Boss.Brain.Alive;
        public void TakeHit(int damage, Vector3 from) => Boss?.BodyHit(from);
    }

    /// <summary>空のにごり王の中心（ボールを当てる所）。疲れて下りている時だけ、ねらえて数える。</summary>
    public class NigoriOuCore : MonoBehaviour, ITargetable
    {
        public BossNigoriOu Boss;
        public Vector3 AimPoint => transform.position;
        public Vector3 MarkerPoint => transform.position + Vector3.up * 1.8f;
        public bool Alive => Boss != null && Boss.Brain != null && Boss.Brain.BallOpen;
        void OnEnable() => Targets.Add(this);
        void OnDisable() => Targets.Remove(this);
        public void TakeHit(int damage, Vector3 from) => Boss?.CoreHit(from);
    }
}
