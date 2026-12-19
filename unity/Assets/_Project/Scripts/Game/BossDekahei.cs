using Nendo.Core;
using UnityEngine;

namespace Nendo.Game
{
    /// <summary>
    /// 泉の番人「でか兵」（T-110、設計 6.4）。決まりは DekaheiBrain。
    /// - 体：高さ 3m の箱の当たり（はしごを立てかけられる。上の面＝肩に乗れる）。動かず、北（−z）を向く。
    /// - 頭：当たりのない玉（道具だけが当たる）。腕が刺さっている間は、前へかがんで低くなる（肩の上からハンマーが届く）。
    /// - 波：たたいた所から輪になって広がる。地面にいる主人公に当たる（ジャンプでよける）。
    /// - 倒すと、ぺたんとつぶれて大きな粘土だまりになり、守っていた色の泉が開く。
    /// 見た目は粘土のモデル（Boss_Dekahei、骨なし）を、状態に合わせて傾け・沈め・光らせる。
    /// </summary>
    public class BossDekahei : MonoBehaviour, ISimulated
    {
        public const float BodyHeight = 3.0f;
        public static readonly Vector3 BodySize = new Vector3(2.6f, BodyHeight, 1.8f);
        // 頭の玉（体の原点から）：立っているときと、かがんだとき
        // 体の前は local の +z（置くときに 180° 回して、北＝−z を向ける）
        static readonly Vector3 HeadUp = new Vector3(0, 3.9f, 0.3f);
        static readonly Vector3 HeadDown = new Vector3(0, 3.3f, 1.5f);   // 前へ 20° かがんだときの頭（肩は高さ 3m のまま）
        const float HeadRadius = 0.6f;

        public DekaheiBrain Brain { get; private set; }
        public ColorFountain Guards;
        public bool Defeated => Brain != null && Brain.State == BossState.Dead;
        public int WaveHitsOnPlayer { get; private set; }
        public int Shakes { get; private set; }
        public static System.Action<BossDekahei> OnDefeated;

        Transform player;
        PlayerHealth health;
        Transform head, visual, model, wave;
        float baseY;

        public static BossDekahei Spawn(Transform parent, Vector3 pos, ColorFountain guards = null)
        {
            var g = new GameObject("Boss_Dekahei");
            NavBake.Ignore(g);
            g.SetActive(false);
            g.transform.SetParent(parent, false);
            g.transform.position = pos;
            g.transform.rotation = Quaternion.Euler(0, 180f, 0);   // 北（−z、崖を登ってくる方）を向く
            var b = g.AddComponent<BossDekahei>();
            b.Guards = guards;
            if (guards != null) guards.Locked = true;
            g.SetActive(true);
            return b;
        }

        void Awake()
        {
            Brain = new DekaheiBrain();
            baseY = transform.position.y;
            var body = new GameObject("Body");
            body.transform.SetParent(transform, false);
            var box = body.AddComponent<BoxCollider>();
            box.size = BodySize;
            box.center = new Vector3(0, BodyHeight * 0.5f, 0);
            var h = new GameObject("Head");
            h.transform.SetParent(transform, false);
            h.transform.localPosition = HeadUp;
            var sc = h.AddComponent<SphereCollider>();
            sc.isTrigger = true;
            sc.radius = HeadRadius;
            var hp = h.AddComponent<BossHead>();
            hp.Boss = this;
            head = h.transform;
            BuildVisual();
        }

        void OnEnable() => SimLoop.Instance?.Register(this);
        void Start()
        {
            foreach (var p in FindObjectsOfType<PlayerHealth>()) if (p.gameObject.scene == gameObject.scene) { health = p; player = p.transform; }
        }
        void OnDisable() => SimLoop.Instance?.Unregister(this);

        /// <summary>主人公が肩（体の上の面）に乗っているか。</summary>
        public bool PlayerOnTop
        {
            get
            {
                if (player == null) return false;
                var l = transform.InverseTransformPoint(player.position);
                return l.y > BodyHeight - 0.15f && Mathf.Abs(l.x) < BodySize.x * 0.5f + 0.2f && Mathf.Abs(l.z) < BodySize.z * 0.5f + 0.2f;
            }
        }

        public void SimStep(in InputFrame input, float dt)
        {
            if (player == null) return;
            var d = player.position - transform.position;
            d.y = 0;
            Brain.Step(dt, d.magnitude, PlayerOnTop);
            if (Brain.SlamNow) Fx.Land?.Invoke(transform.position + transform.forward * 2f, 14f);
            if (Brain.ShakeNow && health != null && health.CanAct)
            {
                Shakes++;
                health.Hurt(1, transform.position + Vector3.up * BodyHeight);   // 肩からふり落とす
            }
            if (Brain.WaveHits(d.magnitude, player.position.y - baseY) && health != null)
            {
                WaveHitsOnPlayer++;
                health.Hurt(1, transform.position);
            }
            // 頭は、腕が刺さっている間は前へかがんで低くなる
            bool down = Brain.State == BossState.Slam || Brain.State == BossState.Stuck;
            head.localPosition = down ? HeadDown : HeadUp;
            if (Brain.BecameClayNow)
            {
                var clay = player.GetComponent<PlayerClay>();
                ClayPuddle.Spawn(transform.parent, transform.position + Vector3.up * 0.02f, clay, DekaheiBrain.ClayDrop, true);
                if (Guards != null) Guards.Locked = false;
                OnDefeated?.Invoke(this);
                foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
                SimLoop.Instance?.Unregister(this);
            }
        }

        internal void HeadHit(int damage, Vector3 from)
        {
            if (!Brain.Alive) return;
            if (Brain.TakeHeadHit())
            {
                Fx.RaiseHit(head.position, 2);
                flash = 1f;
                if (!Brain.Alive)
                {
                    Fx.RaiseDefeat(head.position);
                    GetComponentInChildren<BoxCollider>().enabled = false;   // 肩から下ろす
                }
            }
            else Fx.RaiseHit(head.position, 0);   // はじかれる
        }

        // ------------------------------------------------------------ 見た目（結果には関わらない）
        float flash;
        Renderer[] bodyRenderers;
        Renderer[] glowRenderers;
        MaterialPropertyBlock mpb;
        Material waveMat;

        void BuildVisual()
        {
            visual = new GameObject("Visual").transform;
            visual.SetParent(transform, false);
            var prefab = ArtSet.Load()?.Model("Boss_Dekahei");
            mpb = new MaterialPropertyBlock();
            if (prefab != null)
            {
                var go = Instantiate(prefab, visual, false);
                go.name = "Boss_Dekahei";
                go.transform.localRotation = Quaternion.identity;   // モデルの前は +z。体の向きは root の回転で決める
                foreach (var c in go.GetComponentsInChildren<Collider>()) DestroyImmediate(c);
                model = go.transform;
                var b = new System.Collections.Generic.List<Renderer>();
                var gl = new System.Collections.Generic.List<Renderer>();
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                {
                    var n = r.sharedMaterial != null ? r.sharedMaterial.name : "";
                    if (n.StartsWith("glow__") || n.StartsWith("clay__ffffff")) gl.Add(r); else b.Add(r);
                }
                bodyRenderers = b.ToArray();
                glowRenderers = gl.ToArray();
            }
            else
            {
                var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                DestroyImmediate(cube.GetComponent<Collider>());
                cube.transform.SetParent(visual, false);
                cube.transform.localPosition = new Vector3(0, 2.2f, 0);
                cube.transform.localScale = new Vector3(2.8f, 4.4f, 2f);
                var m = Greybox.Grey(0.5f);
                m.color = new Color(0.4f, 0.38f, 0.44f);
                cube.GetComponent<Renderer>().sharedMaterial = m;
                bodyRenderers = new[] { cube.GetComponent<Renderer>() };
                glowRenderers = new Renderer[0];
            }
            // 波の輪（平たい輪。半径 1 で作り、大きさで広げる）
            wave = new GameObject("Wave").transform;
            wave.SetParent(transform.parent != null ? transform.parent : transform, false);
            var mf = wave.gameObject.AddComponent<MeshFilter>();
            mf.sharedMesh = RingMesh(48, DekaheiBrain.WaveHalfWidth);
            var mr = wave.gameObject.AddComponent<MeshRenderer>();
            waveMat = Greybox.Grey(0.5f);
            waveMat.color = new Color(0.72f, 0.58f, 0.45f);
            mr.sharedMaterial = waveMat;
            wave.gameObject.SetActive(false);
        }

        /// <summary>土の盛り上がりの輪のメッシュ（形は UpdateRing で、半径ごとに作り直す）。</summary>
        static Mesh RingMesh(int seg, float w)
        {
            var m = new Mesh { name = "WaveRing" };
            m.MarkDynamic();
            return m;
        }

        void UpdateRing(float r)
        {
            var mf = wave.GetComponent<MeshFilter>();
            int seg = 48;
            float w = DekaheiBrain.WaveHalfWidth;
            var v = new Vector3[seg * 3];
            var t = new int[seg * 12];
            for (int i = 0; i < seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                var dir = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                v[i * 3] = dir * Mathf.Max(0, r - w);
                v[i * 3 + 1] = dir * r + Vector3.up * 0.5f;      // 盛り上がった土の山
                v[i * 3 + 2] = dir * (r + w);
                int j = (i + 1) % seg;
                int k = i * 12;
                t[k] = i * 3; t[k + 1] = j * 3; t[k + 2] = i * 3 + 1;
                t[k + 3] = j * 3; t[k + 4] = j * 3 + 1; t[k + 5] = i * 3 + 1;
                t[k + 6] = i * 3 + 1; t[k + 7] = j * 3 + 1; t[k + 8] = i * 3 + 2;
                t[k + 9] = j * 3 + 1; t[k + 10] = j * 3 + 2; t[k + 11] = i * 3 + 2;
            }
            var mesh = mf.sharedMesh;
            mesh.Clear();
            mesh.vertices = v;
            mesh.triangles = t;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        void Update() => RefreshVisual();

        /// <summary>確かめの絵（エディター）用：Awake が呼ばれない所でも、決まった状態の姿にする。</summary>
        public void Preview(BossState s, float stateTime, float waveRadius = -1f)
        {
            if (Brain == null) Awake();
            Brain.ForceStateForPreview(s, stateTime);
            RefreshVisual();
            if (waveRadius > 0)
            {
                wave.gameObject.SetActive(true);
                wave.position = transform.position + Vector3.up * 0.02f;
                UpdateRing(waveRadius);
            }
        }

        void RefreshVisual()
        {
            if (Brain == null || visual == null) return;
            flash = Mathf.Max(0, flash - Time.unscaledDeltaTime * 3f);
            float st = Brain.StateTime;
            float pitch = 0, glow = 0, grey = 0, weak = 0.3f;
            Vector3 scale = Vector3.one, pos = Vector3.zero;
            switch (Brain.State)
            {
                case BossState.Idle:
                case BossState.Stand:
                    float br = Mathf.Sin(Time.time * 1.6f) * 0.015f;
                    scale = new Vector3(1 + br, 1 - br, 1 + br);
                    break;
                case BossState.Windup:
                {
                    float k = Mathf.Clamp01(st / DekaheiBrain.WindupSeconds);
                    glow = k;                                       // ため：体が光る
                    pitch = -10f * k;                               // 腕をふり上げて、のけぞる
                    scale = new Vector3(1f, 1f + 0.08f * k, 1f);
                    pos.x = Mathf.Sin(st * 60f) * 0.03f * k;
                    break;
                }
                case BossState.Slam:
                {
                    float k = Mathf.Clamp01(st / DekaheiBrain.SlamSeconds);
                    pitch = Mathf.Lerp(-10f, 20f, Mathf.SmoothStep(0, 1, k * 2f));   // 地面をたたく
                    break;
                }
                case BossState.Stuck:
                    pitch = 20f;                                    // 腕が地面に刺さって、前へかがんだまま
                    pos.x = Mathf.Sin(st * 9f) * 0.04f;              // 抜こうとして、もがく
                    weak = 0.7f + 0.3f * Mathf.Sin(st * 8f);        // 頭のこぶが光る（弱点）
                    break;
                case BossState.PullOut:
                {
                    float k = Mathf.Clamp01(st / DekaheiBrain.PullOutSeconds);
                    pitch = Mathf.Lerp(20f, 0f, k);
                    break;
                }
                case BossState.Dying:
                case BossState.Dead:
                {
                    float d = Mathf.Clamp01(st / DekaheiBrain.DyingSeconds);
                    if (Brain.State == BossState.Dead) d = 1f;
                    scale = new Vector3(1f + 0.6f * d, Mathf.Lerp(1f, 0.08f, d), 1f + 0.6f * d);   // ぺたん
                    pitch = 20f * (1 - d);
                    grey = d;
                    weak = 0;
                    break;
                }
            }
            visual.localPosition = pos;
            visual.localRotation = Quaternion.Euler(pitch, 0, 0);   // 前（local +z）へ傾ける
            visual.localScale = scale;
            var e = new Color(0.95f, 0.9f, 1f) * (glow * 0.8f) + Color.white * (flash * 0.5f);
            foreach (var r in bodyRenderers)
            {
                r.GetPropertyBlock(mpb);
                mpb.SetColor("_EmissionColor", e);
                mpb.SetFloat("_Grey", grey);
                r.SetPropertyBlock(mpb);
            }
            foreach (var r in glowRenderers)
            {
                r.GetPropertyBlock(mpb);
                mpb.SetColor("_EmissionColor", new Color(1f, 0.6f, 0.25f) * (weak * 2.5f));
                r.SetPropertyBlock(mpb);
            }
            if (wave != null && Application.isPlaying)
            {
                bool on = Brain.WaveRadius >= 0;
                if (wave.gameObject.activeSelf != on) wave.gameObject.SetActive(on);
                if (on)
                {
                    wave.position = transform.position + Vector3.up * 0.02f;
                    UpdateRing(Brain.WaveRadius);
                }
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { OnDefeated = null; }
    }

    /// <summary>でか兵の頭（道具が当たる所）。</summary>
    public class BossHead : MonoBehaviour, ITargetable
    {
        public BossDekahei Boss;
        public Vector3 AimPoint => transform.position;
        public Vector3 MarkerPoint => transform.position + Vector3.up * 0.9f;
        public bool Alive => Boss != null && Boss.Brain != null && Boss.Brain.Alive;
        void OnEnable() => Targets.Add(this);
        void OnDisable() => Targets.Remove(this);
        public void TakeHit(int damage, Vector3 from) => Boss?.HeadHit(damage, from);
    }
}
