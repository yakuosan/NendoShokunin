using NUnit.Framework;
using Nendo.Core;

namespace Nendo.Tests
{
    public class GameProgressTests
    {
        [Test] // R-SAVE-01：泉 4つで各20%、しずく 20個で各1%、合わせて100%
        public void ColorPercent()
        {
            var g = new GameProgress();
            Assert.AreEqual(0, g.ColorPercent);
            Assert.IsTrue(g.RestoreFountain("green"));
            Assert.IsFalse(g.RestoreFountain("green"), "同じ泉は2回数えない");
            Assert.AreEqual(20, g.ColorPercent);
            for (int i = 0; i < 25; i++) g.CollectDrop("d" + i);
            Assert.AreEqual(GameProgress.TotalDrops, g.DropCount, "しずくは20まで");
            foreach (var f in new[] { "pink", "yellow", "blue" }) g.RestoreFountain(f);
            Assert.AreEqual(100, g.ColorPercent);
        }

        [Test] // はじめはボールとハンマー。型は1回だけ数え、知らない型は取れない
        public void Molds()
        {
            var g = new GameProgress();
            Assert.AreEqual(2, g.MoldCount);
            Assert.IsTrue(g.HasMold("ball") && g.HasMold("hammer"));
            Assert.IsTrue(g.UnlockMold("ladder"));
            Assert.IsFalse(g.UnlockMold("ladder"));
            Assert.IsFalse(g.UnlockMold("rocket"));
            Assert.AreEqual(3, g.MoldCount);
        }
    }
}
