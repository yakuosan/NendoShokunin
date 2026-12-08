using NUnit.Framework;
using Nendo.Core;

namespace Nendo.Tests
{
    /// <summary>T-110：泉の番人でか兵の決まり（設計 6.4）。</summary>
    public class DekaheiBrainTests
    {
        const float Dt = 0.02f;

        static void Run(DekaheiBrain b, float seconds, float dist, bool onTop = false)
        {
            int n = (int)System.Math.Round(seconds / Dt);
            for (int i = 0; i < n; i++) b.Step(Dt, dist, onTop);
        }

        [Test] // 近づくと動き出し、立つ → ため（1秒）→ たたく → 腕が刺さる（5秒）→ 抜く → 立つ をくり返す
        public void Cycle_Stand_Windup_Slam_Stuck_PullOut()
        {
            var b = new DekaheiBrain();
            Run(b, 0.5f, 30f);
            Assert.AreEqual(BossState.Idle, b.State, "遠いうちは動かない");
            Run(b, 0.02f, 10f);
            Assert.AreEqual(BossState.Stand, b.State);
            Run(b, DekaheiBrain.StandSeconds, 10f);
            Assert.AreEqual(BossState.Windup, b.State);
            Run(b, DekaheiBrain.WindupSeconds - 0.04f, 10f);
            Assert.AreEqual(0, b.Slams, "ための間はたたかない");
            Run(b, 0.04f, 10f);
            Assert.AreEqual(1, b.Slams);
            Assert.AreEqual(BossState.Slam, b.State);
            Run(b, DekaheiBrain.SlamSeconds, 10f);
            Assert.AreEqual(BossState.Stuck, b.State);
            Run(b, DekaheiBrain.StuckSeconds, 10f);
            Assert.AreEqual(BossState.PullOut, b.State);
            Run(b, DekaheiBrain.PullOutSeconds, 10f);
            Assert.AreEqual(BossState.Stand, b.State);
        }

        static DekaheiBrain AtSlam()
        {
            var b = new DekaheiBrain();
            Run(b, 0.02f, 10f);
            Run(b, DekaheiBrain.StandSeconds + DekaheiBrain.WindupSeconds, 10f);
            Assert.AreEqual(BossState.Slam, b.State);
            return b;
        }

        [Test] // 波は輪になって広がり、地面にいると1回だけ当たる。ジャンプ中は越える。足もとは安全
        public void Wave_HitsOnGround_JumpClears_FeetSafe()
        {
            var b = AtSlam();
            float r = b.WaveRadius;
            Assert.AreEqual(DekaheiBrain.WaveStartRadius, r, 0.13f);
            Run(b, 0.5f, 10f);
            Assert.AreEqual(r + DekaheiBrain.WaveSpeed * 0.5f, b.WaveRadius, 0.15f, "6 m/秒で広がる");
            Assert.IsFalse(b.WaveHits(b.WaveRadius, 0.6f), "跳んでいれば越える");
            Assert.IsFalse(b.WaveHits(1.5f, 0f), "足もとは安全");
            Assert.IsTrue(b.WaveHits(b.WaveRadius + 0.3f, 0.05f), "地面にいると当たる");
            Assert.IsFalse(b.WaveHits(b.WaveRadius, 0.05f), "1つの波で当たるのは1回");
            Run(b, 3f, 10f);
            Assert.Less(b.WaveRadius, 0f, "遠くまで広がると消える");
        }

        [Test] // 頭は、腕が刺さっている間だけ数える。3回で倒れて、粘土になる
        public void Head_CountsOnlyWhileStuck_ThreeToWin()
        {
            var b = new DekaheiBrain();
            Run(b, 0.04f, 10f);
            Assert.IsFalse(b.TakeHeadHit(), "立っている間ははじかれる");
            b = AtSlam();
            Assert.IsFalse(b.TakeHeadHit(), "たたいている途中ははじかれる");
            Run(b, DekaheiBrain.SlamSeconds, 10f);
            Assert.IsTrue(b.TakeHeadHit());
            Assert.IsTrue(b.TakeHeadHit());
            Assert.IsTrue(b.Alive);
            Assert.IsTrue(b.TakeHeadHit());
            Assert.AreEqual(BossState.Dying, b.State);
            Assert.Less(b.WaveRadius, 0f);
            bool clay = false;
            for (int i = 0; i < 100; i++) { b.Step(Dt, 10f, false); clay |= b.BecameClayNow; }
            Assert.IsTrue(clay);
            Assert.AreEqual(BossState.Dead, b.State);
        }

        [Test] // ためが始まったとき肩に乗っていると、ふり落とされる
        public void OnTop_AtWindup_Shaken()
        {
            var b = new DekaheiBrain();
            Run(b, 0.02f, 1f, true);
            bool shake = false;
            for (int i = 0; i < 150; i++) { b.Step(Dt, 1f, true); shake |= b.ShakeNow; }
            Assert.IsTrue(shake);
            var c = new DekaheiBrain();
            shake = false;
            for (int i = 0; i < 150; i++) { c.Step(Dt, 1f, false); shake |= c.ShakeNow; }
            Assert.IsFalse(shake);
        }
    }
}
