using System.IO;
using NUnit.Framework;
using Nendo.Core;
using UnityEngine;

namespace Nendo.Tests
{
    public class TutorialTests
    {
        [Test] // 設計 7.2：移動 → すくう → 使う（柵）→ こねる（的）→ ジャンプ → 戦う → 村の外へ
        public void Steps_InOrder()
        {
            var t = new TutorialLogic();
            Assert.AreEqual(TutorialStep.Move, t.Step);
            t.Walk(1.5f); t.Walk(1.4f);
            Assert.AreEqual(TutorialStep.Move, t.Step, "3m 歩くまでは進まない");
            t.Walk(0.2f);
            Assert.AreEqual(TutorialStep.Scoop, t.Step);
            Assert.IsTrue(t.JustAdvanced);
            t.Tick(0.02f);
            Assert.IsFalse(t.JustAdvanced, "合図は1回だけ");
            t.Scooped(); Assert.AreEqual(TutorialStep.Smash, t.Step);
            t.FenceBroken(); Assert.AreEqual(TutorialStep.Throw, t.Step);
            t.TargetHitByThrow(); Assert.AreEqual(TutorialStep.Jump, t.Step);
            t.ReachedHighGround(); Assert.AreEqual(TutorialStep.Fight, t.Step);
            t.PracticeEnemyDefeated(); Assert.AreEqual(TutorialStep.Exit, t.Step);
            t.ReachedExit(); Assert.AreEqual(TutorialStep.Done, t.Step);
            Assert.IsFalse(t.ShowingGoal);
        }

        [Test] // 先の段の出来事は数えない（順番を飛ばさない）
        public void LaterEvents_Ignored()
        {
            var t = new TutorialLogic();
            t.FenceBroken(); t.ReachedHighGround(); t.PracticeEnemyDefeated(); t.Scooped();
            Assert.AreEqual(TutorialStep.Move, t.Step);
            t.Walk(5f);
            t.Walk(5f);
            Assert.AreEqual(TutorialStep.Scoop, t.Step, "歩くのは移動の段だけで数える");
        }

        [Test] // R-UX-07：目的の文は数秒で消える
        public void Goal_HidesAfterSeconds()
        {
            var t = new TutorialLogic();
            Assert.IsTrue(t.ShowingGoal);
            for (int i = 0; i < (int)(TutorialLogic.ShowSeconds / 0.02f) + 1; i++) t.Tick(0.02f);
            Assert.IsFalse(t.ShowingGoal);
            t.Walk(3f);
            Assert.IsTrue(t.ShowingGoal, "次の段になったら、また出る");
        }

        [Test] // すべての段の文が、日本語と英語の両方で文の表にある
        public void AllTexts_Exist()
        {
            var table = TextTable.Parse(File.ReadAllText(Path.Combine(Application.dataPath, "_Project/Resources/text.csv")));
            for (var s = TutorialStep.Move; s < TutorialStep.Done; s++)
            {
                Assert.IsTrue(table.Has(TutorialLogic.GoalKey(s)), s.ToString());
                foreach (bool touch in new[] { false, true })
                {
                    var k = TutorialLogic.TipKey(s, touch);
                    if (k != null) Assert.IsTrue(table.Has(k), k);
                }
            }
        }
    }
}
