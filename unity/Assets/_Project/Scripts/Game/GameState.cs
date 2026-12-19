using Nendo.Core;
using UnityEngine;

namespace Nendo.Game
{
    /// <summary>進み具合（GameProgress）を場面の中で1つだけ持つ。保存は T-114。</summary>
    public class GameState : MonoBehaviour
    {
        public static GameState Instance { get; private set; }
        public GameProgress Progress { get; } = new GameProgress();
        public static System.Action<string> OnMold, OnDrop, OnFountain;

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }
    }

    /// <summary>
    /// 近づくと取れる物（色のしずく、型）。固定ステップで距離を見る（ゲームの中身）。見た目は浮いて回る。
    /// </summary>
    public class Pickup : MonoBehaviour, ISimulated
    {
        public enum Kind { Drop, Mold }
        public Kind What;
        public string Id;            // しずくの名前、または型の名前（ladder など）
        public float Radius = 1.1f;  // SPEC-QUESTION: Q018 取れる距離（仕様にない。仮の値）
        public bool Taken { get; private set; }
        Transform player;
        Transform look;
        float spin;

        void Start()
        {
            foreach (var h in FindObjectsOfType<PlayerHealth>()) if (h.gameObject.scene == gameObject.scene) player = h.transform;
            look = transform.childCount > 0 ? transform.GetChild(0) : null;
            SimLoop.Instance?.Register(this);
            started = true;
        }

        // 地方をしまって出し直したとき（T-111）も、また動く
        bool started;
        void OnEnable() { if (started) SimLoop.Instance?.Register(this); }
        void OnDisable() => SimLoop.Instance?.Unregister(this);

        /// <summary>前に取った物（続きから遊ぶとき）：演出なしで消す。</summary>
        public void SetTaken() { Taken = true; gameObject.SetActive(false); }

        public void SimStep(in InputFrame input, float dt)
        {
            if (Taken || player == null) return;
            var d = player.position + Vector3.up * 0.8f - transform.position;
            if (d.sqrMagnitude > Radius * Radius * 1.6f) return;
            Taken = true;
            var gs = GameState.Instance;
            if (What == Kind.Drop)
            {
                if (gs != null && gs.Progress.CollectDrop(Id)) GameState.OnDrop?.Invoke(Id);
            }
            else
            {
                player.GetComponent<PlayerKnead>()?.Logic?.AddMold(Id);
                if (gs != null && gs.Progress.UnlockMold(Id)) GameState.OnMold?.Invoke(Id);
            }
            Fx.Made?.Invoke(transform.position);
            gameObject.SetActive(false);
        }

        void Update()
        {
            if (look == null) return;
            spin += Time.deltaTime;
            look.localRotation = Quaternion.Euler(0, spin * 90f, 0);
            look.localPosition = new Vector3(0, 0.12f * Mathf.Sin(spin * 2.5f), 0);
        }

        public static Pickup Spawn(Transform parent, Vector3 pos, Kind kind, string id, Material mat, Material glow)
        {
            var g = new GameObject(kind == Kind.Drop ? "Drop_" + id : "Mold_" + id);
            g.transform.SetParent(parent, false);
            g.transform.position = pos;
            var p = g.AddComponent<Pickup>();
            NavBake.Ignore(g);
            p.What = kind;
            p.Id = id;
            var vis = new GameObject("Look").transform;
            vis.SetParent(g.transform, false);
            if (kind == Kind.Drop)
            {
                // しずく：とがった玉
                var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.Destroy(s.GetComponent<Collider>());
                s.transform.SetParent(vis, false);
                s.transform.localScale = new Vector3(0.35f, 0.45f, 0.35f);
                s.GetComponent<Renderer>().sharedMaterial = glow != null ? glow : Greybox.Grey(0.9f);
            }
            else
            {
                // 型：台の上の、型の名前の色の板（見た目は仮）
                var b = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.Destroy(b.GetComponent<Collider>());
                b.transform.SetParent(vis, false);
                b.transform.localScale = new Vector3(0.7f, 0.7f, 0.12f);
                b.GetComponent<Renderer>().sharedMaterial = glow != null ? glow : Greybox.Grey(0.9f);
                var stand = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                stand.transform.SetParent(g.transform, false);
                stand.transform.localPosition = new Vector3(0, -0.9f, 0);
                stand.transform.localScale = new Vector3(0.8f, 0.25f, 0.8f);
                if (mat != null) stand.GetComponent<Renderer>().sharedMaterial = mat;
            }
            return p;
        }
    }

    /// <summary>
    /// 色の泉（R-WORLD-03）。触れると、その地方に色が戻る。番人（T-110）を倒すまでは Locked。
    /// </summary>
    public class ColorFountain : MonoBehaviour, ISimulated
    {
        public string Id;
        public float WaveRadius = 70f;
        public float Radius = 1.6f;
        public bool Locked;
        public bool Restored { get; private set; }
        Transform player;

        void Start()
        {
            foreach (var h in FindObjectsOfType<PlayerHealth>()) if (h.gameObject.scene == gameObject.scene) player = h.transform;
            SimLoop.Instance?.Register(this);
            started = true;
        }

        // 地方をしまって出し直したとき（T-111）も、また動く
        bool started;
        void OnEnable() { if (started) SimLoop.Instance?.Register(this); }
        void OnDisable() => SimLoop.Instance?.Unregister(this);

        /// <summary>前に取り戻した泉（続きから遊ぶとき）：知らせも波も出さない。</summary>
        public void SetRestored() { Restored = true; Locked = false; }

        public void SimStep(in InputFrame input, float dt)
        {
            if (Restored || Locked || player == null) return;
            var d = player.position - transform.position;
            if (new Vector2(d.x, d.z).sqrMagnitude > Radius * Radius || Mathf.Abs(d.y) > 1.5f) return;
            Restored = true;
            GameState.Instance?.Progress.RestoreFountain(Id);
            GameState.OnFountain?.Invoke(Id);
            ColorWorld.Instance?.Restore(Id, transform.position, WaveRadius);
        }

        public static ColorFountain Spawn(Transform parent, Vector3 pos, string id, Material stone, Material glow, ArtSet art = null)
        {
            var g = new GameObject("ColorFountain_" + id);
            g.transform.SetParent(parent, false);
            g.transform.position = pos;
            // 本物のモデル（八角の水盤、石の柱、光る宝石、浮かぶ石の輪）があれば、それを使う。当たりはない
            var look = art?.Place("ColorFountain", g.transform, pos);
            if (look != null)
            {
                var cf = g.AddComponent<ColorFountain>();
                cf.Id = id;
                return cf;
            }
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.transform.SetParent(g.transform, false);
            ring.transform.localPosition = new Vector3(0, 0.3f, 0);
            ring.transform.localScale = new Vector3(3.2f, 0.3f, 3.2f);
            Object.Destroy(ring.GetComponent<Collider>());
            if (stone != null) ring.GetComponent<Renderer>().sharedMaterial = stone;
            var gem = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(gem.GetComponent<Collider>());
            gem.transform.SetParent(g.transform, false);
            gem.transform.localPosition = new Vector3(0, 1.6f, 0);
            gem.transform.localRotation = Quaternion.Euler(45, 0, 45);
            gem.transform.localScale = Vector3.one * 0.8f;
            if (glow != null) gem.GetComponent<Renderer>().sharedMaterial = glow;
            var f = g.AddComponent<ColorFountain>();
            f.Id = id;
            return f;
        }
    }

    /// <summary>深い水（川）。中に沈むと、落ちたのと同じく最後の粘土の泉で復活する（設計 4.3）。</summary>
    public class WaterHazard : MonoBehaviour, ISimulated
    {
        public System.Func<Vector3, bool> IsDeepWater;
        PlayerHealth player;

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
            if (player != null && IsDeepWater != null && IsDeepWater(player.transform.position)) player.FellIn();
        }
    }
}
