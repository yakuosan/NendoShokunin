using NUnit.Framework;
using Nendo.Core;

namespace Nendo.Tests
{
    public class TumbleTests
    {
        static PlayerTuning P() => new PlayerTuning { hearts = 3, invincibleSeconds = 1f, staggerSeconds = 0.6f, tumbleImpulse = 8f };

        [Test] // 設計 3.3：速さの変化が 8 m/秒以上で転ぶ。それより小さいと転ばない
        public void Impact_Threshold()
        {
            var h = new PlayerHealthLogic(P());
            Assert.IsFalse(h.Impact(7.9f));
            Assert.AreEqual(PlayerLife.Ok, h.Life);
            Assert.IsTrue(h.Impact(8f));
            Assert.AreEqual(PlayerLife.Tumble, h.Life);
            Assert.IsFalse(h.CanAct);
            Assert.IsFalse(h.Impact(20f), "転んでいる間は重ねて転ばない");
            Assert.AreEqual(1, h.Tumbles);
        }

        [Test] // 設計 3.1：1.2秒で起き上がる。転んでいる間に攻撃されるとハートは減るが、転んだまま
        public void Tumble_LastsAndHurtKeepsTumble()
        {
            var h = new PlayerHealthLogic(P());
            h.Impact(9f);
            for (int i = 0; i < 30; i++) h.Step(0.02f);
            Assert.IsTrue(h.Hurt(1));
            Assert.AreEqual(2, h.Hearts);
            Assert.AreEqual(PlayerLife.Tumble, h.Life);
            for (int i = 0; i < 30; i++) h.Step(0.02f);
            Assert.AreEqual(PlayerLife.Ok, h.Life);
        }
    }
}
