using System;

namespace Nendo.Core
{
    public enum PlayerLife { Ok, Stagger, Tumble, Down }

    /// <summary>
    /// 主人公の体力（R-COMBAT-03, 04、設計 3.1, 3.3）。
    /// 攻撃を受けるとハートが減り、staggerSeconds よろけて、invincibleSeconds は無敵。
    /// ハートが 0 になるか落ちると、べちゃっとつぶれて（DownSeconds）、泉で復活する。復活するとハートは元に戻る。
    /// </summary>
    public sealed class PlayerHealthLogic
    {
        readonly PlayerTuning t;
        public int Hearts { get; private set; }
        public int MaxHearts => t.hearts;
        public PlayerLife Life { get; private set; } = PlayerLife.Ok;
        public float Invincible { get; private set; }
        public float LifeTime { get; private set; }
        public int Downs { get; private set; }
        public const float DownSeconds = 1.5f;   // 設計 3.1：べちゃっとつぶれる 1.5秒
        public const float TumbleSeconds = 1.2f; // 設計 3.1：ぐにゃっと転ぶ 1.2秒
        public int Tumbles { get; private set; }
        const float Eps = 1e-4f;

        /// <summary>このステップで復活する瞬間か（1回だけ true）。</summary>
        public bool RespawnNow { get; private set; }

        /// <summary>続きから遊ぶとき、保存したハートの数にする（1〜最大）。</summary>
        public void SetHearts(int n) => Hearts = Math.Max(1, Math.Min(t.hearts, n));

        public PlayerHealthLogic(PlayerTuning tuning)
        {
            t = tuning;
            Hearts = t.hearts;
        }

        public bool CanAct => Life == PlayerLife.Ok;

        /// <summary>攻撃を受けた。無敵の間やつぶれている間は効かない。効いたら true。</summary>
        public bool Hurt(int damage)
        {
            if (Life == PlayerLife.Down || Invincible > 0 || damage <= 0) return false;
            Hearts = Math.Max(0, Hearts - damage);
            Invincible = t.invincibleSeconds;
            if (Hearts == 0) GoDown();
            else if (Life != PlayerLife.Tumble) { Life = PlayerLife.Stagger; LifeTime = 0; }
            return true;
        }

        /// <summary>
        /// 速さが一度に大きく変わった（高い所から落ちて着地した、強くぶつかった）。
        /// tumbleImpulse 以上なら、ぐにゃっと転ぶ（設計 3.1, 3.3）。転んだら true。
        /// </summary>
        public bool Impact(float velocityChange)
        {
            if (velocityChange < t.tumbleImpulse || Life == PlayerLife.Down || Life == PlayerLife.Tumble) return false;
            Life = PlayerLife.Tumble;
            LifeTime = 0;
            Tumbles++;
            return true;
        }

        /// <summary>崖や川に落ちた（R-COMBAT-04）。</summary>
        public void Fell()
        {
            if (Life != PlayerLife.Down) GoDown();
        }

        public void Step(float dt)
        {
            RespawnNow = false;
            LifeTime += dt;
            if (Invincible > 0) { Invincible -= dt; if (Invincible < Eps) Invincible = 0; }
            if (Life == PlayerLife.Stagger && LifeTime + Eps >= t.staggerSeconds) { Life = PlayerLife.Ok; LifeTime = 0; }
            if (Life == PlayerLife.Tumble && LifeTime + Eps >= TumbleSeconds) { Life = PlayerLife.Ok; LifeTime = 0; }
            if (Life == PlayerLife.Down && LifeTime + Eps >= DownSeconds)
            {
                Life = PlayerLife.Ok;
                LifeTime = 0;
                Hearts = t.hearts;
                Invincible = t.invincibleSeconds; // 復活してすぐやられないように
                RespawnNow = true;
            }
        }

        void GoDown()
        {
            Life = PlayerLife.Down;
            LifeTime = 0;
            Downs++;
        }
    }
}
