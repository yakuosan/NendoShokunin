using System.IO;
using Nendo.Core;
using NUnit.Framework;
using UnityEngine;

namespace Nendo.Tests
{
    /// <summary>型を数字キー・ホイールで直接選ぶ（操作を楽にする。仕様 3 章「ホイール、または 1〜8」）。</summary>
    public class KneadPickTests
    {
        static Tuning T() => JsonUtility.FromJson<Tuning>(File.ReadAllText(Path.Combine(Application.dataPath, "_Project/Resources/tuning.json")));

        static KneadLogic Make(out ClayGauge g, params string[] owned)
        {
            var t = T();
            g = new ClayGauge(t.clay);
            g.Add(100);
            return new KneadLogic(t.knead, g, owned);
        }

        [Test] // 持っている型だけ選べる。番号は円形メニューの順（1 ボール、2 ハンマー、3 はしご…）
        public void Pick_OnlyOwned()
        {
            var k = Make(out _, "ball", "hammer", "ladder");
            Assert.IsTrue(k.Pick(2));
            Assert.AreEqual("ladder", Molds.Ring[k.Selected]);
            Assert.IsFalse(k.Pick(3), "板はまだ持っていない");
            Assert.AreEqual("ladder", Molds.Ring[k.Selected], "選べなかったら、前のまま");
        }

        [Test] // ホイール：持っている型だけを、順にめぐる（端で一周する）
        public void Cycle_SkipsMissing()
        {
            var k = Make(out _, "ball", "hammer", "spring");
            k.Pick(1);                       // ハンマー
            Assert.IsTrue(k.Cycle(+1));
            Assert.AreEqual("spring", Molds.Ring[k.Selected], "はしご〜かさは持っていないので飛ばす");
            k.Cycle(+1);
            Assert.AreEqual("ball", Molds.Ring[k.Selected], "最後から最初へ一周");
            k.Cycle(-1);
            Assert.AreEqual("spring", Molds.Ring[k.Selected]);
            Assert.IsFalse(k.Cycle(0));
        }

        [Test] // 先に選んでおけば、右クリックの長押しは大きさだけ（マウスを動かさなくても、選んだ型ができる）
        public void PickThenHold_MakesPickedMold()
        {
            var t = T();
            var k = Make(out var g, "ball", "hammer", "ladder");
            k.Pick(2);
            Assert.IsTrue(k.Begin());
            k.Hold(t.knead.secondsToMedium + 0.05f, 0, 0);
            var tool = k.Release(t);
            Assert.AreEqual("ladder", tool.type);
            Assert.AreEqual(1, tool.size, "中");
            Assert.AreEqual(60, g.Amount, "中は 40 使う");
        }

        [Test] // こねる途中で数字キーを押しても、その型に変わる（大きさはそのまま）
        public void PickWhileKneading()
        {
            var t = T();
            var k = Make(out _, "ball", "hammer", "ladder");
            k.Begin();
            k.Hold(t.knead.secondsToMedium + 0.05f, 0, 0);
            k.Pick(2);
            k.Hold(0.02f, 0, 0);
            Assert.AreEqual("ladder", Molds.Ring[k.Selected]);
            Assert.AreEqual(1, k.Size);
        }

        [Test] // すぐ作る：前に作った大きさで作る（はじめは、はしご 中）。こねて大きさを変えると、それを覚える
        public void QuickMake_RemembersSize()
        {
            var t = T();
            var k = Make(out var g, "ball", "hammer", "ladder");
            var a = k.QuickMake(2, t);
            Assert.AreEqual("ladder", a.type);
            Assert.AreEqual(1, a.size, "はじめは中（崖 3m に届く）");
            Assert.AreEqual(60, g.Amount);
            g.Add(100);
            k.Pick(2);
            k.Begin();
            k.Hold(t.knead.secondsToLarge + 0.05f, 0, 0);
            Assert.AreEqual(2, k.Release(t).size);
            Assert.AreEqual(2, k.RememberedSize(2), "大で作ったので、次からは大");
            g.Add(100);
            Assert.AreEqual(2, k.QuickMake(2, t).size);
        }

        [Test] // 粘土が足りなければ、作れる中でいちばん大きく。小も作れなければ作らない。持っていない型は作らない
        public void QuickMake_ShortOfClay()
        {
            var t = T();
            var g = new ClayGauge(t.clay);
            g.Add(30);
            var k = new KneadLogic(t.knead, g, new[] { "ball", "hammer", "ladder" });
            var a = k.QuickMake(2, t);
            Assert.AreEqual(0, a.size, "40 ない → 小");
            Assert.AreEqual(10, g.Amount);
            Assert.IsNull(k.QuickMake(2, t), "小（20）も作れない");
            g.Add(50);
            Assert.IsNull(k.QuickMake(3, t), "板はまだ持っていない");
            k.Begin();
            Assert.IsNull(k.QuickMake(1, t), "こねている途中は作らない");
        }
    }
}
