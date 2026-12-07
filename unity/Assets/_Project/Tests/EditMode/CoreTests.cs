using System.IO;
using NUnit.Framework;
using Nendo.Core;
using UnityEngine;

namespace Nendo.Tests
{
    public class CoreTests
    {
        static Tuning LoadTuning()
        {
            var json = File.ReadAllText(Path.Combine(Application.dataPath, "_Project/Resources/tuning.json"));
            return JsonUtility.FromJson<Tuning>(json);
        }

        static TextTable LoadText()
        {
            return TextTable.Parse(File.ReadAllText(Path.Combine(Application.dataPath, "_Project/Resources/text.csv")));
        }

        [Test] // R-TECH-09：設計書の数値が表にある
        public void Tuning_HasDesignValues()
        {
            var t = LoadTuning();
            Assert.AreEqual(4.5f, t.player.walkSpeed);
            Assert.AreEqual(3, t.player.hearts);
            Assert.AreEqual(100, t.clay.max);
            CollectionAssert.AreEqual(new[] { 20, 40, 60 }, t.clay.sizeCost);
            Assert.AreEqual(0.3f, t.knead.timeScale);
            Assert.AreEqual(12f, t.aim.range);
            Assert.AreEqual(9, t.tools.Length);
            Assert.AreEqual(6, t.enemies.Length);
            foreach (var tool in t.tools)
            {
                Assert.AreEqual(3, tool.damage.Length, tool.id);
                Assert.AreEqual(3, tool.value.Length, tool.id);
                Assert.AreEqual(3, tool.uses.Length, tool.id);
            }
            foreach (var e in t.enemies) Assert.Greater(e.hp, 0, e.id);
        }

        [Test] // R-CLAY-01, 02, 04
        public void ClayGauge_AddSpendAndLimits()
        {
            var g = new ClayGauge(LoadTuning().clay);
            Assert.AreEqual(-1, g.LargestAffordable());
            Assert.AreEqual(20, g.Add(20));
            Assert.IsTrue(g.CanAfford(0));
            Assert.IsFalse(g.CanAfford(1));
            g.Add(200);
            Assert.AreEqual(100, g.Amount, "あふれない");
            Assert.AreEqual(2, g.LargestAffordable());
            Assert.IsTrue(g.Spend(2));
            Assert.AreEqual(40, g.Amount);
            Assert.IsFalse(g.Spend(2), "足りないときは使わない");
            Assert.AreEqual(40, g.Amount);
            Assert.AreEqual(30, g.ReturnOnBreak(2));
        }

        [Test] // R-TECH-08：日本語と英語がそろっている
        public void TextTable_AllKeysHaveBothLanguages()
        {
            var t = LoadText();
            int n = 0;
            foreach (var k in t.Keys)
            {
                Assert.IsNotEmpty(t.Get(k, TextTable.Lang.Ja), k);
                Assert.IsNotEmpty(t.Get(k, TextTable.Lang.En), k);
                n++;
            }
            Assert.Greater(n, 10);
            Assert.AreEqual(TextTable.Lang.Ja, TextTable.FromBrowser("ja-JP"));
            Assert.AreEqual(TextTable.Lang.En, TextTable.FromBrowser("en-US"));
            Assert.AreEqual(TextTable.Lang.En, TextTable.FromBrowser(""));
        }

        [Test] // R-TECH-08：型の名前がすべての道具にある
        public void TextTable_HasEveryToolName()
        {
            var t = LoadText();
            foreach (var tool in LoadTuning().tools) Assert.IsTrue(t.Has("tool." + tool.id), tool.id);
        }

        [Test] // R-TECH-04：同じシードなら同じ並び
        public void Rng_IsDeterministic()
        {
            var a = new Rng(42);
            var b = new Rng(42);
            for (int i = 0; i < 1000; i++) Assert.AreEqual(a.NextUInt(), b.NextUInt());
            var c = new Rng(7);
            for (int i = 0; i < 1000; i++)
            {
                float f = c.NextFloat();
                Assert.GreaterOrEqual(f, 0f);
                Assert.Less(f, 1f);
            }
        }
    }
}
