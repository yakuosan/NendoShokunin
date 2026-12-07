using System.IO;
using NUnit.Framework;
using Nendo.Core;
using UnityEngine;

namespace Nendo.Tests
{
    public class ClayAndKneadTests
    {
        static Tuning T() => JsonUtility.FromJson<Tuning>(File.ReadAllText(Path.Combine(Application.dataPath, "_Project/Resources/tuning.json")));
        const float Dt = 0.02f;

        static int StepFor(ClayPuddleLogic p, ClayGauge g, float seconds, bool onTop)
        {
            int got = 0;
            int n = Mathf.RoundToInt(seconds / Dt);
            for (int i = 0; i < n; i++) got += p.Step(Dt, onTop, g);
            return got;
        }

        [Test] // R-CLAY-01：0.5秒いると +20、離れるとすくわない
        public void Puddle_ScoopsAfterHalfSecond()
        {
            var t = T();
            var g = new ClayGauge(t.clay);
            var p = new ClayPuddleLogic(t.clay);
            Assert.AreEqual(0, StepFor(p, g, 0.48f, true));
            Assert.AreEqual(20, StepFor(p, g, 0.02f, true));
            Assert.AreEqual(20, g.Amount);
            Assert.AreEqual(40, p.Amount);
            Assert.AreEqual(0, StepFor(p, g, 3f, false), "上にいないとすくわない");
        }

        [Test] // 設計 5.1：粘土だまりは 60。使い切ると 45秒で元に戻る
        public void Puddle_EmptiesAndRefills()
        {
            var t = T();
            var g = new ClayGauge(t.clay);
            var p = new ClayPuddleLogic(t.clay);
            Assert.AreEqual(60, StepFor(p, g, 2f, true));
            Assert.IsTrue(p.IsEmpty);
            Assert.AreEqual(0, StepFor(p, g, 44f, true));
            StepFor(p, g, 1.02f, false);
            Assert.AreEqual(60, p.Amount);
        }

        [Test] // ゲージがいっぱいなら、粘土だまりは減らない
        public void Puddle_DoesNotWasteWhenGaugeFull()
        {
            var t = T();
            var g = new ClayGauge(t.clay, 100);
            var p = new ClayPuddleLogic(t.clay);
            StepFor(p, g, 2f, true);
            Assert.AreEqual(60, p.Amount);
            var g2 = new ClayGauge(t.clay, 90);
            StepFor(p, g2, 0.5f, true);
            Assert.AreEqual(100, g2.Amount);
            Assert.AreEqual(50, p.Amount, "入った分だけ減る");
        }

        static KneadLogic K(Tuning t, ClayGauge g) => new KneadLogic(t.knead, g, Molds.Starting);

        [Test] // R-CLAY-04：粘土が小の分もないと、こねられない
        public void Knead_NeedsClay()
        {
            var t = T();
            var g = new ClayGauge(t.clay, 10);
            var k = K(t, g);
            Assert.IsFalse(k.Begin());
            g.Add(10);
            Assert.IsTrue(k.Begin());
        }

        [Test] // R-CLAY-02：0.6秒で中、1.2秒で大。粘土が足りない段階には進まない
        public void Knead_GrowsBySeconds_LimitedByClay()
        {
            var t = T();
            var g = new ClayGauge(t.clay, 100);
            var k = K(t, g);
            k.Begin();
            k.Hold(0.5f, 0, 0); Assert.AreEqual(0, k.Size);
            k.Hold(0.1f, 0, 0); Assert.AreEqual(1, k.Size);
            k.Hold(0.6f, 0, 0); Assert.AreEqual(2, k.Size);
            var tool = k.Release(t);
            Assert.AreEqual("hammer", tool.type, "はじめはハンマーが選ばれている");
            Assert.AreEqual(2, tool.size);
            Assert.AreEqual(9, tool.usesLeft);
            Assert.AreEqual(40, g.Amount, "大は 60 使う");

            var g2 = new ClayGauge(t.clay, 45);
            var k2 = K(t, g2);
            k2.Begin();
            k2.Hold(2f, 0, 0);
            Assert.AreEqual(1, k2.Size, "粘土 45 なら中まで");
        }

        [Test] // R-UX-05：動かした方向の型を選ぶ。持っていない型は選べない
        public void Knead_SelectsByDirection_OnlyOwned()
        {
            var t = T();
            var g = new ClayGauge(t.clay, 100);
            var k = K(t, g);
            k.Begin();
            k.Hold(0.02f, 0, 60);                 // 上 → ボール
            Assert.AreEqual("ball", Molds.Ring[k.Selected]);
            k.Hold(0.02f, 0, -60);                // 合計が 0 に戻る（動かしていない）→ そのまま
            Assert.AreEqual("ball", Molds.Ring[k.Selected]);
            k.Hold(0.02f, 100, 0);                // 右 → はしご（まだ持っていない）→ 変わらない
            Assert.AreEqual("ball", Molds.Ring[k.Selected]);
            k.AddMold("ladder");
            k.Hold(0.02f, 10, 0);
            Assert.AreEqual("ladder", Molds.Ring[k.Selected]);
            k.Hold(0.02f, -110, 0);               // 合計 0 → そのまま
            k.Hold(0.02f, 50, 50);                // 右上 → ハンマー
            Assert.AreEqual("hammer", Molds.Ring[k.Selected]);
        }

        [Test] // 設計 4.1：3秒で自動で完成。取り消すと粘土は減らない
        public void Knead_TimeoutAndCancel()
        {
            var t = T();
            var g = new ClayGauge(t.clay, 100);
            var k = K(t, g);
            k.Begin();
            k.Hold(2.9f, 0, 0);
            Assert.IsFalse(k.TimedOut);
            k.Hold(0.1f, 0, 0);
            Assert.IsTrue(k.TimedOut);
            k.Cancel();
            Assert.IsFalse(k.Active);
            Assert.AreEqual(100, g.Amount);
        }

        [Test] // R-WORLD-05 と Q006：すべての型がメニューに入り、文の表に名前がある
        public void Molds_AllToolsAreInRing()
        {
            var t = T();
            foreach (var tool in t.tools) Assert.GreaterOrEqual(Molds.IndexOf(tool.id), 0, tool.id);
            Assert.AreEqual(t.tools.Length, Molds.Ring.Length);
        }
    }
}
