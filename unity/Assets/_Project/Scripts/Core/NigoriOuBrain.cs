namespace Nendo.Core
{
    public enum NigoriOuState { Idle, Guard, Stunned, Retreat, Windup, Rest, Pant, Rise, Drift, Aim, Drop, Tired, Hurt, Dying, Dead }

    /// <summary>
    /// 最後のボス「にごり王」（地方5 火山、T-204、設計 6.4）の決まり。3段階：
    /// ① にごり兵を呼ぶ（Guard）。呼んだ兵をみんな倒すと、王が倒れこむ（Stunned）。その間にハンマーで2回。時間切れなら、また呼ぶ。
    /// ② 泥の堀に囲まれた島へ下がり（Retreat）、泥の波を出す（Windup → 波 → Rest）。WavesPerPant 回出すと息切れ（Pant）。
    ///    その間にハンマーで2回（堀は板の橋で渡る）。
    /// ③ 空へ逃げる（Rise）。空を回り（Drift）、印を出して（Aim）泥のかたまりを落とす（Drop）を3回、そのあと疲れて下りる（Tired）。
    ///    下りても地面からのボールは届かない。上昇気流とかさで塔に上がり、ボールを中心に3回で倒れる。
    /// ハンマーで叩く当たりは Stunned と Pant の間だけ、ボールの当たりは Tired の間だけ数える。
    /// </summary>
    public sealed class NigoriOuBrain
    {
        // SPEC-QUESTION: Q034 にごり王の時間・回数は仕様にない。仮の値
        public const float NoticeRange = 14f;
        public const int MinionCount = 3;
        public const float StunSeconds = 6f;
        public const int HammerHitsPerPhase = 2;
        public const float RetreatSeconds = 1.6f;
        public const float WindupSeconds = 1.0f;
        public const float RestSeconds = 1.8f;
        public const int WavesPerPant = 3;
        public const float PantSeconds = 6f;
        public const float RiseSeconds = 2.0f;
        public const float DriftSeconds = 2.2f;
        public const float AimSeconds = 1.3f;
        public const float DropSeconds = 0.5f;
        public const int DropsPerCycle = 3;
        public const float TiredSeconds = 7f;
        public const float HurtSeconds = 0.7f;
        public const int BallHitsToWin = 3;
        public const float DyingSeconds = 2.5f;
        // 泥の波（島のまん中から広がる輪）
        public const float WaveSpeed = 6f, WaveStart = 1.5f, WaveMax = 17f, WaveHalfWidth = 0.6f, WaveJumpClear = 0.35f;
        const float Eps = 1e-4f;

        public NigoriOuState State { get; private set; } = NigoriOuState.Idle;
        public float StateTime { get; private set; }
        public int Phase { get; private set; } = 1;
        public int PhaseHits { get; private set; }
        public int HammerHits { get; private set; }
        public int BallHits { get; private set; }
        public int Summons { get; private set; }
        public int Waves { get; private set; }
        public int Drops { get; private set; }
        public int Rests { get; private set; }
        public float RestLeft { get; private set; }
        /// <summary>泥の波の半径（出ていなければ −1）。</summary>
        public float WaveRadius { get; private set; } = -1f;
        int count;

        public bool Alive => State != NigoriOuState.Dying && State != NigoriOuState.Dead;
        public bool HammerOpen => State == NigoriOuState.Stunned || State == NigoriOuState.Pant;
        public bool BallOpen => State == NigoriOuState.Tired;
        /// <summary>空にいる（③）。</summary>
        public bool InSky => Phase == 3 && State != NigoriOuState.Dead;
        /// <summary>空で下りている（疲れている・痛がっている）。</summary>
        public bool Low => State == NigoriOuState.Tired || State == NigoriOuState.Hurt;
        public bool SummonNow { get; private set; }
        public bool WaveNow { get; private set; }
        public bool AimNow { get; private set; }
        public bool DropNow { get; private set; }
        public bool DiedNow { get; private set; }

        /// <param name="minionsLeft">呼んだにごり兵の、まだ倒れていない数。</param>
        public void Step(float dt, float distToPlayer, int minionsLeft)
        {
            SummonNow = WaveNow = AimNow = DropNow = DiedNow = false;
            StateTime += dt;
            if (WaveRadius >= 0)
            {
                WaveRadius += WaveSpeed * dt;
                if (WaveRadius > WaveMax) WaveRadius = -1f;
            }
            switch (State)
            {
                case NigoriOuState.Idle:
                    if (distToPlayer <= NoticeRange) Summon();
                    break;
                case NigoriOuState.Guard:
                    if (minionsLeft <= 0 && StateTime > 0.5f) Go(NigoriOuState.Stunned);
                    break;
                case NigoriOuState.Stunned:
                    if (StateTime + Eps >= StunSeconds) Summon();
                    break;
                case NigoriOuState.Retreat:
                    if (StateTime + Eps >= RetreatSeconds) { count = 0; Go(NigoriOuState.Windup); }
                    break;
                case NigoriOuState.Windup:
                    if (StateTime + Eps >= WindupSeconds) { WaveNow = true; Waves++; count++; WaveRadius = WaveStart; Go(NigoriOuState.Rest); }
                    break;
                case NigoriOuState.Rest:
                    if (StateTime + Eps >= RestSeconds) Go(count >= WavesPerPant ? NigoriOuState.Pant : NigoriOuState.Windup);
                    break;
                case NigoriOuState.Pant:
                    if (StateTime + Eps >= PantSeconds) { count = 0; Go(NigoriOuState.Windup); }
                    break;
                case NigoriOuState.Rise:
                    if (StateTime + Eps >= RiseSeconds) { count = 0; Go(NigoriOuState.Drift); }
                    break;
                case NigoriOuState.Drift:
                    if (StateTime + Eps >= DriftSeconds) { AimNow = true; Go(NigoriOuState.Aim); }
                    break;
                case NigoriOuState.Aim:
                    if (StateTime + Eps >= AimSeconds) { DropNow = true; Drops++; count++; Go(NigoriOuState.Drop); }
                    break;
                case NigoriOuState.Drop:
                    if (StateTime + Eps >= DropSeconds)
                    {
                        if (count >= DropsPerCycle) { count = 0; RestLeft = TiredSeconds; Rests++; Go(NigoriOuState.Tired); }
                        else Go(NigoriOuState.Drift);
                    }
                    break;
                case NigoriOuState.Tired:
                    RestLeft -= dt;
                    if (RestLeft <= Eps) { RestLeft = 0; Go(NigoriOuState.Drift); }
                    break;
                case NigoriOuState.Hurt:
                    if (StateTime + Eps >= HurtSeconds) Go(RestLeft > Eps ? NigoriOuState.Tired : NigoriOuState.Drift);
                    break;
                case NigoriOuState.Dying:
                    if (StateTime + Eps >= DyingSeconds) { Go(NigoriOuState.Dead); DiedNow = true; }
                    break;
            }
        }

        void Summon() { SummonNow = true; Summons++; Go(NigoriOuState.Guard); }

        /// <summary>ハンマー（近くからの当たり）。倒れこんでいる・息切れしている時だけ数える。数えたら true。</summary>
        public bool HammerHit()
        {
            if (!HammerOpen) return false;
            HammerHits++;
            PhaseHits++;
            if (PhaseHits >= HammerHitsPerPhase)
            {
                PhaseHits = 0;
                if (Phase == 1) { Phase = 2; Go(NigoriOuState.Retreat); }
                else { Phase = 3; WaveRadius = -1f; Go(NigoriOuState.Rise); }
            }
            return true;
        }

        /// <summary>ボールが中心に当たった。空で疲れている時だけ数える。</summary>
        public bool BallHit()
        {
            if (State != NigoriOuState.Tired) return false;
            BallHits++;
            Go(BallHits >= BallHitsToWin ? NigoriOuState.Dying : NigoriOuState.Hurt);
            return true;
        }

        /// <summary>泥の波が当たるか。dist は島のまん中からの距離、height は足もとの面からの高さ。</summary>
        public bool WaveHits(float dist, float height)
        {
            if (WaveRadius < 0) return false;
            return System.Math.Abs(dist - WaveRadius) < WaveHalfWidth && height < WaveJumpClear;
        }

        void Go(NigoriOuState s) { State = s; StateTime = 0; }
    }
}
