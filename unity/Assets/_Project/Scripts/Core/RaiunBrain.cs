namespace Nendo.Core
{
    public enum RaiunState { Idle, Drift, Aim, Strike, Tired, Hurt, Dying, Dead }

    /// <summary>
    /// 泉の番人「雷雲」（地方4、T-203、設計 6.4）の決まり。
    /// 主人公に気づくと：空を回る（Drift）→ 主人公のいる所に印を出す（Aim）→ 雷を落とす（Strike）…を StrikesPerCycle 回くり返し、
    /// そのあと疲れて、少し下りてくる（Tired、TiredSeconds）。下りてきても地面からのボールは届かない高さ。
    /// 勝ち方：上昇気流にかさで乗って雲の塔に上がり、疲れている間に、中心へボールを当てる。5回で倒れる。
    /// 当たると痛がる（Hurt）。休みの時間が残っていれば、また疲れた状態に戻る（1回の休みで何回か当てられる）。
    /// </summary>
    public sealed class RaiunBrain
    {
        // SPEC-QUESTION: Q033 雷雲の時間・回数は仕様にない。仮の値
        public const float NoticeRange = 18f;
        public const float DriftSeconds = 2.2f;
        public const float AimSeconds = 1.3f;
        public const float StrikeSeconds = 0.5f;
        public const int StrikesPerCycle = 3;
        public const float TiredSeconds = 7.0f;
        public const float HurtSeconds = 0.7f;
        public const float DyingSeconds = 2.0f;
        public const int CoreHitsToWin = 5;
        public const int ClayDrop = 30;
        const float Eps = 1e-4f;

        public RaiunState State { get; private set; } = RaiunState.Idle;
        public float StateTime { get; private set; }
        public int CoreHits { get; private set; }
        public int Strikes { get; private set; }
        public int Rests { get; private set; }
        /// <summary>休み（疲れて下りている時間）の残り。痛がっている間は減らない。</summary>
        public float RestLeft { get; private set; }
        int strikesThisCycle;
        public bool Alive => State != RaiunState.Dying && State != RaiunState.Dead;
        public bool Vulnerable => State == RaiunState.Tired;
        /// <summary>下りている（疲れている・痛がっている）。</summary>
        public bool Low => State == RaiunState.Tired || State == RaiunState.Hurt;
        /// <summary>このステップで印を出した（主人公の今いる所をねらう）。</summary>
        public bool AimNow { get; private set; }
        /// <summary>このステップで雷が落ちた。</summary>
        public bool StrikeNow { get; private set; }
        public bool DiedNow { get; private set; }

        public void Step(float dt, float distToPlayer)
        {
            AimNow = StrikeNow = DiedNow = false;
            StateTime += dt;
            switch (State)
            {
                case RaiunState.Idle:
                    if (distToPlayer <= NoticeRange) Go(RaiunState.Drift);
                    break;
                case RaiunState.Drift:
                    if (distToPlayer > NoticeRange * 1.6f) { Go(RaiunState.Idle); strikesThisCycle = 0; break; }
                    if (StateTime + Eps >= DriftSeconds) { Go(RaiunState.Aim); AimNow = true; }
                    break;
                case RaiunState.Aim:
                    if (StateTime + Eps >= AimSeconds) { Go(RaiunState.Strike); StrikeNow = true; Strikes++; strikesThisCycle++; }
                    break;
                case RaiunState.Strike:
                    if (StateTime + Eps >= StrikeSeconds)
                    {
                        if (strikesThisCycle >= StrikesPerCycle) { strikesThisCycle = 0; RestLeft = TiredSeconds; Rests++; Go(RaiunState.Tired); }
                        else Go(RaiunState.Drift);
                    }
                    break;
                case RaiunState.Tired:
                    RestLeft -= dt;
                    if (RestLeft <= Eps) { RestLeft = 0; Go(RaiunState.Drift); }
                    break;
                case RaiunState.Hurt:
                    if (StateTime + Eps >= HurtSeconds) Go(RestLeft > Eps ? RaiunState.Tired : RaiunState.Drift);
                    break;
                case RaiunState.Dying:
                    if (StateTime + Eps >= DyingSeconds) { Go(RaiunState.Dead); DiedNow = true; }
                    break;
            }
        }

        /// <summary>中心にボールが当たった。疲れている時だけ数える。数えたら true。</summary>
        public bool CoreHit()
        {
            if (State != RaiunState.Tired) return false;
            CoreHits++;
            Go(CoreHits >= CoreHitsToWin ? RaiunState.Dying : RaiunState.Hurt);
            return true;
        }

        void Go(RaiunState s) { State = s; StateTime = 0; }
    }
}
