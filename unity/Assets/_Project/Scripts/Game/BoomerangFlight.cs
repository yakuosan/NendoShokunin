using System.Collections.Generic;
using Nendo.Core;
using UnityEngine;

namespace Nendo.Game
{
    /// <summary>
    /// 飛んでいるブーメラン（T-205、設計 5.3）。まっすぐ飛び（10／12／14m）、戻ってくる。
    /// 行きと帰りのそれぞれで、通り道の敵みんなに1回ずつ当たる。壁に当たったら、そこから戻る。
    /// 主人公の近くまで戻ったら受け取る（回数が残っていれば、また手に持つ）。長く戻れなければ、その場で粘土に戻る。
    /// 動きは固定ステップで、物理の体は使わない（同じ入力なら同じ結果）。
    /// </summary>
    public class BoomerangFlight : MonoBehaviour, ISimulated
    {
        public ToolInstance Tool { get; private set; }
        public bool Returning { get; private set; }
        public int Hits { get; private set; }
        public float Traveled { get; private set; }

        PlayerToolUse owner;
        Vector3 dir;
        float range, age, spin;
        readonly HashSet<IHittable> hitThisLeg = new HashSet<IHittable>();
        readonly Collider[] buf = new Collider[16];
        Transform look;
        bool done;

        public static BoomerangFlight Spawn(Transform parent, Vector3 pos, Vector3 dir, ToolInstance tool, PlayerToolUse owner)
        {
            var g = new GameObject("Boomerang");
            g.transform.SetParent(parent, false);
            g.transform.position = pos;
            var b = g.AddComponent<BoomerangFlight>();
            b.Tool = tool;
            b.owner = owner;
            dir.y = 0;
            b.dir = dir.normalized;
            b.range = ToolRules.BoomerangRange(Tune.Data.Tool("boomerang"), tool.size);
            var look = new GameObject("Look").transform;
            look.SetParent(g.transform, false);
            b.look = look;
            if (!ToolVisual.Dress(look, "boomerang", tool.size, 1f))
            {
                var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(c.GetComponent<Collider>());
                c.transform.SetParent(look, false);
                c.transform.localScale = new Vector3(0.7f, 0.08f, 0.2f);
            }
            SimLoop.Instance?.Register(b);
            return b;
        }

        void OnDisable() => SimLoop.Instance?.Unregister(this);

        public void SimStep(in InputFrame input, float dt)
        {
            if (done || owner == null) return;
            age += dt;
            var pos = transform.position;
            Vector3 step;
            if (!Returning)
            {
                step = dir * ToolRules.BoomerangSpeed * dt;
                // 壁（敵でない物）に当たったら、そこから戻る
                var phys = gameObject.scene.GetPhysicsScene();
                if (phys.Raycast(pos, dir, out var wall, step.magnitude + 0.3f, ~0, QueryTriggerInteraction.Ignore) &&
                    wall.collider.GetComponentInParent<IHittable>() == null && wall.collider.GetComponentInParent<PlayerMotor>() == null)
                    StartReturn();
                else
                {
                    Traveled += step.magnitude;
                    if (Traveled >= range) StartReturn();
                }
            }
            if (Returning)
            {
                var home = owner.transform.position + Vector3.up * 1.0f;
                var to = home - pos;
                if (to.magnitude <= ToolRules.BoomerangCatchRadius) { Finish(true); return; }
                step = to.normalized * Mathf.Min(to.magnitude, ToolRules.BoomerangReturnSpeed * dt);
            }
            else step = dir * ToolRules.BoomerangSpeed * dt;
            transform.position = pos + step;
            HitAlong();
            if (age >= ToolRules.BoomerangMaxSeconds) Finish(false);
        }

        void StartReturn()
        {
            if (Returning) return;
            Returning = true;
            hitThisLeg.Clear();   // 帰りにも、もう一度当たれる
        }

        void HitAlong()
        {
            var tt = Tune.Data.Tool("boomerang");
            int n = gameObject.scene.GetPhysicsScene().OverlapSphere(transform.position, ToolRules.BoomerangHitRadius, buf, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < n; i++)
            {
                var h = buf[i].GetComponentInParent<IHittable>();
                if (h == null || !h.Alive || hitThisLeg.Contains(h)) continue;
                hitThisLeg.Add(h);
                h.TakeHit(ToolRules.Damage(tt, Tool.size), transform.position - dir);
                Fx.RaiseHit(buf[i].ClosestPoint(transform.position), Tool.size);
                Hits++;
            }
        }

        void Finish(bool caught)
        {
            done = true;
            if (caught) owner.Catch(this);
            else owner.DropAsClay(Tool, transform.position);
            SimLoop.Instance?.Unregister(this);
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        void Update()
        {
            if (look == null) return;
            spin += Time.deltaTime * 900f;
            look.localRotation = Quaternion.Euler(90, spin, 0);   // 寝かせて、くるくる回る（見た目だけ）
        }
    }
}
