using System;

namespace Nendo.Core
{
    /// <summary>粘土ゲージ（R-CLAY-01, 02, 04）。Unity に頼らないので EditMode でテストする。</summary>
    public sealed class ClayGauge
    {
        readonly ClayTuning t;
        public int Amount { get; private set; }
        public int Max => t.max;

        public ClayGauge(ClayTuning tuning, int start = 0)
        {
            t = tuning;
            Amount = Math.Max(0, Math.Min(start, t.max));
        }

        /// <summary>粘土を足す。入った量を返す（あふれた分は入らない）。</summary>
        public int Add(int amount)
        {
            int before = Amount;
            Amount = Math.Min(t.max, Amount + Math.Max(0, amount));
            return Amount - before;
        }

        /// <summary>大きさ（0=小,1=中,2=大）の粘土があるか。</summary>
        public bool CanAfford(int size) => size >= 0 && size < t.sizeCost.Length && Amount >= t.sizeCost[size];

        /// <summary>今の粘土で作れる、いちばん大きい大きさ。小も作れないときは -1。</summary>
        public int LargestAffordable()
        {
            for (int s = t.sizeCost.Length - 1; s >= 0; s--) if (CanAfford(s)) return s;
            return -1;
        }

        /// <summary>粘土を使う。足りないときは使わずに false。</summary>
        public bool Spend(int size)
        {
            if (!CanAfford(size)) return false;
            Amount -= t.sizeCost[size];
            return true;
        }

        /// <summary>粘土を吸われる（いろすい、T-206）。あるだけ減らし、減った量を返す。</summary>
        public int Drain(int amount)
        {
            int take = Math.Min(Amount, Math.Max(0, amount));
            Amount -= take;
            return take;
        }

        /// <summary>道具が崩れたときに戻る量。</summary>
        public int ReturnOnBreak(int size) => (int)Math.Floor(t.sizeCost[size] * t.brokenReturnRatio);
    }
}
