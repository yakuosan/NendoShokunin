using System;

namespace Nendo.Core
{
    public enum BossState { Idle, Stand, Windup, Slam, Stuck, PullOut, Dying, Dead }

    /// <summary>
    /// 泉の番人「でか兵」（地方1、設計 6.4）の決まり。
    /// 立つ →（ため 1秒、体が光る）→ 地面をたたく（波が出る）→ 腕が地面に刺さって動けない → 腕を抜く → 立つ …をくり返す。
    /// 波は、たたいた所から輪になって広がる。地面にいると当たり（ハート1）、ジャンプでよけられる。足もと（StartRadius より内側）は安全。
    /// 勝ち方：腕が刺さっている間に、頭をハンマーで3回（頭は、はしごで肩に登らないと届かない）。ほかの時は、はじかれる。
    /// ためが始まったとき肩に乗っていると、ふり落とされる。
    /// </summary>
    public sealed class DekaheiBrain
    {
        // SPEC-QUESTION: Q021 でか兵の時間・波の速さと広さ・安全な足もとの広さは仕様にない。仮の値
        public const float NoticeRange = 16f;
        public const float StandSeconds = 2.0f;
        public const float WindupSeconds = 1.0f;
        public const float SlamSeconds = 0.3f;
        public const float StuckSeconds = 8.0f;   // 操作の改善：はしごを立てて登り、ハンマーを作って叩く時間（5秒 → 8秒）
        public const float PullOutSeconds = 0.8f;
        public const float DyingSeconds = 1.5f;
        public const float WaveSpeed = 6f;            // m/秒
        public const float WaveStartRadius = 2.4f;    // こぶしが落ちる所。これより内側（足もと）は安全
        public const float WaveMaxRadius = 13f;
        public const float WaveHalfWidth = 0.6f;
        public const float WaveJumpClear = 0.35f;     // 地面からこれより高いと、波の上を越える
        public const int HeadHitsToWin = 3;
        public const int ClayDrop = 30;
        const float Eps = 1e-4f;

        public BossState State { get; private set; } = BossState.Idle;
        public float StateTime { get; private set; }
        public int HeadHits { get; private set; }
        public int Slams { get; private set; }
        /// <summary>今の波の半径（波がないときは負）。</summary>
        public float WaveRadius { get; private set; } = -1f;
        public bool Alive => State != BossState.Dying && State != BossState.Dead;

        /// <summary>このステップで、地面をたたいた（1回だけ true）。</summary>
        public bool SlamNow { get; private set; }
        /// <summary>このステップで、肩の上の主人公をふり落とす（1回だけ true）。</summary>
        public bool ShakeNow { get; private set; }
        /// <summary>このステップで、倒れきった（1回だけ true）。</summary>
        public bool BecameClayNow { get; private set; }

        bool waveHitPlayer;

        /// <summary>1ステップ。dist は主人公までの水平の距離、onTop は主人公が肩の上にいるか。</summary>
        public void Step(float dt, float dist, bool onTop)
        {
            SlamNow = ShakeNow = BecameClayNow = false;
            StateTime += dt;
            if (WaveRadius >= 0)
            {
                WaveRadius += WaveSpeed * dt;
                if (WaveRadius > WaveMaxRadius) WaveRadius = -1f;
            }
            switch (State)
            {
                case BossState.Idle:
                    if (dist <= NoticeRange) Go(BossState.Stand);
                    break;
                case BossState.Stand:
                    if (StateTime + Eps >= StandSeconds) { Go(BossState.Windup); ShakeNow = onTop; }
                    break;
                case BossState.Windup:
                    if (StateTime + Eps >= WindupSeconds)
                    {
                        Go(BossState.Slam);
                        SlamNow = true;
                        Slams++;
                        WaveRadius = WaveStartRadius;
                        waveHitPlayer = false;
                    }
                    break;
                case BossState.Slam:
                    if (StateTime + Eps >= SlamSeconds) Go(BossState.Stuck);
                    break;
                case BossState.Stuck:
                    if (StateTime + Eps >= StuckSeconds) Go(BossState.PullOut);
                    break;
                case BossState.PullOut:
                    if (StateTime + Eps >= PullOutSeconds) Go(BossState.Stand);
                    break;
                case BossState.Dying:
                    if (StateTime + Eps >= DyingSeconds) { Go(BossState.Dead); BecameClayNow = true; }
                    break;
            }
        }

        /// <summary>波が主人公に当たるか（1つの波で1回だけ）。dist は波の中心からの水平の距離、height は地面からの足の高さ。</summary>
        public bool WaveHits(float dist, float height)
        {
            if (WaveRadius < 0 || waveHitPlayer || !Alive) return false;
            if (Math.Abs(dist - WaveRadius) > WaveHalfWidth || height > WaveJumpClear) return false;
            waveHitPlayer = true;
            return true;
        }

        /// <summary>頭に当たった。腕が刺さっている間だけ数える（数えたら true）。3回で倒れる。</summary>
        public bool TakeHeadHit()
        {
            if (State != BossState.Stuck) return false;
            HeadHits++;
            if (HeadHits >= HeadHitsToWin) { Go(BossState.Dying); WaveRadius = -1f; }
            return true;
        }

        /// <summary>確かめの絵だけで使う：状態と経った時間を決める（ゲームの中では呼ばない）。</summary>
        public void ForceStateForPreview(BossState s, float stateTime) { State = s; StateTime = stateTime; }

        void Go(BossState s) { State = s; StateTime = 0; }
    }
}
