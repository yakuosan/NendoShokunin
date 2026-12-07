using Nendo.Core;
using UnityEngine;

namespace Nendo.Game
{
    /// <summary>
    /// 主人公の体（カプセル1つ、設計 3.2）。固定ステップで動く。
    /// 動きの数値は tuning.json の player から読む（設計 3.3）。
    /// </summary>
    [RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
    public class PlayerMotor : MonoBehaviour, ISimulated
    {
        public bool Grounded { get; private set; }
        public Vector3 Facing { get; private set; } = Vector3.forward;
        public float SpeedScale = 1f;            // こねる中は遅くなる（PlayerController が決める）

        Rigidbody body;
        PlayerTuning t;
        PlayerHealth health;
        int prevButtons;
        const float Accel = 30f;                 // SPEC-QUESTION: Q001 加速の強さ（仕様にない。仮の値）
        const float TurnDegPerSec = 720f;        // SPEC-QUESTION: Q001 向きを変える速さ（仕様にない。仮の値）

        void Awake()
        {
            t = Tune.Data.player;
            body = GetComponent<Rigidbody>();
            body.interpolation = RigidbodyInterpolation.None;
            body.constraints = RigidbodyConstraints.FreezeRotation;
            body.mass = 1f;
            var cap = GetComponent<CapsuleCollider>();
            cap.height = t.capsuleHeight;
            cap.radius = t.capsuleRadius;
            cap.center = new Vector3(0, t.capsuleHeight * 0.5f, 0);
            // 体は摩擦なし（T-106）：壁や段に押しつけたままでも、ジャンプで上がれるように。止まるのは速さの計算で行う
            cap.sharedMaterial = NoFriction ??= new PhysicMaterial("PlayerNoFriction")
            {
                dynamicFriction = 0, staticFriction = 0,
                frictionCombine = PhysicMaterialCombine.Minimum, bounceCombine = PhysicMaterialCombine.Minimum,
            };
        }

        static PhysicMaterial NoFriction;

        void OnEnable() { if (SimLoop.Instance) SimLoop.Instance.Register(this); }
        void Start()
        {
            health = GetComponent<PlayerHealth>();
            if (SimLoop.Instance) SimLoop.Instance.Register(this);
        }
        void OnDisable() { if (SimLoop.Instance) SimLoop.Instance.Unregister(this); }

        Vector3 lastSetVelocity;
        public float LastImpact { get; private set; }

        public void SimStep(in InputFrame input, float dt)
        {
            // 前のステップで決めた速さから、物理でどれだけ変わったか（着地やぶつかり）。重力の分は引く
            var dv = body.velocity - (lastSetVelocity + Physics.gravity * dt);
            LastImpact = dv.magnitude;
            if (health != null) health.ReportImpact(LastImpact);
            bool wasGrounded = Grounded;
            float fallSpeed = -body.velocity.y;
            Grounded = CheckGround();
            if (Grounded && !wasGrounded && fallSpeed > 2f) Fx.Land?.Invoke(transform.position, fallSpeed);
            // カメラの向きに合わせて、入力を世界の向きに直す
            var yaw = Quaternion.Euler(0, input.camYaw, 0);
            bool canAct = health == null || health.CanAct;  // よろけ・つぶれている間は動けない
            var move = canAct ? yaw * new Vector3(input.moveX, 0, input.moveY) : Vector3.zero;
            if (move.sqrMagnitude > 1f) move.Normalize();
            var target = move * (t.walkSpeed * SpeedScale);
            var v = body.velocity;
            var horiz = new Vector3(v.x, 0, v.z);
            // 吹き飛びは空中では少し残す。地面では、体の摩擦がない分、ここで止める
            float accel = canAct ? Accel : Grounded ? Accel : Accel * 0.25f;
            horiz = Vector3.MoveTowards(horiz, target, accel * dt);
            v.x = horiz.x;
            v.z = horiz.z;

            bool jumpPressed = (input.buttons & (int)Buttons.Jump) != 0 && (prevButtons & (int)Buttons.Jump) == 0;
            if (jumpPressed && Grounded && canAct)
            {
                v.y = Mathf.Sqrt(2f * -Physics.gravity.y * t.jumpHeight);
                Grounded = false;
            }
            body.velocity = v;
            lastSetVelocity = v;

            if (move.sqrMagnitude > 0.01f)
            {
                var want = Quaternion.LookRotation(move.normalized, Vector3.up);
                var now = Quaternion.LookRotation(Facing, Vector3.up);
                Facing = Quaternion.RotateTowards(now, want, TurnDegPerSec * dt) * Vector3.forward;
                body.MoveRotation(Quaternion.LookRotation(Facing, Vector3.up));
            }
            prevButtons = input.buttons;
        }

        /// <summary>すぐにその向きを向く（道具を使うとき）。</summary>
        public void Face(Vector3 dir)
        {
            dir.y = 0;
            if (dir.sqrMagnitude < 0.0001f) return;
            Facing = dir.normalized;
            body.MoveRotation(Quaternion.LookRotation(Facing, Vector3.up));
            body.rotation = Quaternion.LookRotation(Facing, Vector3.up);
        }

        bool CheckGround()
        {
            var origin = body.position + Vector3.up * (t.capsuleRadius + 0.05f);
            return gameObject.scene.GetPhysicsScene().SphereCast(origin, t.capsuleRadius * 0.9f, Vector3.down, out _, 0.15f,
                ~0, QueryTriggerInteraction.Ignore);
        }
    }
}
