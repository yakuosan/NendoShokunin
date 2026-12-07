using NUnit.Framework;
using Nendo.Core;

namespace Nendo.Tests
{
    public class PlayerHealthTests
    {
        static PlayerTuning P() => new PlayerTuning { hearts = 3, invincibleSeconds = 1.0f, staggerSeconds = 0.6f };
        const float Dt = 0.02f;
        static void Run(PlayerHealthLogic h, float s, ref int respawns)
        {
            int n = (int)System.Math.Round(s / Dt);
            for (int i = 0; i < n; i++) { h.Step(Dt); if (h.RespawnNow) respawns++; }
        }

        [Test] // R-COMBAT-03：攻撃でハートが1つ減り、0.6秒よろけ、1秒は無敵
        public void Hurt_Staggers_ThenInvincible()
        {
            var h = new PlayerHealthLogic(P());
            int r = 0;
            Assert.IsTrue(h.Hurt(1));
            Assert.AreEqual(2, h.Hearts);
            Assert.AreEqual(PlayerLife.Stagger, h.Life);
            Assert.IsFalse(h.CanAct);
            Assert.IsFalse(h.Hurt(1), "無敵の間は効かない");
            Run(h, 0.6f, ref r);
            Assert.AreEqual(PlayerLife.Ok, h.Life);
            Assert.IsFalse(h.Hurt(1), "まだ無敵");
            Run(h, 0.4f, ref r);
            Assert.IsTrue(h.Hurt(1));
            Assert.AreEqual(1, h.Hearts);
        }

        [Test] // R-COMBAT-04：ハート0で、べちゃっとつぶれ、1.5秒で復活。ハートは元に戻る（1回だけ）
        public void ZeroHearts_Down_ThenRespawnOnce()
        {
            var h = new PlayerHealthLogic(P());
            int r = 0;
            for (int i = 0; i < 3; i++) { Assert.IsTrue(h.Hurt(1)); if (i < 2) Run(h, 1.0f, ref r); } // 3回目のあとは待たない
            Assert.AreEqual(PlayerLife.Down, h.Life);
            Assert.AreEqual(0, h.Hearts);
            Assert.IsFalse(h.Hurt(1), "つぶれている間は効かない");
            Run(h, 1.48f, ref r);
            Assert.AreEqual(0, r);
            Run(h, 0.04f, ref r);
            Assert.AreEqual(1, r);
            Assert.AreEqual(3, h.Hearts);
            Assert.AreEqual(PlayerLife.Ok, h.Life);
            Assert.Greater(h.Invincible, 0f, "復活してすぐはやられない");
            Run(h, 3f, ref r);
            Assert.AreEqual(1, r);
            Assert.AreEqual(1, h.Downs);
        }

        [Test] // R-COMBAT-04：落ちても、同じようにつぶれて復活する
        public void Fall_GoesDown()
        {
            var h = new PlayerHealthLogic(P());
            int r = 0;
            h.Fell();
            Assert.AreEqual(PlayerLife.Down, h.Life);
            Assert.AreEqual(3, h.Hearts, "落ちてもハートは減らない");
            Run(h, 1.52f, ref r);
            Assert.AreEqual(1, r);
        }
    }
}
