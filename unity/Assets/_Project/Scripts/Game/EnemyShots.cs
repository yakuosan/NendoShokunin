using Nendo.Core;
using UnityEngine;

namespace Nendo.Game
{
    /// <summary>
    /// 泥の玉（どろなげが投げる、T-206）。放物線で、投げたときの主人公の所へ飛ぶ。当たるとハートが減る。盾で防げる。
    /// 地面や壁に当たると消える。動きは固定ステップ（物理の体は使わない）。
    /// </summary>
    public class MudBall : MonoBehaviour, ISimulated
    {
        public const float HitRadius = 0.7f;
        public static int Landed, Blocked, HitPlayer;
        Vector3 vel;
        float age;
        int damage;
        PlayerMotor player;
        bool done;

        public static MudBall Spawn(Transform parent, Vector3 from, Vector3 to, int damage)
        {
            var g = new GameObject("MudBall");
            NavBake.Ignore(g);
            g.transform.SetParent(parent, false);
            g.transform.position = from;
            var c = g.AddComponent<MudBall>();
            c.damage = damage;
            var d = to - from;
            var flat = new Vector3(d.x, 0, d.z);
            float t = Mathf.Max(0.35f, flat.magnitude / EnemyKinds.MudSpeed);
            c.vel = flat / t + Vector3.up * ((d.y - 0.5f * Physics.gravity.y * t * t) / t);
            var look = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            DestroyImmediate(look.GetComponent<Collider>());
            look.transform.SetParent(g.transform, false);
            look.transform.localScale = Vector3.one * 0.45f;
            look.GetComponent<Renderer>().sharedMaterial = Mat();
            foreach (var m in FindObjectsOfType<PlayerMotor>()) if (m.gameObject.scene == g.scene) c.player = m;
            SimLoop.Instance?.Register(c);
            return c;
        }

        static Material mat;
        static Material Mat()
        {
            if (mat != null) return mat;
            mat = new Material(Greybox.Grey(0.4f));
            var col = new Color(0.4f, 0.31f, 0.24f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            mat.color = col;
            return mat;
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
                    else
                    {
                        var hp = player.GetComponent<PlayerHealth>();
                        if (hp != null) hp.Hurt(damage, p);
                        HitPlayer++;
                    }
                    Fx.RaiseHit(next, 1);
                    End();
                    return;
                }
            }
            if (gameObject.scene.GetPhysicsScene().Raycast(p, vel.normalized, out var hit, (next - p).magnitude + 0.1f, ~0, QueryTriggerInteraction.Ignore) &&
                hit.collider.GetComponentInParent<Enemy>() == null)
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
        static void ResetStatics() { Landed = Blocked = HitPlayer = 0; }
    }

    /// <summary>いろすいに色を吸われた跡（灰色の丸）。見た目だけで、少しずつ消える。</summary>
    public class GreySpot : MonoBehaviour
    {
        public const float Seconds = 10f;
        float age;
        Material m;

        public static GreySpot Spawn(Transform parent, Vector3 at)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            DestroyImmediate(g.GetComponent<Collider>());
            g.name = "GreySpot";
            g.transform.SetParent(parent, false);
            g.transform.position = at + Vector3.up * 0.03f;
            g.transform.localScale = new Vector3(3f, 0.01f, 3f);
            var s = g.AddComponent<GreySpot>();
            s.m = new Material(Greybox.Grey(0.55f));
            g.GetComponent<Renderer>().sharedMaterial = s.m;
            return s;
        }

        void Update()
        {
            age += Time.deltaTime;
            float k = Mathf.Clamp01(1f - (age - Seconds * 0.6f) / (Seconds * 0.4f));
            transform.localScale = new Vector3(3f * k, 0.01f, 3f * k);
            if (age > Seconds) Destroy(gameObject);
        }

        void OnDestroy() { if (m != null) Destroy(m); }
    }
}
