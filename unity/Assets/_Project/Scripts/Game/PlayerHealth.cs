using Nendo.Core;
using UnityEngine;

namespace Nendo.Game
{
    /// <summary>
    /// 主人公のハートと復活（T-014、R-COMBAT-03, 04）。
    /// 攻撃を受けると、こねるのを取り消し、少し吹き飛んでよろける。
    /// ハートが 0 か、FallY より下に落ちると、べちゃっとつぶれて、最後に触った粘土の泉で復活する。
    /// </summary>
    public class PlayerHealth : MonoBehaviour, ISimulated, IPlayerHurt
    {
        public PlayerHealthLogic Logic { get; private set; }
        public Vector3 RespawnPoint;
        public float FallY = -5f;          // 地方の一番低い所より fallBelowRegionMin 下（灰色の部屋は床が 0）
        public int Respawns { get; private set; }

        Rigidbody body;
        PlayerKnead knead;
        Vector3 pendingKnock;

        void Awake()
        {
            Logic = new PlayerHealthLogic(Tune.Data.player);
            body = GetComponent<Rigidbody>();
            RespawnPoint = transform.position;
            FallY = -Tune.Data.player.fallBelowRegionMin;
        }

        PlayerToolUse toolUse;

        void Start()
        {
            toolUse = GetComponent<PlayerToolUse>();
            knead = GetComponent<PlayerKnead>();
            SimLoop.Instance?.Register(this);
            started = true;
        }

        // 地方をしまって出し直したとき（T-111）も、また動く
        bool started;
        void OnEnable() { if (started) SimLoop.Instance?.Register(this); }
        void OnDisable() => SimLoop.Instance?.Unregister(this);

        public bool CanAct => Logic == null || Logic.CanAct;

        /// <summary>主人公の体の速さが一度に変わった量（PlayerMotor が毎ステップ知らせる）。大きければ転ぶ。</summary>
        public void ReportImpact(float velocityChange)
        {
            if (Logic.Impact(velocityChange))
            {
                knead?.Interrupt();
                Fx.Tumble?.Invoke(transform.position);
            }
        }

        public void Hurt(int damage, Vector3 from)
        {
            if (Logic.CanAct && toolUse != null && toolUse.TryBlock(from)) return;   // 盾で防いだ（T-205）
            if (!Logic.Hurt(damage)) return;
            knead?.Interrupt();
            Fx.Hurt?.Invoke(transform.position);
            var away = transform.position - from;
            away.y = 0;
            pendingKnock = (away.sqrMagnitude > 0.001f ? away.normalized : -transform.forward) * 5f + Vector3.up * 2.5f;
            // SPEC-QUESTION: Q011 攻撃を受けて吹き飛ぶ強さ（仕様にない。仮の値）
        }

        public void SimStep(in InputFrame input, float dt)
        {
            if (pendingKnock != Vector3.zero)
            {
                body.velocity = pendingKnock;
                pendingKnock = Vector3.zero;
            }
            if (Logic.Life != PlayerLife.Down && transform.position.y < FallY) FellIn();
            Logic.Step(dt);
            if (Logic.Life == PlayerLife.Down) body.velocity = new Vector3(0, Mathf.Min(0, body.velocity.y), 0);
            if (Logic.RespawnNow) Respawn();
        }

        /// <summary>崖の下や川に落ちた（設計 4.3：最後に触った粘土の泉で復活）。</summary>
        public void FellIn()
        {
            if (Logic.Life == PlayerLife.Down) return;
            knead?.Interrupt();
            Logic.Fell();
        }

        void Respawn()
        {
            body.velocity = Vector3.zero;
            body.position = RespawnPoint;
            transform.position = RespawnPoint;
            Respawns++;
        }
    }

    /// <summary>
    /// 粘土の泉（復活の場所、R-COMBAT-04、設計 4.3）。触れると、そこが復活の場所になる。
    /// 保存は T-114 でつなぐ。
    /// </summary>
    public class ClaySpring : MonoBehaviour, ISimulated
    {
        public string Id;             // 保存に使う名前（例：r1.spring1）
        public float Radius = 1.3f;   // SPEC-QUESTION: Q012 泉に触れたと判断する距離（仕様にない。仮の値）
        public bool IsCurrent { get; private set; }
        /// <summary>新しい泉に触れて、そこが復活の場所になった（自動保存、T-114）。</summary>
        public static System.Action<ClaySpring> OnTouched;
        PlayerHealth player;
        Material mat;

        void Start()
        {
            foreach (var h in FindObjectsOfType<PlayerHealth>()) if (h.gameObject.scene == gameObject.scene) player = h;
            SimLoop.Instance?.Register(this);
            started = true;
        }

        // 地方をしまって出し直したとき（T-111）も、また動く
        bool started;
        void OnEnable() { if (started) SimLoop.Instance?.Register(this); }
        void OnDisable() => SimLoop.Instance?.Unregister(this);

        public void SimStep(in InputFrame input, float dt)
        {
            if (player == null || !player.CanAct) return;
            var d = player.transform.position - transform.position;
            bool touching = new Vector2(d.x, d.z).sqrMagnitude <= Radius * Radius && Mathf.Abs(d.y) < 1.5f;
            if (touching && (player.RespawnPoint - transform.position).sqrMagnitude > 0.01f)
            {
                player.RespawnPoint = transform.position + Vector3.up * 0.05f;
                if (GameState.Instance != null && Id != null) { GameState.Instance.Progress.LastSpring = Id; GameState.Instance.Progress.TouchSpring(Id); }
                if (Id != null) OnTouched?.Invoke(this);
            }
            IsCurrent = (player.RespawnPoint - (transform.position + Vector3.up * 0.05f)).sqrMagnitude < 0.01f;
        }

        Transform drop;
        Vector3 dropBase;
        Quaternion dropRot;
        float spin;

        void Update()
        {
            // 今の復活の場所は、浮かぶしずく（なければ仮の円柱）が明るく光る。見た目だけ
            if (mat)
            {
                var c = IsCurrent ? new Color(0.95f, 0.62f, 0.4f) : new Color(0.6f, 0.45f, 0.35f);
                mat.SetColor("_BaseColor", c);
                mat.color = c;
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", IsCurrent ? new Color(0.5f, 0.28f, 0.12f) : Color.black);
            }
            if (drop)
            {
                spin += Time.deltaTime;
                drop.localPosition = dropBase + Vector3.up * (0.04f * Mathf.Sin(spin * 1.8f));
                drop.localRotation = Quaternion.Euler(0, spin * 25f, 0) * dropRot;   // ゆっくり回る
            }
        }

        /// <summary>粘土の泉を置く。art があれば、本物のモデル（切り石の輪と、上向きに浮かぶしずく）。なければ仮の円柱。</summary>
        public static ClaySpring Spawn(Transform parent, Vector3 pos, ArtSet art = null)
        {
            var g = new GameObject("ClaySpring");
            g.transform.SetParent(parent, false);
            g.transform.position = pos;
            var s = g.AddComponent<ClaySpring>();
            var model = art != null ? art.Model("ClaySpring") : null;
            if (model != null)
            {
                // 当たりはない（泉の中に立って触れる。縁は 0.24m で、ひざより低い）
                var look = Object.Instantiate(model, g.transform, false);
                look.name = "Look";
                look.transform.localPosition = Vector3.zero;
                foreach (var col in look.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(col);
                foreach (var r in look.GetComponentsInChildren<Renderer>())
                    if (r.name.Contains("Spring_Drop"))
                    {
                        s.mat = r.material;   // このしずくだけの質感（光らせるため）
                        s.drop = r.transform;
                        s.dropBase = r.transform.localPosition;
                        s.dropRot = r.transform.localRotation;
                    }
                return s;
            }
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(ring.GetComponent<Collider>());
            ring.transform.SetParent(g.transform, false);
            ring.transform.localScale = new Vector3(1.8f, 0.12f, 1.8f);
            ring.transform.localPosition = new Vector3(0, 0.12f, 0);
            s.mat = Greybox.Grey(0.5f);
            ring.GetComponent<Renderer>().sharedMaterial = s.mat;
            var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(core.GetComponent<Collider>());
            core.transform.SetParent(g.transform, false);
            core.transform.localPosition = new Vector3(0, 0.35f, 0);
            core.transform.localScale = new Vector3(0.6f, 0.4f, 0.6f);
            var cm = Greybox.Grey(0.5f);
            cm.color = new Color(0.7f, 0.5f, 0.36f);
            core.GetComponent<Renderer>().sharedMaterial = cm;
            return s;
        }
    }

    /// <summary>
    /// 主人公の見た目の動き（結果には関わらない）：攻撃を受けたときの点滅、べちゃっとつぶれる、
    /// 着地や攻撃を受けたときのつぶれと伸び（T-015）。
    /// </summary>
    public class PlayerHurtFx : MonoBehaviour
    {
        PlayerHealth health;
        Transform visual;
        Vector3 baseScale;
        float squash;      // 0〜1：横に広がって縦につぶれる
        float stretch;     // 0〜1：縦にのびる

        void Start()
        {
            health = GetComponent<PlayerHealth>();
            visual = transform.Find("Smooth/Visual");
            if (visual == null) visual = transform.Find("Visual");
            if (visual) baseScale = visual.localScale;
        }

        void OnEnable()
        {
            Fx.Land += OnLand;
            Fx.Hurt += OnHurt;
            Fx.Made += OnMade;
        }

        void OnDisable()
        {
            Fx.Land -= OnLand;
            Fx.Hurt -= OnHurt;
            Fx.Made -= OnMade;
        }

        bool Mine(Vector3 p) => (p - transform.position).sqrMagnitude < 0.25f;
        void OnLand(Vector3 p, float speed) { if (Mine(p)) squash = Mathf.Clamp01(0.4f + speed / 12f); }
        void OnHurt(Vector3 p) { if (Mine(p)) squash = 0.8f; }
        void OnMade(Vector3 p) { if (Mine(p)) stretch = 0.6f; }

        void Update()
        {
            if (health == null || visual == null) return;
            var l = health.Logic;
            if (l.Life == PlayerLife.Down)
            {
                float k = Mathf.Clamp01(l.LifeTime / 0.25f);
                visual.localScale = new Vector3(baseScale.x * (1 + 0.7f * k), baseScale.y * Mathf.Lerp(1, 0.15f, k), baseScale.z * (1 + 0.7f * k));
                visual.gameObject.SetActive(true);
                return;
            }
            float dt = Time.deltaTime;
            squash = Mathf.Max(0, squash - dt / 0.15f * 0.6f);   // 設計 3.2：つぶれ 0.85、戻り 0.15秒
            stretch = Mathf.Max(0, stretch - dt / 0.2f * 0.6f);
            float sq = 0.15f * squash, st = 0.12f * stretch;
            visual.localScale = new Vector3(baseScale.x * (1 + sq - st * 0.5f), baseScale.y * (1 - sq + st), baseScale.z * (1 + sq - st * 0.5f));
            // ぐにゃっと転ぶ（設計 3.1）：前に倒れて少しはね、最後に起き上がる。足もとを中心に回す
            float tilt = 0f;
            if (l.Life == PlayerLife.Tumble)
            {
                float t = l.LifeTime, T = PlayerHealthLogic.TumbleSeconds;
                if (t < 0.22f) tilt = 85f * Mathf.SmoothStep(0, 1, t / 0.22f);
                else if (t < T - 0.4f) tilt = 85f - 10f * Mathf.Abs(Mathf.Sin((t - 0.22f) * 14f)) * Mathf.Exp(-(t - 0.22f) * 5f);
                else tilt = 85f * (1f - Mathf.SmoothStep(0, 1, (t - (T - 0.4f)) / 0.4f));
            }
            visual.localRotation = Quaternion.Euler(tilt, 0, 0);
            // 無敵の間は点滅
            visual.gameObject.SetActive(l.Invincible <= 0 || Mathf.Repeat(Time.unscaledTime * 10f, 1f) > 0.35f);
        }
    }
}
