using Nendo.Core;
using UnityEngine;

namespace Nendo.Game
{
    /// <summary>
    /// 跳ねるゼリー（地方2、T-201）。上に乗ると、決まった高さまで跳ね上げる（ばねの道具と同じ跳ね方。着地で転ばない）。
    /// 当たりは低い平らな箱（上の面が地面から 0.25m）。
    /// </summary>
    public class JellyPad : MonoBehaviour, ISimulated
    {
        public float BounceHeight = 4.6f;
        public float Radius = 1.6f;
        public int Bounces { get; private set; }
        PlayerMotor player;
        float cooldown;
        Transform look;
        float squish;

        void Start()
        {
            foreach (var m in FindObjectsOfType<PlayerMotor>()) if (m.gameObject.scene == gameObject.scene) player = m;
            SimLoop.Instance?.Register(this);
            started = true;
        }

        bool started;
        void OnEnable() { if (started) SimLoop.Instance?.Register(this); }
        void OnDisable() => SimLoop.Instance?.Unregister(this);

        public void SimStep(in InputFrame input, float dt)
        {
            cooldown -= dt;
            if (player == null || cooldown > 0) return;
            var hp = player.GetComponent<PlayerHealth>();
            if (hp != null && !hp.CanAct) return;
            var d = player.transform.position - transform.position;
            if (new Vector2(d.x, d.z).sqrMagnitude > Radius * Radius || d.y < -0.2f || d.y > 0.7f) return;
            player.Launch(Mathf.Sqrt(2f * -Physics.gravity.y * BounceHeight));
            cooldown = 0.5f;
            Bounces++;
            squish = 1f;
            Fx.Land?.Invoke(transform.position, 6f);
        }

        void Update()
        {
            if (look == null) return;
            squish = Mathf.Max(0, squish - Time.deltaTime * 4f);
            float s = Mathf.Sin(squish * Mathf.PI) * 0.35f;
            look.localScale = new Vector3(1f + s * 0.5f, 1f - s, 1f + s * 0.5f);   // ぷるんと縮む（見た目だけ）
        }

        public static JellyPad Spawn(Transform parent, Vector3 pos, float height, Material jelly, ArtSet art)
        {
            var g = new GameObject("JellyPad");
            g.transform.SetParent(parent, false);
            g.transform.position = pos;
            var pad = g.AddComponent<JellyPad>();
            pad.BounceHeight = height;
            var col = g.AddComponent<BoxCollider>();
            col.size = new Vector3(pad.Radius * 1.8f, 0.25f, pad.Radius * 1.8f);
            col.center = new Vector3(0, 0.125f - 0.05f, 0);
            var look = new GameObject("Look").transform;
            look.SetParent(g.transform, false);
            pad.look = look;
            var model = art != null ? art.Model("JellyBlock") : null;
            if (model != null)
            {
                var m = Object.Instantiate(model, look, false);
                foreach (var c in m.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                // 大きさを、当たりの箱にそろえる
                var b = new Bounds(); bool any = false;
                foreach (var r in m.GetComponentsInChildren<Renderer>()) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
                if (any) m.transform.localScale = new Vector3(pad.Radius * 1.9f / Mathf.Max(0.1f, b.size.x), 0.4f / Mathf.Max(0.1f, b.size.y), pad.Radius * 1.9f / Mathf.Max(0.1f, b.size.z));
            }
            else
            {
                var c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.DestroyImmediate(c.GetComponent<Collider>());
                c.transform.SetParent(look, false);
                c.transform.localPosition = new Vector3(0, 0.12f, 0);
                c.transform.localScale = new Vector3(pad.Radius * 1.9f, 0.12f, pad.Radius * 1.9f);
                if (jelly != null) c.GetComponent<Renderer>().sharedMaterial = jelly;
            }
            return pad;
        }
    }
}
