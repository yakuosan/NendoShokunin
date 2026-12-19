using Nendo.Core;
using UnityEngine;

namespace Nendo.Game
{
    /// <summary>
    /// 動く積み木（地方3 おもちゃの町、T-202）。2つの点のあいだを行ったり来たりする足場。端で少し止まる。
    /// 動きはシミュレーションの時間で決まる（同じ入力なら同じ所）。上に乗った主人公は一緒に運ばれる（PlayerMotor）。
    /// </summary>
    public class MovingBlock : MonoBehaviour, ISimulated
    {
        public Vector3 A, B;
        public float TravelSeconds = 3.2f;   // SPEC-QUESTION: Q030 動く積み木の速さ・止まる時間（仕様にない。仮の値）
        public float PauseSeconds = 1.2f;
        public float Phase;                  // 始まりのずれ（秒）
        public Vector3 Velocity { get; private set; }
        Rigidbody body;
        float time;

        public float Cycle => 2f * (TravelSeconds + PauseSeconds);

        /// <summary>時間 t のときの位置（A で止まる → B へ → B で止まる → A へ）。</summary>
        public Vector3 PositionAt(float t)
        {
            float c = Cycle, u = ((t % c) + c) % c;
            float k;
            if (u < PauseSeconds) k = 0;
            else if (u < PauseSeconds + TravelSeconds) k = (u - PauseSeconds) / TravelSeconds;
            else if (u < 2 * PauseSeconds + TravelSeconds) k = 1;
            else k = 1 - (u - 2 * PauseSeconds - TravelSeconds) / TravelSeconds;
            k = k * k * (3 - 2 * k);   // 端でゆっくり
            return Vector3.Lerp(A, B, k);
        }

        void Start()
        {
            body = GetComponent<Rigidbody>();
            SimLoop.Instance?.Register(this);
            started = true;
        }

        bool started;
        void OnEnable() { if (started) SimLoop.Instance?.Register(this); }
        void OnDisable() => SimLoop.Instance?.Unregister(this);

        public void SimStep(in InputFrame input, float dt)
        {
            var now = PositionAt(time + Phase);
            time += dt;
            var next = PositionAt(time + Phase);
            Velocity = (next - now) / dt;
            body.MovePosition(next);
        }

        public static MovingBlock Spawn(Transform parent, Vector3 a, Vector3 b, Vector3 size, float phase, Material mat, ArtSet art)
        {
            var g = new GameObject("MovingBlock");
            g.transform.SetParent(parent, false);
            g.transform.position = a;
            var mb = g.AddComponent<MovingBlock>();
            mb.A = a; mb.B = b; mb.Phase = phase;
            g.transform.position = mb.PositionAt(phase);
            var rb = g.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.None;
            var col = g.AddComponent<BoxCollider>();
            col.size = size;
            col.center = new Vector3(0, -size.y * 0.5f, 0);   // 原点は上の面
            NavBake.Ignore(g);
            var look = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(look.GetComponent<Collider>());
            look.transform.SetParent(g.transform, false);
            look.transform.localPosition = new Vector3(0, -size.y * 0.5f, 0);
            look.transform.localScale = size;
            if (mat != null) look.GetComponent<Renderer>().sharedMaterial = mat;
            return mb;
        }
    }
}
