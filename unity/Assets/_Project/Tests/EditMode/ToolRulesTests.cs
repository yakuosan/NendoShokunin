using System.IO;
using NUnit.Framework;
using Nendo.Core;
using UnityEngine;

namespace Nendo.Tests
{
    public class ToolRulesTests
    {
        static Tuning T() => JsonUtility.FromJson<Tuning>(File.ReadAllText(Path.Combine(Application.dataPath, "_Project/Resources/tuning.json")));

        [Test] // 設計 5.2：ハンマーの振る時間 0.35／0.5／0.75、強さ 1／2／3、回数 5／7／9
        public void Hammer_NumbersBySize()
        {
            var h = T().Tool("hammer");
            Assert.AreEqual(0.35f, ToolRules.SwingSeconds(h, 0), 1e-6f);
            Assert.AreEqual(0.5f, ToolRules.SwingSeconds(h, 1), 1e-6f);
            Assert.AreEqual(0.75f, ToolRules.SwingSeconds(h, 2), 1e-6f);
            Assert.AreEqual(0.25f, ToolRules.SwingHitAt(h, 1), 1e-6f);
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, new[] { ToolRules.Damage(h, 0), ToolRules.Damage(h, 1), ToolRules.Damage(h, 2) });
            CollectionAssert.AreEqual(new[] { 5, 7, 9 }, h.uses);
            Assert.Less(ToolRules.SwingReach(0), ToolRules.SwingReach(2), "大きいほど遠くまで届く");
        }

        [Test] // 設計 5.2：ボールの届く距離 14／11／8 m（平らな所で）
        public void Ball_ReachesDesignDistance()
        {
            var b = T().Tool("ball");
            for (int size = 0; size < 3; size++)
            {
                float v = ToolRules.ThrowSpeed(b, size);
                float a = ToolRules.ThrowAngleDeg * Mathf.Deg2Rad;
                float vx = v * Mathf.Cos(a), vy = v * Mathf.Sin(a), x = 0, y = 0;
                const float dt = 0.02f;
                // ゲームの ClayBall と同じ進め方（放物線そのまま）
                do { x += vx * dt; y += vy * dt - 0.5f * ToolRules.Gravity * dt * dt; vy -= ToolRules.Gravity * dt; } while (y > 0);
                Assert.AreEqual(b.value[size], x, b.value[size] * 0.04f, "size " + size);
            }
        }

        [Test] // R-CLAY-07：回数がなくなると崩れる。時間で崩れる道具は回数では崩れない
        public void UseOnce_BreaksAtZero()
        {
            var tool = new ToolInstance("hammer", 0, 2);
            Assert.IsFalse(ToolRules.UseOnce(tool));
            Assert.IsTrue(ToolRules.UseOnce(tool));
            Assert.AreEqual(0, tool.usesLeft);
            var ladder = new ToolInstance("ladder", 1, -1);
            Assert.IsFalse(ToolRules.UseOnce(ladder));
            Assert.AreEqual(-1, ladder.usesLeft);
        }

        [Test] // 崩れてできた粘土だまりは、使い切ると元に戻らない
        public void TemporaryPuddle_DoesNotRefill()
        {
            var t = T();
            var g = new ClayGauge(t.clay);
            var p = new ClayPuddleLogic(t.clay, 30, true);
            for (int i = 0; i < 200; i++) p.Step(0.02f, true, g);
            Assert.AreEqual(30, g.Amount);
            Assert.IsTrue(p.IsEmpty);
            for (int i = 0; i < 3000; i++) p.Step(0.02f, false, g);
            Assert.IsTrue(p.IsEmpty);
        }

        [Test] // 設計 5.2, 5.3：はしご・板の長さ 2／3／4 m、ばねの高さ 3／4／5 m、置いたら 90秒
        public void Placed_NumbersBySize()
        {
            var all = T();
            foreach (var id in new[] { "ladder", "board" })
            {
                var tt = all.Tool(id);
                Assert.AreEqual("place", tt.use);
                for (int s = 0; s < 3; s++) Assert.AreEqual(2f + s, ToolRules.PlaceLength(tt, s), 1e-6f, id);
                Assert.AreEqual(90f, tt.lifeSeconds);
            }
            var sp = all.Tool("spring");
            Assert.AreEqual(90f, sp.lifeSeconds);
            for (int s = 0; s < 3; s++)
            {
                float v = ToolRules.SpringLaunchSpeed(sp, s);
                Assert.AreEqual(3f + s, v * v / (2f * ToolRules.Gravity), 1e-4f, "跳ぶ高さ");
            }
            Assert.Less(ToolRules.LadderReach, 2f);
        }
    }
}
