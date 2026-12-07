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
        public System.Func<Vector3> AimDirection;  // T-012 の自動の狙い。null ならカメラの向き

        PlayerKnead knead;
        PlayerMotor motor;
        PlayerClay clay;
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
            var tt = Tune.Data.Tool(tool.type);
            var aim = Aim(input);
            motor.Face(aim);
            if (tt.use == "swing")
            {
                swinging = tool;
                SwingingType = tool.type;
                swingTime = ToolRules.SwingSeconds(tt, tool.size);
                hitAt = ToolRules.SwingHitAt(tt, tool.size);
                busy = swingTime;
                hitDone = false;
                swingDir = aim;
                SwingProgress = 0;
                Swings++;
            }
            else if (tt.use == "throw")
            {
                var start = transform.position + Vector3.up * 1.1f + aim * 0.75f;
                var up = Quaternion.AngleAxis(-ToolRules.ThrowAngleDeg, Vector3.Cross(Vector3.up, aim).normalized);
                var vel = up * aim * ToolRules.ThrowSpeed(tt, tool.size);
                ClayBall.Spawn(transform.parent, start, vel, tool, clay);
                busy = 0.3f; // SPEC-QUESTION: Q009 投げたあとの待ち（仕様にない。仮の値）
                Throws++;
                ToolRules.UseOnce(tool);
                knead.ClearHeld();
            }
        }

        Vector3 Aim(in InputFrame input)
        {
            if (AimDirection != null)
            {
                var a = AimDirection();
                if (a.sqrMagnitude > 0.01f) { a.y = 0; return a.normalized; }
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
