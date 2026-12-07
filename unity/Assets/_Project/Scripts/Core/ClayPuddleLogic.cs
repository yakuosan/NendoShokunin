using System;

namespace Nendo.Core
{
    /// <summary>
    /// 粘土だまり（R-CLAY-01、設計 4.3, 5.1）。上に scoopSeconds いると scoopAmount すくえる。
    /// 使い切ると、puddleRefillSeconds たって元に戻る。固定ステップで進める。
    /// </summary>
    public sealed class ClayPuddleLogic
    {
        readonly ClayTuning t;
        public int Amount { get; private set; }
        public int Capacity { get; }
        float standTimer;
        float refillTimer;

        /// <summary>道具が崩れてできた粘土だまりは、使い切ると消える（元に戻らない）。</summary>
        public bool Temporary { get; }

        public ClayPuddleLogic(ClayTuning tuning, int capacity = -1, bool temporary = false)
        {
            t = tuning;
            Capacity = capacity > 0 ? capacity : t.puddleAmount;
            Amount = Capacity;
            Temporary = temporary;
        }

        public bool IsEmpty => Amount <= 0;

        /// <summary>1ステップ進める。すくった量（入らなかった分は粘土だまりに残る）を返す。</summary>
        public int Step(float dt, bool playerOnTop, ClayGauge gauge)
        {
            if (IsEmpty)
            {
                if (Temporary) return 0;
                refillTimer += dt;
                if (refillTimer >= t.puddleRefillSeconds) { Amount = Capacity; refillTimer = 0; }
                standTimer = 0;
                return 0;
            }
            if (!playerOnTop || gauge.Amount >= gauge.Max) { standTimer = 0; return 0; }
            standTimer += dt;
            if (standTimer + 1e-5f < t.scoopSeconds) return 0;
            standTimer = 0;
            int want = Math.Min(t.scoopAmount, Amount);
            int got = gauge.Add(want);
            Amount -= got;
            return got;
        }
    }
}
