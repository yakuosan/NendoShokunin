using Nendo.Core;
using NUnit.Framework;

namespace Nendo.Tests
{
    /// <summary>T-206：かたぶつ・どろなげ・いろすいの決まり（設計 6.2）。</summary>
    public class EnemyKindsTests
    {
        [Test] // かたぶつ：正面 120° は防ぐ。横と後ろは効く。大きい道具なら正面でも盾が割れ、割れたら防げない
        public void Katabutsu_Shield()
        {
            Assert.AreEqual(EnemyKinds.ShieldResult.Blocked, EnemyKinds.Katabutsu(0f, 2, false));
            Assert.AreEqual(EnemyKinds.ShieldResult.Blocked, EnemyKinds.Katabutsu(59f, 1, false));
            Assert.AreEqual(EnemyKinds.ShieldResult.Hit, EnemyKinds.Katabutsu(61f, 1, false), "横");
            Assert.AreEqual(EnemyKinds.ShieldResult.Hit, EnemyKinds.Katabutsu(180f, 2, false), "後ろ");
            Assert.AreEqual(EnemyKinds.ShieldResult.Broken, EnemyKinds.Katabutsu(0f, 3, false), "大のハンマー");
            Assert.AreEqual(EnemyKinds.ShieldResult.Hit, EnemyKinds.Katabutsu(0f, 1, true), "割れたら防げない");
        }

        [Test] // どろなげ：8m より近いと下がり、投げられる距離の内側で止まり、遠いと近づく
        public void Doronage_Distance()
        {
            Assert.AreEqual(-1, EnemyKinds.DoronageMove(5f));
            Assert.AreEqual(0, EnemyKinds.DoronageMove(9f));
            Assert.AreEqual(1, EnemyKinds.DoronageMove(13f));
            Assert.Less(EnemyKinds.KeepRange, 14f, "止まる所から泥の玉が届く");
        }

        [Test] // いろすい：吸うのは 3秒（その間に逃げられる）。飛ぶのはいろすいだけ。粘土は 20 減る（ない分は減らない）
        public void Irosui_Drain()
        {
            Assert.AreEqual(3f, EnemyKinds.AttackSeconds("irosui"));
            Assert.AreEqual(EnemyBrain.AttackSeconds, EnemyKinds.AttackSeconds("nigori"));
            Assert.IsTrue(EnemyKinds.Flies("irosui"));
            Assert.IsFalse(EnemyKinds.Flies("doronage"));
            var g = new ClayGauge(new ClayTuning { max = 100, sizeCost = new[] { 20, 40, 60 } }, 30);
            Assert.AreEqual(20, g.Drain(EnemyKinds.DrainClay));
            Assert.AreEqual(10, g.Amount);
            Assert.AreEqual(10, g.Drain(EnemyKinds.DrainClay));
            Assert.AreEqual(0, g.Amount);
        }
    }
}
