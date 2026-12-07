using UnityEngine;

namespace Nendo.Game
{
    /// <summary>
    /// ふにゃふにゃ感（T-103、R-ART-03、設計 3.2）：腕と頭と胸に「ばね」を付け、体の動きから少し遅れて揺らす。
    /// 動き（Animator）が決めた向きに、あとから少しだけ回転を足す。見た目だけで、ゲームの結果には関わらない。
    /// </summary>
    public class SquishyBones : MonoBehaviour
    {
        class Spring
        {
            public Transform Bone;
            public float Gain, Stiffness, Damping;
            public Vector3 X, V;   // 回転の量（世界の軸。度）とその速さ
        }

        // 骨ごとのばね（強さはすべて見た目の調整。SPEC-QUESTION: Q015 仕様にない。仮の値）
        static readonly (string bone, float gain, float k, float c)[] Setup =
        {
            ("Chest", 1.2f, 90f, 9f),
            ("Head", 2.6f, 70f, 6f),
            ("UpperArm.L", 3.4f, 55f, 5f),
            ("UpperArm.R", 3.4f, 55f, 5f),
            ("LowerArm.L", 2.4f, 60f, 5f),
            ("LowerArm.R", 2.4f, 60f, 5f),
        };

        Spring[] springs;
        Rigidbody body;
        Vector3 lastVel, accel;
        Transform owner;

        public void Init(Transform playerRoot)
        {
            owner = playerRoot;
            body = playerRoot.GetComponent<Rigidbody>();
            var list = new System.Collections.Generic.List<Spring>();
            foreach (var s in Setup)
            {
                var b = Find(transform, s.bone);
                if (b != null) list.Add(new Spring { Bone = b, Gain = s.gain, Stiffness = s.k, Damping = s.c });
            }
            springs = list.ToArray();
            Fx.Land += OnLand;
            Fx.Hurt += OnHurt;
            Fx.Hit += OnHit;
            Fx.Tumble += OnTumble;
        }

        void OnDestroy()
        {
            Fx.Land -= OnLand;
            Fx.Hurt -= OnHurt;
            Fx.Hit -= OnHit;
            Fx.Tumble -= OnTumble;
        }

        bool Mine(Vector3 p) => owner != null && (p - owner.position).sqrMagnitude < 0.25f;
        void OnLand(Vector3 p, float speed) { if (Mine(p)) Kick(Vector3.down * speed * 3f, 1f); }
        void OnHurt(Vector3 p) { if (Mine(p)) Kick(-owner.forward * 40f + Vector3.up * 20f, 1f); }
        void OnTumble(Vector3 p) { if (Mine(p)) Kick(owner.forward * 70f, 1.5f); }
        void OnHit(Vector3 p, float k)
        {
            if (owner != null && (p - owner.position).sqrMagnitude < 9f) Kick(owner.forward * 25f * k, 0.6f);
        }

        /// <summary>ばねを一度にはじく（a は「体が受けた加速」の向きと強さ）。</summary>
        void Kick(Vector3 a, float scale)
        {
            if (springs == null) return;
            var axis = Vector3.Cross(Vector3.up, a);
            foreach (var s in springs) s.V += -axis * s.Gain * scale;
        }

        void LateUpdate()
        {
            if (springs == null || body == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0) return;
            var loop = SimLoop.Instance;
            float timeK = loop == null ? 1f : loop.InHitStop ? 0f : loop.TimeScale;
            var vel = body.velocity;
            var rawAccel = (vel - lastVel) / dt;
            lastVel = vel;
            accel = Vector3.Lerp(accel, rawAccel, 1f - Mathf.Exp(-20f * dt));
            // 体が前に加速すると、腕と頭は後ろに遅れる（加速と反対に傾く）
            var tiltAxis = -Vector3.Cross(Vector3.up, new Vector3(accel.x, accel.y * 0.5f, accel.z));
            float sdt = dt * Mathf.Max(0.25f, timeK);
            foreach (var s in springs)
            {
                var target = Vector3.ClampMagnitude(tiltAxis * s.Gain, 35f);
                var force = (target - s.X) * s.Stiffness - s.V * s.Damping;
                s.V += force * sdt;
                s.X += s.V * sdt;
                s.X = Vector3.ClampMagnitude(s.X, 50f);
                float ang = s.X.magnitude;
                if (ang > 0.01f) s.Bone.rotation = Quaternion.AngleAxis(ang, s.X / ang) * s.Bone.rotation;
            }
        }

        static Transform Find(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                var f = Find(c, name);
                if (f != null) return f;
            }
            return null;
        }
    }
}
