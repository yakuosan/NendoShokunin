namespace Nendo.Core
{
    public enum WataameState { Idle, Stand, Windup, Gape, Hurt, Dying, Dead }

    /// <summary>
    /// 泉の番人「綿あめ巨人」（地方2、設計 6.4）の決まり。
    /// 主人公に気づくと：立つ → ため（腕を上げる）→ 綿あめを投げる …を ThrowsPerCycle 回くり返し、
    /// そのあと口を大きく開けて息をつく（Gape、GapeSeconds）。
    /// 勝ち方：口が開いている間に、ボールを口に当てる（1回当たると口を閉じて痛がり、また投げ始める）。3回で倒れる。
    /// 綿あめは、当たると少しの間だけ動きが遅くなる（ハートは減らない）。盾で防げる。
    /// 盾がなくても（地方3 の型）、よけて口が開くのを待てば勝てる（R-WORLD-01：地方2〜4 は好きな順番）。
    /// </summary>
    public sealed class WataameBrain
    {
        // SPEC-QUESTION: Q028 綿あめ巨人の時間・投げる回数・遅くなる長さは仕様にない。仮の値
        public const float NoticeRange = 24f;
        public const float StandSeconds = 1.2f;
        public const float WindupSeconds = 0.7f;
        public const int ThrowsPerCycle = 3;
        public const float GapeSeconds = 3.5f;
        public const float HurtSeconds = 1.0f;
        public const float DyingSeconds = 1.5f;
        public const int MouthHitsToWin = 3;
        public const float SlowSeconds = 2.5f;     // 綿あめが当たったとき
        public const float SlowFactor = 0.45f;     // 歩く速さが 45%
        public const int ClayDrop = 30;
        const float Eps = 1e-4f;

        public WataameState State { get; private set; } = WataameState.Idle;
        public float StateTime { get; private set; }
        public int MouthHits { get; private set; }
        public int Throws { get; private set; }
        int throwsThisCycle;
        public bool Alive => State != WataameState.Dying && State != WataameState.Dead;
        public bool MouthOpen => State == WataameState.Gape;
        /// <summary>このステップで綿あめを投げた。</summary>
        public bool ThrowNow { get; private set; }
        public bool DiedNow { get; private set; }

        public void Step(float dt, float distToPlayer)
        {
            ThrowNow = false;
            DiedNow = false;
            StateTime += dt;
            switch (State)
            {
                case WataameState.Idle:
                    if (distToPlayer <= NoticeRange) Go(WataameState.Stand);
                    break;
                case WataameState.Stand:
                    if (distToPlayer > NoticeRange * 1.4f) { Go(WataameState.Idle); throwsThisCycle = 0; break; }
                    if (StateTime + Eps >= StandSeconds) Go(WataameState.Windup);
                    break;
                case WataameState.Windup:
                    if (StateTime + Eps >= WindupSeconds)
                    {
                        ThrowNow = true;
                        Throws++;
                        throwsThisCycle++;
                        Go(throwsThisCycle >= ThrowsPerCycle ? WataameState.Gape : WataameState.Stand);
                    }
                    break;
                case WataameState.Gape:
                    if (StateTime + Eps >= GapeSeconds) { throwsThisCycle = 0; Go(WataameState.Stand); }
                    break;
                case WataameState.Hurt:
                    if (StateTime + Eps >= HurtSeconds) { throwsThisCycle = 0; Go(WataameState.Stand); }
                    break;
                case WataameState.Dying:
                    if (StateTime + Eps >= DyingSeconds) { Go(WataameState.Dead); DiedNow = true; }
                    break;
            }
        }

        /// <summary>口にボールが当たった。口が開いている時だけ数える。数えたら true。</summary>
        public bool MouthHit()
        {
            if (State != WataameState.Gape) return false;
            MouthHits++;
            Go(MouthHits >= MouthHitsToWin ? WataameState.Dying : WataameState.Hurt);
            return true;
        }

        void Go(WataameState s) { State = s; StateTime = 0; }
    }
}
