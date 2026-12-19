using System.IO;
using Nendo.Core;
using Nendo.Game;
using NUnit.Framework;
using UnityEngine;

namespace Nendo.Tests
{
    /// <summary>T-204：地方5 火山の形、にごり王の決まり、エンディングの表示、火山への道の霧。</summary>
    public class Region5RulesTests
    {
        static Tuning T() => JsonUtility.FromJson<Tuning>(File.ReadAllText(Path.Combine(Application.dataPath, "_Project/Resources/tuning.json")));

        [Test] // 溶岩の川と泥の堀は跳んでは越えられない（板で渡る）。崖は中のはしごで登れて、跳んでは登れない。塔は、はしごでは登れない
        public void Shapes()
        {
            var t = T();
            float v = Mathf.Sqrt(2f * 9.81f * t.player.jumpHeight);
            float jump = t.player.walkSpeed * 2f * v / 9.81f;
            Assert.Greater(Region5.RiverHalf * 2f, jump, "溶岩の川は跳んで越えられない");
            Assert.Greater(Region5.MoatHalf * 2f, jump, "泥の堀は跳んで越えられない");
            Assert.AreEqual(Region2.RiverHalf, Region5.RiverHalf, "チョコの川と同じ幅（板の先から跳べば渡れる）");
            Assert.LessOrEqual(Region5.CliffHeight, ToolRules.PlaceLength(t.Tool("ladder"), 1), "崖は中のはしごで登れる");
            Assert.Greater(Region5.CliffHeight, t.player.jumpHeight + 0.5f, "跳んでは登れない");
            Assert.Greater(Region5.TowerHeight, ToolRules.PlaceLength(t.Tool("ladder"), 2) + 1f, "塔は、はしごでは登れない");
            Assert.LessOrEqual(Region5.MoatMid + Region5.MoatHalf + 0.8f, Region5.TowerDist - Region5.TowerHalf, "塔は堀の外");
            Assert.Less(Region5.CliffZ, Region5.RiverZ - Region5.RiverHalf - 1f, "川を渡ってから崖");
            Assert.Less(Region5.Arena.y + Region5.TowerDist + Region5.TowerHalf + 2f * Region5.TowerWindRadius + 0.5f, Region5.CliffZ, "庭は台地の上");
        }

        [Test] // 空のにごり王：地面からのボールは届かず、塔の上からは届く
        public void King_SkyOnlyFromTower()
        {
            var t = T();
            float v = ToolRules.ThrowSpeed(t.Tool("ball"), 0), g = ToolRules.Gravity;
            float reach = v * v / (2f * g);
            Assert.Greater(BossNigoriOu.LowHeight - BossNigoriOu.CoreRadius, 1.1f + reach, "地面からは届かない");
            float dy = BossNigoriOu.LowHeight - (Region5.TowerHeight + 1.1f);
            float dx = Region5.TowerDist - Region5.TowerHalf - BossNigoriOu.LowLean;
            Assert.Greater(v * v * v * v - g * (g * dx * dx + 2f * dy * v * v), 0f, "塔の上からは届く");
            Assert.LessOrEqual(Region5.TowerDist - BossNigoriOu.LowLean, t.aim.range, "狙える距離");
        }

        [Test] // ①兵を呼ぶ → 兵がいる間は効かない → 兵が全滅で倒れこむ → ハンマー2回で②へ
        public void King_Phase1()
        {
            var b = new NigoriOuBrain();
            b.Step(0.02f, 30f, 0);
            Assert.AreEqual(NigoriOuState.Idle, b.State);
            b.Step(0.02f, 5f, 0);
            Assert.AreEqual(NigoriOuState.Guard, b.State);
            Assert.AreEqual(1, b.Summons);
            for (int i = 0; i < 100; i++) b.Step(0.02f, 5f, 2);
            Assert.AreEqual(NigoriOuState.Guard, b.State, "兵が残っている間は守っている");
            Assert.IsFalse(b.HammerHit());
            b.Step(0.02f, 5f, 0);
            Assert.AreEqual(NigoriOuState.Stunned, b.State);
            Assert.IsTrue(b.HammerHit());
            Assert.AreEqual(1, b.Phase);
            Assert.IsTrue(b.HammerHit());
            Assert.AreEqual(2, b.Phase);
            Assert.AreEqual(NigoriOuState.Retreat, b.State);
        }

        [Test] // 倒れこんでいる間に叩かなければ、また兵を呼ぶ
        public void King_Phase1_Resummon()
        {
            var b = new NigoriOuBrain();
            b.Step(0.02f, 5f, 0);
            for (int i = 0; i < 40; i++) b.Step(0.02f, 5f, 0);
            Assert.AreEqual(NigoriOuState.Stunned, b.State);
            for (int i = 0; i < 400 && b.State == NigoriOuState.Stunned; i++) b.Step(0.02f, 5f, 0);
            Assert.AreEqual(NigoriOuState.Guard, b.State);
            Assert.AreEqual(2, b.Summons);
        }

        [Test] // ②泥の波を3回 → 息切れの間だけハンマーが効く → 2回で③。波は跳べば越えられる
        public void King_Phase2()
        {
            var b = Phase2();
            int waves = 0;
            bool hitOnce = false, jumpClear = true;
            for (int i = 0; i < 2000 && b.State != NigoriOuState.Pant; i++)
            {
                b.Step(0.02f, 5f, 0);
                if (b.WaveNow) waves++;
                if (b.State != NigoriOuState.Pant) Assert.IsFalse(b.HammerHit());
                if (b.WaveRadius > 5f && b.WaveRadius < 6f) { hitOnce |= b.WaveHits(b.WaveRadius, 0f); jumpClear &= !b.WaveHits(b.WaveRadius, 1f); }
            }
            Assert.AreEqual(NigoriOuBrain.WavesPerPant, waves);
            Assert.IsTrue(hitOnce, "地面に立っていると波に当たる");
            Assert.IsTrue(jumpClear, "跳んでいれば越えられる");
            Assert.IsTrue(b.HammerHit());
            Assert.IsTrue(b.HammerHit());
            Assert.AreEqual(3, b.Phase);
            Assert.AreEqual(NigoriOuState.Rise, b.State);
        }

        [Test] // ③空：印 → 泥を3回 → 疲れて下りる。その間だけボールが効く。3回で倒れる
        public void King_Phase3()
        {
            var b = Phase2();
            for (int i = 0; i < 2000 && b.State != NigoriOuState.Pant; i++) b.Step(0.02f, 5f, 0);
            b.HammerHit(); b.HammerHit();
            int drops = 0;
            for (int i = 0; i < 3000 && b.State != NigoriOuState.Tired; i++)
            {
                b.Step(0.02f, 5f, 0);
                if (b.DropNow) drops++;
                if (b.State != NigoriOuState.Tired) Assert.IsFalse(b.BallHit());
            }
            Assert.AreEqual(NigoriOuBrain.DropsPerCycle, drops);
            Assert.IsTrue(b.BallHit());
            for (int i = 0; i < 40; i++) b.Step(0.02f, 5f, 0);
            Assert.AreEqual(NigoriOuState.Tired, b.State, "休みが残っていれば下りたまま");
            Assert.IsTrue(b.BallHit());
            for (int i = 0; i < 40; i++) b.Step(0.02f, 5f, 0);
            Assert.IsTrue(b.BallHit());
            Assert.AreEqual(NigoriOuState.Dying, b.State);
            bool died = false;
            for (int i = 0; i < 300; i++) { b.Step(0.02f, 5f, 0); died |= b.DiedNow; }
            Assert.IsTrue(died);
            Assert.AreEqual(NigoriOuState.Dead, b.State);
        }

        static NigoriOuBrain Phase2()
        {
            var b = new NigoriOuBrain();
            b.Step(0.02f, 5f, 0);
            for (int i = 0; i < 40; i++) b.Step(0.02f, 5f, 0);
            b.HammerHit(); b.HammerHit();
            return b;
        }

        [Test] // 遊んだ時間の表示
        public void PlayTime_Format()
        {
            Assert.AreEqual("0:00", RecordRules.PlayTime(0));
            Assert.AreEqual("2:05", RecordRules.PlayTime(125.7f));
            Assert.AreEqual("45:00", RecordRules.PlayTime(2700));
            Assert.AreEqual("1:02:03", RecordRules.PlayTime(3723));
        }

        [Test] // クリアしたことも保存される（古い保存では、まだ）
        public void Save_Cleared()
        {
            var p = new GameProgress { Cleared = true };
            var d = SaveCodec.Capture(p, 3, 0, null, TutorialStep.Done);
            var json = JsonUtility.ToJson(d);
            var back = new GameProgress();
            SaveCodec.Apply(JsonUtility.FromJson<SaveData>(json), back);
            Assert.IsTrue(back.Cleared);
            var old = new GameProgress();
            SaveCodec.Apply(JsonUtility.FromJson<SaveData>("{\"version\":1}"), old);
            Assert.IsFalse(old.Cleared);
        }

        [Test] // 火山への霧は、色の泉を4つすべて取り戻したときだけ開く
        public void Gate_NeedsAllFountains()
        {
            var g = new GameObject("gate").AddComponent<ProgressGate>();
            g.NeedFountain = ProgressGate.All;
            var p = new GameProgress();
            foreach (var f in new[] { "green", "pink", "yellow" }) p.RestoreFountain(f);
            Assert.IsFalse(g.Satisfied(p));
            p.RestoreFountain("blue");
            Assert.IsTrue(g.Satisfied(p));
            g.NeedFountain = "green";
            Assert.IsTrue(g.Satisfied(p));
            Object.DestroyImmediate(g.gameObject);
        }
    }
}
