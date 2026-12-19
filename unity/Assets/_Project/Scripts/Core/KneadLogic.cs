using System;
using System.Collections.Generic;

namespace Nendo.Core
{
    /// <summary>
    /// こねる操作（R-CLAY-02, 04, 05、R-UX-05、設計 4.1）。
    /// 押す → 動かした方向の型を選ぶ → 押し続けると 小→中→大 → 離すと完成。
    /// 時間は「現実の時間」で数える（ゆっくりの間も、押している長さどおりに大きくなる）。
    /// </summary>
    public sealed class KneadLogic
    {
        readonly KneadTuning t;
        readonly ClayGauge gauge;
        readonly HashSet<string> owned;

        public bool Active { get; private set; }
        public int Selected { get; private set; }     // Molds.Ring の番号
        public int Size { get; private set; }         // 今の大きさ（作れる大きさまで）
        public float HeldReal { get; private set; }
        float selX, selY;

        // 「すぐ作る」（PC の数字キー）：型ごとに、前に作った大きさを覚えておく。はじめは よく使う大きさ
        // （ボール 小、ハンマー 中、はしご 中＝崖 3m、板 中、盾 中、かさ 中、ばね 小、ブーメラン 中、おとり人形 小）
        public static readonly int[] DefaultSizes = { 0, 1, 1, 1, 1, 1, 0, 1, 0 };
        readonly int[] lastSize = (int[])DefaultSizes.Clone();
        public int RememberedSize(int ringIndex) => lastSize[ringIndex];

        public KneadLogic(KneadTuning tuning, ClayGauge gauge, IEnumerable<string> ownedMolds, string firstSelected = "hammer")
        {
            t = tuning;
            this.gauge = gauge;
            owned = new HashSet<string>(ownedMolds);
            Selected = Math.Max(0, Molds.IndexOf(firstSelected));
        }

        public void AddMold(string id) => owned.Add(id);
        public bool Owns(int ringIndex) => ringIndex >= 0 && ringIndex < Molds.Ring.Length && owned.Contains(Molds.Ring[ringIndex]);

        /// <summary>型を直接選ぶ（数字キー。こねる前でも、こねる間でも）。持っていない型は選べない。</summary>
        public bool Pick(int ringIndex)
        {
            if (!Owns(ringIndex)) return false;
            Selected = ringIndex;
            if (Active) { selX = selY = 0; }   // こねる間なら、マウスで動かした分は数え直す
            return true;
        }

        /// <summary>持っている型を、円形メニューの順に1つ進める／戻す（ホイール）。</summary>
        public bool Cycle(int step)
        {
            if (step == 0) return false;
            int n = Molds.Ring.Length, dir = step > 0 ? 1 : -1;
            for (int k = 1; k < n; k++)
            {
                int i = ((Selected + dir * k) % n + n) % n;
                if (Owns(i)) return Pick(i);
            }
            return false;
        }

        /// <summary>小も作れないときは始められない（R-CLAY-04）。</summary>
        public bool CanBegin => gauge.CanAfford(0);

        public bool Begin()
        {
            if (Active || !CanBegin) return false;
            Active = true;
            HeldReal = 0;
            selX = selY = 0;
            Size = 0;
            return true;
        }

        /// <summary>押している間、毎ステップ。sel は動かした量（px、上が +y）。</summary>
        public void Hold(float realDt, float dSelX, float dSelY)
        {
            if (!Active) return;
            HeldReal += realDt;
            selX += dSelX;
            selY += dSelY;
            if (selX * selX + selY * selY >= t.selectDeadzonePx * t.selectDeadzonePx)
            {
                double ang = Math.Atan2(selX, selY) * 180.0 / Math.PI; // 上が 0、時計回り
                if (ang < 0) ang += 360;
                int idx = (int)Math.Round(ang / Molds.StepDeg) % Molds.Ring.Length;
                if (Owns(idx)) Selected = idx;
            }
            int want = HeldReal >= t.secondsToLarge ? 2 : HeldReal >= t.secondsToMedium ? 1 : 0;
            while (want > 0 && !gauge.CanAfford(want)) want--;
            Size = want;
        }

        /// <summary>時間切れ（現実の時間で maxRealSeconds）なら、離したのと同じに完成する。</summary>
        public bool TimedOut => Active && HeldReal >= t.maxRealSeconds;

        /// <summary>離して完成。粘土を使って、道具を返す。作れなかったら null。</summary>
        public ToolInstance Release(Tuning all)
        {
            if (!Active) return null;
            Active = false;
            if (!Owns(Selected) || !gauge.Spend(Size)) return null;
            lastSize[Selected] = Size;   // 次の「すぐ作る」はこの大きさ
            var tool = all.Tool(Molds.Ring[Selected]);
            return new ToolInstance(tool.id, Size, tool.uses[Size]);
        }

        /// <summary>
        /// すぐ作る（PC の数字キー）：押さずに、前に作った大きさでその型を作る。粘土が足りなければ、作れる中でいちばん大きく。
        /// 小も作れない・持っていない型・こねている途中なら null。
        /// </summary>
        public ToolInstance QuickMake(int ringIndex, Tuning all)
        {
            if (Active || !Owns(ringIndex)) return null;
            Selected = ringIndex;
            int s = lastSize[ringIndex];
            while (s > 0 && !gauge.CanAfford(s)) s--;
            if (!gauge.Spend(s)) return null;
            var tool = all.Tool(Molds.Ring[ringIndex]);
            return new ToolInstance(tool.id, s, tool.uses[s]);
        }

        /// <summary>攻撃を受けたときなど。粘土は減らない（設計 3.1）。</summary>
        public void Cancel() => Active = false;
    }
}
