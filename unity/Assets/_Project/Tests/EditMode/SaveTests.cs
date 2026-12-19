using Nendo.Core;
using Nendo.Game;
using NUnit.Framework;

namespace Nendo.Tests
{
    /// <summary>T-114：保存データ（設計 9、R-SAVE-03）。</summary>
    public class SaveTests
    {
        static GameProgress Played()
        {
            var p = new GameProgress();
            p.UnlockMold("ladder");
            p.RestoreFountain("green");
            p.CollectDrop("r1.drop1");
            p.CollectDrop("r1.drop4");
            p.LastSpring = "r1.spring2";
            p.EnemiesDefeated = 7;
            p.ToolsMade = 12;
            p.PlaySeconds = 640.5f;
            return p;
        }

        [Test] // 書き出して読み込むと、同じ進み具合に戻る
        public void RoundTrip_KeepsProgress()
        {
            var d = SaveCodec.Capture(Played(), 2, 55, new ToolInstance("hammer", 2, 4), TutorialStep.Done);
            string json = SaveSystem.Encode(d);
            StringAssert.Contains("\"version\":1", json);
            Assert.AreEqual(LoadStatus.Ok, SaveSystem.Decode(json, out var back));
            var p = new GameProgress();
            SaveCodec.Apply(back, p);
            Assert.IsTrue(p.HasMold("ladder") && p.HasMold("hammer") && p.HasMold("ball"));
            Assert.IsTrue(p.HasFountain("green"));
            Assert.AreEqual(2, p.DropCount);
            Assert.AreEqual(21 + 1, p.ColorPercent, "泉 20% ＋ しずく 2%");
            Assert.AreEqual("r1.spring2", p.LastSpring);
            Assert.AreEqual(7, p.EnemiesDefeated);
            Assert.AreEqual(12, p.ToolsMade);
            Assert.AreEqual(640.5f, p.PlaySeconds, 0.01f);
            Assert.AreEqual(2, back.hearts);
            Assert.AreEqual(55, back.clay);
            var held = SaveCodec.HeldTool(back);
            Assert.AreEqual("hammer", held.type);
            Assert.AreEqual(2, held.size);
            Assert.AreEqual(4, held.usesLeft);
            Assert.IsTrue(back.TutorialDone);
        }

        [Test] // 道具を持っていない、練習の途中
        public void NoTool_TutorialInProgress()
        {
            var d = SaveCodec.Capture(new GameProgress(), 3, 0, null, TutorialStep.Throw);
            SaveSystem.Decode(SaveSystem.Encode(d), out var back);
            Assert.IsNull(SaveCodec.HeldTool(back));
            Assert.IsFalse(back.TutorialDone);
            CollectionAssert.AreEqual(new[] { "move", "scoop", "smash" }, back.tutorialSeen);
        }

        [Test] // ない・壊れている・版が違う → はじめから
        public void Missing_Broken_OtherVersion()
        {
            Assert.AreEqual(LoadStatus.None, SaveSystem.Decode(null, out _));
            Assert.AreEqual(LoadStatus.None, SaveSystem.Decode("", out _));
            Assert.AreEqual(LoadStatus.Broken, SaveSystem.Decode("{not json", out _));
            Assert.AreEqual(LoadStatus.Broken, SaveSystem.Decode("{\"version\":0}", out _));
            Assert.AreEqual(LoadStatus.OtherVersion, SaveSystem.Decode("{\"version\":2}", out _));
        }

        [Test] // ありえない値は直す（手で書きかえた、途中で切れた など）
        public void BadValues_AreFixed()
        {
            string json = "{\"version\":1,\"hearts\":99,\"clay\":-5,\"molds\":[\"ladder\",\"rocket\",\"ladder\"]," +
                          "\"drops\":[\"r1.drop1\",\"r1.drop1\",\"\"],\"heldTool\":{\"type\":\"rocket\",\"size\":1,\"usesLeft\":3}}";
            Assert.AreEqual(LoadStatus.Ok, SaveSystem.Decode(json, out var d));
            Assert.AreEqual(3, d.hearts);
            Assert.AreEqual(0, d.clay);
            CollectionAssert.AreEqual(new[] { "ladder" }, d.molds);
            CollectionAssert.AreEqual(new[] { "r1.drop1" }, d.drops);
            Assert.IsNull(SaveCodec.HeldTool(d), "知らない型の道具は捨てる");
            Assert.AreEqual("", d.lastSpring);
            Assert.IsNotNull(d.settings);
        }

        [Test] // 粘土の泉の名前から、始める場所
        public void SpringPoints()
        {
            Assert.IsTrue(SaveSystem.SpringPoint(Village.SpringId, out var v));
            Assert.Less(v.z, 0f, "村の泉は出発点のそば（南）");
            for (int i = 1; i <= Region1.Springs.Length; i++)
            {
                Assert.IsTrue(SaveSystem.SpringPoint("r1.spring" + i, out var r));
                Assert.Greater(r.z, 30f, "地方1 は村の南（+z）");
            }
            Assert.IsFalse(SaveSystem.SpringPoint("r1.spring9", out _));
            Assert.IsFalse(SaveSystem.SpringPoint("", out _));
            Assert.IsFalse(SaveSystem.SpringPoint(null, out _));
        }
    }
}
