namespace Nendo.Core
{
    /// <summary>
    /// 敵ごとのとくちょう（設計 6.2、T-206）。共通の動き（EnemyBrain）に足す決まり。
    /// かたぶつ：正面 120° の攻撃を盾で防ぐ。大きい道具（ダメージ 3、大のハンマーなど）で正面から叩くと盾が割れる（そのあとは防げない）。
    /// どろなげ：泥の玉を投げる（14m）。8m より近いと下がる。
    /// いろすい：空を飛ぶ（地面から 3m。ハンマーは届かず、ボールでしか届かない）。真上で 3秒吸うと、その場所が灰色になり、粘土が 20 減る。
    /// </summary>
    public static class EnemyKinds
    {
        // かたぶつ
        public const float ShieldHalfAngle = 60f;      // 正面 120°
        public const int ShieldBreakDamage = 3;        // 大の道具
        // どろなげ
        public const float RetreatRange = 8f;
        public const float KeepRange = 11f;            // これより遠いと近づく（投げられる距離の内側で止まる）
        public const float MudSpeed = 12f;             // 泥の玉の横の速さ（m/秒）
        // いろすい
        public const float FlyHeight = 3f;
        public const float DrainSeconds = 3f;          // 吸う長さ（その間に離れるか、ボールで落とす）
        public const float DrainReach = 2.5f;          // 吸い終わったとき、これより近いと吸われる（水平）
        public const int DrainClay = 20;

        public enum ShieldResult { Hit, Blocked, Broken }

        /// <summary>かたぶつに当たった。angle は正面から当てた側への角度（0 が真正面）。</summary>
        public static ShieldResult Katabutsu(float angleDeg, int damage, bool shieldBroken)
        {
            if (shieldBroken || angleDeg > ShieldHalfAngle) return ShieldResult.Hit;
            return damage >= ShieldBreakDamage ? ShieldResult.Broken : ShieldResult.Blocked;
        }

        /// <summary>どろなげの動き：1 近づく、−1 下がる、0 その場。</summary>
        public static int DoronageMove(float dist) => dist < RetreatRange ? -1 : dist > KeepRange ? 1 : 0;

        /// <summary>攻撃そのものの長さ（いろすいは吸う 3秒。ほかは共通）。</summary>
        public static float AttackSeconds(string kind) => kind == "irosui" ? DrainSeconds : EnemyBrain.AttackSeconds;

        public static bool Flies(string kind) => kind == "irosui";
    }
}
