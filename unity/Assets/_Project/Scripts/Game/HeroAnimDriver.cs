using UnityEngine;

namespace Nendo.Game
{
    /// <summary>
    /// 主人公の動き（Animator）を、ゲームの状態に合わせて切りかえる（T-102）。見た目だけ。
    /// 走る速さ、こねる、振る（振る時間に合わせて速さを変える）、投げる、攻撃を受けた。
    /// ゆっくりの間とヒットストップの間は、動きも同じだけ遅く・止まる。
    /// </summary>
    public class HeroAnimDriver : MonoBehaviour
    {
        Animator anim;
        Rigidbody body;
        PlayerKnead knead;
        PlayerToolUse use;
        int lastSwings, lastThrows;
        float speedSmoothed;
        const float SwingClipSeconds = 0.71f;   // Blender の Swing クリップの長さ（hero_rig.py の CLIPS）

        static readonly int Speed = Animator.StringToHash("Speed");
        static readonly int KneadP = Animator.StringToHash("Knead");
        static readonly int SwingP = Animator.StringToHash("Swing");
        static readonly int ThrowP = Animator.StringToHash("Throw");
        static readonly int HurtP = Animator.StringToHash("Hurt");
        static readonly int ActionSpeed = Animator.StringToHash("ActionSpeed");

        void Start()
        {
            anim = GetComponentInChildren<Animator>();
            body = GetComponent<Rigidbody>();
            knead = GetComponent<PlayerKnead>();
            use = GetComponent<PlayerToolUse>();
            if (anim)
            {
                anim.SetFloat(ActionSpeed, 1f);
                anim.gameObject.AddComponent<SquishyBones>().Init(transform);   // T-103：腕と頭のばね
            }
        }

        void OnEnable() => Fx.Hurt += OnHurt;
        void OnDisable() => Fx.Hurt -= OnHurt;

        void OnHurt(Vector3 p)
        {
            if (anim && (p - transform.position).sqrMagnitude < 0.25f) anim.SetTrigger(HurtP);
        }

        void Update()
        {
            if (anim == null) return;
            var loop = SimLoop.Instance;
            anim.speed = loop == null ? 1f : loop.InHitStop ? 0f : loop.TimeScale;
            var v = body.velocity;
            float target = new Vector2(v.x, v.z).magnitude / Mathf.Max(0.1f, Tune.Data.player.walkSpeed);
            speedSmoothed = Mathf.MoveTowards(speedSmoothed, Mathf.Clamp01(target), Time.deltaTime * 6f);
            anim.SetFloat(Speed, speedSmoothed);
            anim.SetBool(KneadP, knead != null && knead.Logic != null && knead.Logic.Active);
            if (use != null)
            {
                if (use.Swings != lastSwings)
                {
                    lastSwings = use.Swings;
                    float swingTime = Mathf.Max(0.1f, use.LastSwingSeconds);
                    anim.SetFloat(ActionSpeed, SwingClipSeconds / swingTime);
                    anim.SetTrigger(SwingP);
                }
                if (use.Throws != lastThrows)
                {
                    lastThrows = use.Throws;
                    anim.SetFloat(ActionSpeed, 1.6f);
                    anim.SetTrigger(ThrowP);
                }
            }
        }
    }
}
