using System.Collections.Generic;
using Nendo.Core;
using UnityEngine;

namespace Nendo.Game
{
    /// <summary>
    /// 持っている道具を使う（T-011、R-CLAY-03, 07）。「使う」を押した瞬間に1回。
    /// ハンマー：振る（振る時間の半分で当たる）。ボール：投げる。
    /// 使える回数がなくなると崩れて、使った粘土の半分が足もとの粘土だまりになる。
    /// </summary>
    public class PlayerToolUse : MonoBehaviour, ISimulated
    {
        public float SwingProgress { get; private set; } = -1f;  // 見た目用。振っていないときは -1
        public string SwingingType { get; private set; }
        public int Swings { get; private set; }
        public int Throws { get; private set; }
        public int Places { get; private set; }
        public int PlaceFails { get; private set; }
        public int Pushes { get; private set; }
        public PlacedTool LastPlaced { get; private set; }
        public float LastSwingSeconds { get; private set; }

        PlayerKnead knead;
        PlayerMotor motor;
        PlayerClay clay;
        PlayerAim aim;
        int prevButtons;
        float busy, swingTime, hitAt;
        bool hitDone;
        ToolInstance swinging;
        Vector3 swingDir;

        void Start()
        {
            knead = GetComponent<PlayerKnead>();
            motor = GetComponent<PlayerMotor>();
            clay = GetComponent<PlayerClay>();
            aim = GetComponent<PlayerAim>();
            SimLoop.Instance?.Register(this);
        }

        void OnDisable() => SimLoop.Instance?.Unregister(this);

        public void SimStep(in InputFrame input, float dt)
        {
            bool pressed = input.Has(Buttons.Use) && (prevButtons & (int)Buttons.Use) == 0;
            prevButtons = input.buttons;

            if (busy > 0)
            {
                busy -= dt;
                if (swinging != null)
                {
                    float elapsed = swingTime - busy;
                    SwingProgress = Mathf.Clamp01(elapsed / swingTime);
                    if (!hitDone && elapsed >= hitAt) { hitDone = true; SwingHit(); }
                }
                if (busy <= 0) { swinging = null; SwingProgress = -1f; }
                return;
            }

            var tool = knead != null ? knead.Held : null;
            if (!pressed || tool == null || (knead.Logic != null && knead.Logic.Active)) return;
            var hp = GetComponent<PlayerHealth>();
            if (hp != null && !hp.CanAct) return;
            var tt = Tune.Data.Tool(tool.type);
            var target = aim != null ? aim.Evaluate(input.camYaw) : null;
            if (tt.use == "place")
            {
                // 板：前の近くに敵がいれば、押して吹き飛ばす（設計 5.2）。いなければ置く
                if (tool.type == "board" && target is IHittable h && h.Alive &&
                    (target.AimPoint - transform.position).sqrMagnitude < 2.2f * 2.2f)
                {
                    motor.Face(Aim(input, target));
                    h.TakeHit(0, transform.position);
                    Fx.RaiseHit(target.AimPoint, tool.size);
                    busy = 0.35f; // SPEC-QUESTION: Q019 押したあとの待ち（仮の値）
                    Pushes++;
                    return;
                }
                // 置く向きは画面の中心（カメラの向き）。狙いの相手には合わせない
                var pdir = Quaternion.Euler(0, input.camYaw, 0) * Vector3.forward;
                motor.Face(pdir);
                var placed = PlacedTool.TryPlace(transform.parent, transform, tool, pdir);
                if (placed == null) { PlaceFails++; return; }
                LastPlaced = placed;
                Places++;
                busy = 0.3f;
                knead.ClearHeld();
                Fx.Made?.Invoke(placed.transform.position);
                return;
            }
            var dir = Aim(input, target);
            motor.Face(dir);
            if (tt.use == "swing")
            {
                swinging = tool;
                SwingingType = tool.type;
                swingTime = ToolRules.SwingSeconds(tt, tool.size);
                LastSwingSeconds = swingTime;
                hitAt = ToolRules.SwingHitAt(tt, tool.size);
                busy = swingTime;
                hitDone = false;
                swingDir = dir;
                SwingProgress = 0;
                Swings++;
            }
            else if (tt.use == "throw")
            {
                var start = transform.position + Vector3.up * 1.1f + dir * 0.75f;
                float speed = ToolRules.ThrowSpeed(tt, tool.size);
                float angle = ToolRules.ThrowAngleDeg;
                if (target != null)
                {
                    // 狙った相手に届く角度で投げる（R-INPUT-01）
                    var to = target.AimPoint - start;
                    angle = AutoAimRules.ThrowAngleFor(speed, new Vector2(to.x, to.z).magnitude, ToolRules.Gravity);
                }
                var up = Quaternion.AngleAxis(-angle, Vector3.Cross(Vector3.up, dir).normalized);
                var vel = up * dir * speed;
                ClayBall.Spawn(transform.parent, start, vel, tool, clay);
                busy = 0.3f; // SPEC-QUESTION: Q009 投げたあとの待ち（仕様にない。仮の値）
                Throws++;
                ToolRules.UseOnce(tool);
                knead.ClearHeld();
            }
        }

        /// <summary>狙う向き。相手がいればその方へ、いなければ画面の中心（カメラの向き）へ（R-INPUT-02）。</summary>
        Vector3 Aim(in InputFrame input, ITargetable target)
        {
            if (target != null)
            {
                var a = target.AimPoint - transform.position;
                a.y = 0;
                if (a.sqrMagnitude > 0.0001f) return a.normalized;
            }
            return Quaternion.Euler(0, input.camYaw, 0) * Vector3.forward;
        }

        void SwingHit()
        {
            var tool = swinging;
            var tt = Tune.Data.Tool(tool.type);
            var center = transform.position + Vector3.up * 0.9f + swingDir * ToolRules.SwingReach(tool.size);
            var hits = new Collider[16];
            int n = gameObject.scene.GetPhysicsScene().OverlapSphere(center, ToolRules.SwingRadius(tool.size), hits, ~0, QueryTriggerInteraction.Collide);
            var done = new HashSet<IHittable>();
            for (int i = 0; i < n; i++)
            {
                var h = hits[i].GetComponentInParent<IHittable>();
                if (h == null || !h.Alive || done.Contains(h)) continue;
                done.Add(h);
                h.TakeHit(ToolRules.Damage(tt, tool.size), transform.position);
                Fx.RaiseHit(hits[i].ClosestPoint(center), tool.size);
            }
            if (ToolRules.UseOnce(tool)) Break(tool);
        }

        void Break(ToolInstance tool)
        {
            knead.ClearHeld();
            int back = clay.Gauge.ReturnOnBreak(tool.size);
            if (back > 0) ClayPuddle.Spawn(transform.parent, transform.position + swingDir * 0.6f + Vector3.up * 0.02f, clay, back, true);
        }
    }
}
