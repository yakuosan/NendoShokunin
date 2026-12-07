using NUnit.Framework;
using Nendo.Core;

namespace Nendo.Tests
{
    public class ColorRestoreTests
    {
        static void Run(ColorRestoreLogic l, float seconds) { for (int i = 0; i < (int)System.Math.Round(seconds / 0.02f); i++) l.Step(0.02f); }

        [Test] // 設計 7.3：泉から 4秒かけて色が広がる。はじめは全部灰色、4秒で半径いっぱい
        public void Wave_Takes4Seconds()
        {
            var l = new ColorRestoreLogic();
            Assert.AreEqual(0f, l.Colorness(0, 0, 6f), "取り戻す前は灰色");
            Assert.IsTrue(l.Restore("green", 0, 0, 60f));
            Assert.AreEqual(0f, l.Spots[0].Radius, 1e-5f);
            Run(l, 2f);
            float half = l.Spots[0].Radius;
            Assert.That(half, Is.GreaterThan(30f).And.LessThan(60f), "はじめは速く広がる（半分の時間で半分より先）");
            Assert.IsFalse(l.Spots[0].Done);
            Run(l, 2f);
            Assert.IsTrue(l.Spots[0].Done);
            Assert.AreEqual(60f, l.Spots[0].Radius, 1e-4f);
            Run(l, 3f);
            Assert.AreEqual(60f, l.Spots[0].Radius, 1e-4f, "広がりきったら止まる");
        }

        [Test] // 輪の内側は色、外側は灰色、境目はぼかす
        public void Colorness_InsideOutsideEdge()
        {
            var l = new ColorRestoreLogic();
            l.Restore("green", 10, 0, 30f, instant: true);
            Assert.AreEqual(1f, l.Colorness(10, 0, 6f));
            Assert.AreEqual(1f, l.Colorness(10 + 24, 0, 6f));
            Assert.AreEqual(0.5f, l.Colorness(10 + 27, 0, 6f), 1e-4f);
            Assert.AreEqual(0f, l.Colorness(10 + 30, 0, 6f));
            Assert.AreEqual(0f, l.Colorness(-50, 0, 6f));
        }

        [Test] // 同じ泉は2回数えない。いくつもの泉は、色の多い方を使う
        public void Restore_NoDuplicate_And_Union()
        {
            var l = new ColorRestoreLogic();
            Assert.IsTrue(l.Restore("a", 0, 0, 10f, true));
            Assert.IsFalse(l.Restore("a", 100, 0, 10f, true));
            Assert.IsTrue(l.IsRestored("a"));
            Assert.IsFalse(l.IsRestored("b"));
            l.Restore("b", 100, 0, 10f, true);
            Assert.AreEqual(2, l.Spots.Count);
            Assert.AreEqual(1f, l.Colorness(0, 0, 2f));
            Assert.AreEqual(1f, l.Colorness(100, 0, 2f));
            Assert.AreEqual(0f, l.Colorness(50, 0, 2f));
        }

        [Test] // 色の輪は6つまで（村＋泉4つ＋予備）
        public void Restore_MaxFour()
        {
            var l = new ColorRestoreLogic();
            for (int i = 0; i < ColorRestoreLogic.MaxSpots; i++) l.Restore("s" + i, i * 10, 0, 5f);
            Assert.Throws<System.InvalidOperationException>(() => l.Restore("s9", 0, 0, 5f));
        }
    }
}
