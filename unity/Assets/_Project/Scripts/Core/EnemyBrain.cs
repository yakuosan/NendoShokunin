using System;

namespace Nendo.Core
{
    public enum EnemyState { Wander, Chase, Wait, Windup, Attack, Recover, Stagger, Dying, Dead }

    /// <summary>
    /// 敵の共通の動き（設計 6.1、R-COMBAT-01）。
    /// うろうろ →（noticeRange 以内）追う →（attackRange）ため → 攻撃 → すき → 追う。giveUpRange より遠いと、うろうろに戻る。
    /// 攻撃の前に必ず「ため」を見せる。同時に攻撃できる数には限りがあり、順番が来ないと少し離れて待つ。
    /// </summary>
    public sealed class EnemyBrain
    {
        readonly EnemyTuning t;
        public EnemyState State { get; private set; } = EnemyState.Wander;
        public int Hp { get; private set; }
        public float StateTime { get; private set; }
        public bool HoldsToken { get; private set; }
        public bool Alive => State != EnemyState.Dying && State != EnemyState.Dead;

        public const float AttackSeconds = 0.25f;  // SPEC-QUESTION: Q010 攻撃そのものの長さ（仕様にない。仮の値）
        public const float StaggerSeconds = 0.4f;  // SPEC-QUESTION: Q010 当たってよろける長さ（仕様にない。仮の値）
        public const float DyingSeconds = 0.5f;    // 設計 6.1：ぺたんとつぶれる 0.5秒
        public const float WaitDistance = 3.0f;    // SPEC-QUESTION: Q010 順番を待つ距離（仕様にない。仮の値）
        const float Eps = 1e-4f;                   // 0.02秒を足し合わせたときの小さな誤差を吸収する

        readonly float attackSeconds;

        public EnemyBrain(EnemyTuning tuning, float attackSeconds = AttackSeconds)
        {
            t = tuning;
            Hp = t.hp;
            this.attackSeconds = attackSeconds;
        }

        /// <summary>このステップで攻撃が終わった（いろすいの「吸う」の終わり。T-206）。</summary>
        public bool AttackEndsNow { get; private set; }

        /// <summary>この状態の中で、攻撃が当たる瞬間か（1回だけ true）。</summary>
        public bool AttackFiresNow { get; private set; }
        /// <summary>このステップで倒れきって、粘土だまりになる瞬間か（1回だけ true）。</summary>
        public bool BecameClayNow { get; private set; }

        /// <summary>
        /// 1ステップ。distToPlayer は水平の距離。requestToken は攻撃の順番をもらう関数（もらえたら true）。
        /// </summary>
        public void Step(float dt, float distToPlayer, Func<bool> requestToken, Action releaseToken)
        {
            AttackFiresNow = false;
            AttackEndsNow = false;
            BecameClayNow = false;
            StateTime += dt;
            switch (State)
            {
                case EnemyState.Wander:
                    if (distToPlayer <= t.noticeRange) Go(EnemyState.Chase);
                    break;
                case EnemyState.Chase:
                case EnemyState.Wait:
                    if (distToPlayer > t.giveUpRange) { Go(EnemyState.Wander); break; }
                    if (distToPlayer <= t.attackRange)
                    {
                        if (HoldsToken || requestToken()) { HoldsToken = true; Go(EnemyState.Windup); }
                        else if (State != EnemyState.Wait) Go(EnemyState.Wait);
                    }
                    else if (State == EnemyState.Wait && distToPlayer > WaitDistance + 0.5f) Go(EnemyState.Chase);
                    break;
                case EnemyState.Windup:
                    if (StateTime + Eps >= t.windupSeconds) { Go(EnemyState.Attack); AttackFiresNow = true; }
                    break;
                case EnemyState.Attack:
                    if (StateTime + Eps >= attackSeconds) { AttackEndsNow = true; Go(EnemyState.Recover); }
                    break;
                case EnemyState.Recover:
                    if (StateTime + Eps >= t.recoverSeconds) { Release(releaseToken); Go(EnemyState.Chase); }
                    break;
                case EnemyState.Stagger:
                    if (StateTime + Eps >= StaggerSeconds) Go(EnemyState.Chase);
                    break;
                case EnemyState.Dying:
                    if (StateTime + Eps >= DyingSeconds) { Go(EnemyState.Dead); BecameClayNow = true; }
                    break;
            }
        }

        /// <summary>当たった。体力が 0 になったら true（ぺたんとつぶれ始める）。</summary>
        public bool TakeHit(int damage, Action releaseToken)
        {
            if (!Alive) return false;
            Hp = Math.Max(0, Hp - damage);
            Release(releaseToken);
            if (Hp == 0) { Go(EnemyState.Dying); return true; }
            Go(EnemyState.Stagger); // ためも攻撃も取り消し
            return false;
        }

        /// <summary>今の状態で、主人公の方へ動くか（速さの割合。0 なら止まる）。</summary>
        public float MoveFactor
        {
            get
            {
                switch (State)
                {
                    case EnemyState.Chase: return 1f;
                    case EnemyState.Wander: return 0.35f;
                    default: return 0f;
                }
            }
        }

        void Release(Action releaseToken)
        {
            if (HoldsToken) { HoldsToken = false; releaseToken?.Invoke(); }
        }

        void Go(EnemyState s) { State = s; StateTime = 0; }

        /// <summary>確かめの絵だけで使う：状態と経った時間を決める（ゲームの中では呼ばない）。</summary>
        public void ForceStateForPreview(EnemyState s, float stateTime) { State = s; StateTime = stateTime; }
    }

    /// <summary>同時に攻撃できる数（設計 6.1：2体まで）。</summary>
    public sealed class AttackTokens
    {
        public const int MaxAttackers = 2;
        public int InUse { get; private set; }
        public bool TryTake() { if (InUse >= MaxAttackers) return false; InUse++; return true; }
        public void Give() { if (InUse > 0) InUse--; }
    }
}
