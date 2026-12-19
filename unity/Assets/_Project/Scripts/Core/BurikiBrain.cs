namespace Nendo.Core
{
    public enum BurikiState { Idle, Aim, Charge, Halt, Stunned, Recover, Dying, Dead }

    /// <summary>
    /// 泉の番人「ブリキ将軍」（地方3、設計 6.4）の決まり。
    /// 主人公に気づくと：ねらう（ゼンマイを巻く）→ まっすぐ突進する（向きは、ねらい終わった時に決まる）。
    /// 壁にぶつかると、目を回して止まる（Stunned）。この間だけ、背中のゼンマイをハンマーで叩ける。3回で倒れる。
    /// ぶつからずに巻きがなくなると、少し止まるだけ（叩いても効かない）。
    /// </summary>
    public sealed class BurikiBrain
    {
        // SPEC-QUESTION: Q031 ブリキ将軍の時間・突進の速さと長さは仕様にない。仮の値
        public const float NoticeRange = 18f;
        public const float AimSeconds = 1.0f;
        public const float ChargeSpeed = 9f;
        public const float ChargeSeconds = 1.8f;     // 巻きがなくなるまで（16m くらい）
        public const float HaltSeconds = 1.2f;
        public const float StunSeconds = 4.0f;
        public const float RecoverSeconds = 0.8f;
        public const float DyingSeconds = 1.5f;
        public const int KeyHitsToWin = 3;
        public const int ClayDrop = 30;
        const float Eps = 1e-4f;

        public BurikiState State { get; private set; } = BurikiState.Idle;
        public float StateTime { get; private set; }
        public int KeyHits { get; private set; }
        public int Charges { get; private set; }
        public int Crashes { get; private set; }
        public bool Alive => State != BurikiState.Dying && State != BurikiState.Dead;
        public bool Vulnerable => State == BurikiState.Stunned;
        public bool Charging => State == BurikiState.Charge;
        /// <summary>このステップで突進を始めた（向きを決める）。</summary>
        public bool ChargeStartNow { get; private set; }
        public bool DiedNow { get; private set; }

        public void Step(float dt, float distToPlayer)
        {
            ChargeStartNow = false;
            DiedNow = false;
            StateTime += dt;
            switch (State)
            {
                case BurikiState.Idle:
                    if (distToPlayer <= NoticeRange) Go(BurikiState.Aim);
                    break;
                case BurikiState.Aim:
                    if (StateTime + Eps >= AimSeconds) { Go(BurikiState.Charge); ChargeStartNow = true; Charges++; }
                    break;
                case BurikiState.Charge:
                    if (StateTime + Eps >= ChargeSeconds) Go(BurikiState.Halt);
                    break;
                case BurikiState.Halt:
                    if (StateTime + Eps >= HaltSeconds) Go(distToPlayer <= NoticeRange * 1.5f ? BurikiState.Aim : BurikiState.Idle);
                    break;
                case BurikiState.Stunned:
                    if (StateTime + Eps >= StunSeconds) Go(BurikiState.Recover);
                    break;
                case BurikiState.Recover:
                    if (StateTime + Eps >= RecoverSeconds) Go(BurikiState.Aim);
                    break;
                case BurikiState.Dying:
                    if (StateTime + Eps >= DyingSeconds) { Go(BurikiState.Dead); DiedNow = true; }
                    break;
            }
        }

        /// <summary>突進中に壁にぶつかった。</summary>
        public void Crash()
        {
            if (State != BurikiState.Charge) return;
            Crashes++;
            Go(BurikiState.Stunned);
        }

        /// <summary>突進中に主人公にぶつかった（はねとばして、止まる）。</summary>
        public void HitPlayer()
        {
            if (State == BurikiState.Charge) Go(BurikiState.Halt);
        }

        /// <summary>背中のゼンマイを叩かれた。目を回している時だけ数える。数えたら true。</summary>
        public bool KeyHit()
        {
            if (State != BurikiState.Stunned) return false;
            KeyHits++;
            if (KeyHits >= KeyHitsToWin) Go(BurikiState.Dying);
            return true;
        }

        void Go(BurikiState s) { State = s; StateTime = 0; }
    }
}
