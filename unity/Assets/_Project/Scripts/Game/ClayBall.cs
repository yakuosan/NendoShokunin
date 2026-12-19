using Nendo.Core;
using UnityEngine;

namespace Nendo.Game
{
    /// <summary>投げた粘土のボール。固定ステップで飛び、当たると崩れて、粘土の半分が粘土だまりになる。</summary>
    public class ClayBall : MonoBehaviour, ISimulated
    {
        Vector3 vel;
        float radius, life;
        int damage, size;
        PlayerClay clay;
        public System.Action<Vector3> OnLanded;   // テスト用：落ちた場所

        public static ClayBall Spawn(Transform parent, Vector3 pos, Vector3 vel, ToolInstance tool, PlayerClay clay)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.Destroy(g.GetComponent<Collider>());
            g.name = "ClayBall";
            g.transform.SetParent(parent, false);
            g.transform.position = pos;
            var b = g.AddComponent<ClayBall>();
            b.vel = vel;
            b.size = tool.size;
            b.radius = 0.15f + 0.05f * tool.size;
            g.transform.localScale = Vector3.one * b.radius * 2f;
            b.damage = ToolRules.Damage(Tune.Data.Tool(tool.type), tool.size);
            b.clay = clay;
            var m = Greybox.Grey(0.5f);
            m.color = new Color(0.65f, 0.47f, 0.35f);
            g.GetComponent<Renderer>().sharedMaterial = m;
            SimLoop.Instance?.Register(b);
            return b;
        }

        void OnDisable() => SimLoop.Instance?.Unregister(this);

        public void SimStep(in InputFrame input, float dt)
        {
            life += dt;
            var pos = transform.position;
            // 放物線をそのまま使う（1ステップずつの近似のずれをなくし、届く距離を設計どおりにする）
            var step = vel * dt + 0.5f * ToolRules.Gravity * dt * dt * Vector3.down;
            vel.y -= ToolRules.Gravity * dt;
            var ps = gameObject.scene.GetPhysicsScene();
            if (ps.SphereCast(pos, radius, step.normalized, out var hit, step.magnitude, ~0, QueryTriggerInteraction.Ignore))
            {
                var h = hit.collider.GetComponentInParent<IHittable>();
                if (h != null && h.Alive) { h.TakeHit(damage, pos); Fx.RaiseHit(hit.point, size); }
                Land(hit.point);
                return;
            }
            transform.position = pos + step;
            if (life > 6f || transform.position.y < -20f) Land(transform.position);
        }

        void Land(Vector3 at)
        {
            OnLanded?.Invoke(at);
            SimLoop.Instance?.Unregister(this);
            int back = clay != null ? clay.Gauge.ReturnOnBreak(size) : 0;
            // 地面の上に粘土だまりを作る
            var ps = gameObject.scene.GetPhysicsScene();
            // 敵（空を飛ぶいろすいなど）の上ではなく、その下の地面に（T-206）
            var from = at + Vector3.up * 2f;
            for (int i = 0; back > 0 && i < 4 && ps.Raycast(from, Vector3.down, out var g, 12f, ~0, QueryTriggerInteraction.Ignore); i++)
            {
                if (g.collider.GetComponentInParent<IHittable>() != null) { from = g.point + Vector3.down * 0.05f; continue; }
                ClayPuddle.Spawn(transform.parent, g.point + Vector3.up * 0.02f, clay, back, true);
                break;
            }
            Destroy(gameObject);
        }
    }
}
