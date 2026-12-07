using UnityEngine;

namespace Nendo.Game
{
    /// <summary>
    /// 手ごたえの演出を見せる（T-015、R-ART-04）：粘土の粒、土ぼこり、画面の揺れ。
    /// 見た目だけ。乱数はゲームの乱数を使わず、見た目の中だけで使う。
    /// </summary>
    public class FxPresenter : MonoBehaviour
    {
        ParticleSystem bits, puffs;
        System.Random rnd = new System.Random(7);
        static readonly Color ClayCol = new Color(0.65f, 0.47f, 0.35f);
        static readonly Color MudCol = new Color(0.46f, 0.43f, 0.52f);
        static readonly Color DustCol = new Color(0.85f, 0.82f, 0.78f);

        void Awake()
        {
            var mat = new Material(Resources.Load<Material>("Mat_Particle"));
            mat.mainTexture = Circle(64);
            bits = Make("ClayBits", mat, 1.6f, 0.9f);
            puffs = Make("Puffs", mat, -0.15f, 0.6f);
        }

        void OnEnable()
        {
            Fx.Hit += OnHit;
            Fx.Defeat += OnDefeat;
            Fx.Scoop += OnScoop;
            Fx.Land += OnLand;
            Fx.Hurt += OnHurt;
            Fx.Made += OnMade;
            Fx.ColorReturn += OnColorReturn;
        }

        void OnDisable()
        {
            Fx.Hit -= OnHit;
            Fx.Defeat -= OnDefeat;
            Fx.Scoop -= OnScoop;
            Fx.Land -= OnLand;
            Fx.Hurt -= OnHurt;
            Fx.Made -= OnMade;
            Fx.ColorReturn -= OnColorReturn;
        }

        // 色が戻るときの紙吹雪（R-ART-04）。いろいろな色の粒を、泉から高く吹き上げる
        static readonly Color[] Confetti =
        {
            new Color(0.95f, 0.45f, 0.4f), new Color(0.98f, 0.8f, 0.3f), new Color(0.45f, 0.78f, 0.4f),
            new Color(0.4f, 0.65f, 0.95f), new Color(0.85f, 0.5f, 0.85f), Color.white,
        };

        void OnColorReturn(Vector3 p)
        {
            for (int k = 0; k < Confetti.Length; k++)
                Burst(bits, p + Vector3.up * 1.2f, 14, 7f, 0.1f, 0.2f, Confetti[k], 1.6f, true);
            CameraRig.AddTrauma(0.35f);
        }

        void OnHit(Vector3 p, float k)
        {
            Burst(bits, p, 8 + (int)(10 * k), 3f + 3f * k, 0.12f, 0.22f, ClayCol, 0.7f);
            Burst(puffs, p, 4, 1.2f, 0.4f, 0.7f, DustCol, 0.35f);
            CameraRig.AddTrauma(0.25f + 0.35f * k);
        }

        void OnDefeat(Vector3 p)
        {
            Burst(bits, p + Vector3.up * 0.5f, 26, 4.5f, 0.12f, 0.28f, MudCol, 0.9f);
            Burst(puffs, p + Vector3.up * 0.2f, 8, 1.6f, 0.5f, 0.9f, DustCol, 0.5f);
            CameraRig.AddTrauma(0.45f);
        }

        void OnScoop(Vector3 p, int amount) => Burst(bits, p + Vector3.up * 0.1f, 6, 2.2f, 0.08f, 0.16f, ClayCol, 0.5f, true);
        void OnLand(Vector3 p, float speed)
        {
            float k = Mathf.Clamp01((speed - 2f) / 6f);
            Burst(puffs, p + Vector3.up * 0.05f, 5 + (int)(6 * k), 1.5f + 1.5f * k, 0.3f, 0.6f, DustCol, 0.45f, false, true);
            if (k > 0.5f) CameraRig.AddTrauma(0.2f * k);
        }

        void OnHurt(Vector3 p)
        {
            Burst(puffs, p + Vector3.up * 1f, 8, 2.5f, 0.35f, 0.6f, Color.white, 0.4f);
            CameraRig.AddTrauma(0.55f);
        }

        void OnMade(Vector3 p) => Burst(bits, p + Vector3.up * 0.9f, 10, 2f, 0.08f, 0.16f, ClayCol, 0.5f);

        void Burst(ParticleSystem ps, Vector3 at, int n, float speed, float sMin, float sMax, Color c, float life,
                   bool upward = false, bool flatRing = false)
        {
            var e = new ParticleSystem.EmitParams();
            for (int i = 0; i < n; i++)
            {
                var dir = new Vector3(F(-1, 1), upward ? F(0.6f, 1.2f) : F(0.2f, 1f), F(-1, 1));
                if (flatRing) dir.y = F(0.05f, 0.25f);
                e.position = at;
                e.velocity = dir.normalized * speed * F(0.6f, 1.1f);
                e.startSize = F(sMin, sMax);
                e.startLifetime = life * F(0.7f, 1.2f);
                e.startColor = Color.Lerp(c, c * 0.8f, F(0, 1));
                ps.Emit(e, 1);
            }
        }

        float F(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

        ParticleSystem Make(string name, Material mat, float gravity, float drag)
        {
            var g = new GameObject(name);
            g.transform.SetParent(transform, false);
            var ps = g.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.maxParticles = 600;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.useUnscaledTime = true;  // ヒットストップ中も粒は動く
            var em = ps.emission;
            em.enabled = false;
            var sh = ps.shape;
            sh.enabled = false;
            var limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.drag = drag;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, 0.2f));
            var r = g.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            ps.Play();
            return ps;
        }

        static Texture2D Circle(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(c - d)));
            }
            tex.Apply();
            return tex;
        }
    }
}
