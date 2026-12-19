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
        public int Blocks { get; private set; }
        public int Shoves { get; private set; }
        public bool UmbrellaOpen { get; private set; }
        public BoomerangFlight Flying { get; private set; }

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
            if (UpdateUmbrella(pressed, dt)) return;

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
            if (tt.use == "hold") { Shove(input, target, tool); return; }   // 盾：前の敵を押し返す
            if (tt.use == "open") return;                                   // かさ：開くのは空中だけ（UpdateUmbrella）
            var dir = Aim(input, target);
            motor.Face(dir);
            if (tool.type == "boomerang")
            {
                // ブーメラン：投げると戻ってくる。投げるたびに1回使う。戻ったら、また手に持つ
                ToolRules.UseOnce(tool);
                Flying = BoomerangFlight.Spawn(transform.parent, transform.position + Vector3.up * 1.0f + dir * 0.6f, dir, tool, this);
                knead.ClearHeld();
                busy = 0.3f;
                Throws++;
                return;
            }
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
                    angle = AutoAimRules.ThrowAngleTo(speed, new Vector2(to.x, to.z).magnitude, to.y, ToolRules.Gravity);   // 高さの差も入れる（T-201）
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

        // ------------------------------------------------------------ 盾（T-205）
        /// <summary>攻撃を受けたとき：盾を持っていて、前から来た攻撃なら防ぐ（防げる回数を1つ使う。なくなると崩れる）。</summary>
        public bool TryBlock(Vector3 from)
        {
            var tool = knead != null ? knead.Held : null;
            if (tool == null || tool.type != "shield" || (knead.Logic != null && knead.Logic.Active)) return false;
            var to = from - transform.position; to.y = 0;
            if (to.sqrMagnitude < 0.0001f) return false;
            var facing = motor != null ? motor.Facing : transform.forward;
            float ang = Vector3.Angle(new Vector3(facing.x, 0, facing.z), to);
            if (!ToolRules.ShieldCovers(Tune.Data.Tool("shield"), tool.size, ang)) return false;
            Blocks++;
            Fx.RaiseHit(transform.position + Vector3.up * 0.9f + to.normalized * 0.5f, tool.size);
            if (ToolRules.UseOnce(tool)) { swingDir = to.normalized; Break(tool); }
            return true;
        }

        void Shove(in InputFrame input, ITargetable target, ToolInstance tool)
        {
            var dir = Aim(input, target);
            motor.Face(dir);
            busy = ToolRules.ShoveBusy;
            Shoves++;
            var hits = new Collider[16];
            var center = transform.position + Vector3.up * 0.9f + dir * (ToolRules.ShoveReach * 0.5f);
            int n = gameObject.scene.GetPhysicsScene().OverlapSphere(center, ToolRules.ShoveReach * 0.6f, hits, ~0, QueryTriggerInteraction.Collide);
            var done = new HashSet<IHittable>();
            for (int i = 0; i < n; i++)
            {
                var h = hits[i].GetComponentInParent<IHittable>();
                if (h == null || !h.Alive || done.Contains(h) || h is BreakableFence) continue;   // 柵は押しても壊れない
                var to = ((Component)h).transform.position - transform.position; to.y = 0;
                if (to.magnitude > ToolRules.ShoveReach || Vector3.Angle(dir, to) > ToolRules.ShoveHalfAngle) continue;
                done.Add(h);
                h.TakeHit(0, transform.position);   // 押し返す（ダメージは 0。崖のそばなら落とせる）
                if (h is Enemy e) e.Knock(transform.position, ToolRules.ShoveSpeed);
                Fx.RaiseHit(hits[i].ClosestPoint(center), tool.size);
            }
        }

        // ------------------------------------------------------------ かさ（T-205）
        /// <summary>空中で「使う」と開く。開いている間はゆっくり落ち、着地すると閉じる。開いた時間がたまると崩れる。</summary>
        bool UpdateUmbrella(bool pressed, float dt)
        {
            var tool = knead != null ? knead.Held : null;
            bool holding = tool != null && tool.type == "umbrella";
            if (!holding || motor == null || motor.Grounded || motor.Climbing)
            {
                if (UmbrellaOpen) Close();
                return false;
            }
            var tt = Tune.Data.Tool("umbrella");
            if (pressed && busy <= 0)
            {
                if (UmbrellaOpen) Close();
                else { UmbrellaOpen = true; busy = 0.15f; }
                return true;
            }
            if (!UmbrellaOpen) return false;
            motor.MaxFallSpeed = ToolRules.UmbrellaFallSpeed(tt, tool.size);
            motor.Lift = WindColumn.LiftAt(transform.position);   // 上昇気流に乗る（T-203）
            tool.worn += dt;
            if (ToolRules.UmbrellaWornOut(tt, tool)) { Close(); swingDir = motor.Facing; Break(tool); }
            return false;
        }

        void Close()
        {
            UmbrellaOpen = false;
            if (motor != null) { motor.MaxFallSpeed = float.PositiveInfinity; motor.Lift = 0f; }
        }

        // ------------------------------------------------------------ ブーメラン（T-205）
        /// <summary>ブーメランが戻ってきた。回数が残っていて、ほかの道具を持っていなければ、また持つ。</summary>
        public void Catch(BoomerangFlight b)
        {
            if (Flying == b) Flying = null;
            var tool = b.Tool;
            if (tool.usesLeft > 0 && knead.Held == null) { knead.Equip(tool); return; }
            DropAsClay(tool, b.transform.position);
        }

        /// <summary>道具が崩れて、使った粘土の半分がその場の粘土だまりになる。</summary>
        public void DropAsClay(ToolInstance tool, Vector3 at)
        {
            int back = clay.Gauge.ReturnOnBreak(tool.size);
            if (back > 0)
            {
                at.y = transform.position.y + 0.02f;
                ClayPuddle.Spawn(transform.parent, at, clay, back, true);
            }
        }

        void Break(ToolInstance tool)
        {
            knead.ClearHeld();
            int back = clay.Gauge.ReturnOnBreak(tool.size);
            if (back > 0) ClayPuddle.Spawn(transform.parent, transform.position + swingDir * 0.6f + Vector3.up * 0.02f, clay, back, true);
        }
    }
}
