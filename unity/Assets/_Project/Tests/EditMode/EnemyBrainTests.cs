using System.IO;
using NUnit.Framework;
using Nendo.Core;
using UnityEngine;

namespace Nendo.Tests
{
    public class EnemyBrainTests
    {
        static EnemyTuning Nigori() => new EnemyTuning
        {
            id = "nigori", hp = 3, speed = 2.5f, attackRange = 1.6f, damage = 1, clayDrop = 10,
            windupSeconds = 0.6f, recoverSeconds = 0.8f, noticeRange = 10, giveUpRange = 16
        };
        const float Dt = 0.02f;

        static void Run(EnemyBrain b, float seconds, float dist, AttackTokens tk, ref int fires)
        {
            int n = (int)System.Math.Round(seconds / Dt);
            for (int i = 0; i < n; i++)
            {
                b.Step(Dt, dist, tk.TryTake, tk.Give);
                if (b.AttackFiresNow) fires++;
            }
        }

        [Test] // 設計 6.1：近づくと追い、攻撃の前に必ず 0.6秒の「ため」がある
        public void Notices_Chases_WindsUpBeforeAttack()
        {
            var b = new EnemyBrain(Nigori());
            var tk = new AttackTokens();
            int fires = 0;
            Run(b, 0.1f, 12f, tk, ref fires);
            Assert.AreEqual(EnemyState.Wander, b.State);
            Run(b, 0.02f, 9f, tk, ref fires);
            Assert.AreEqual(EnemyState.Chase, b.State);
            Run(b, 0.02f, 1.5f, tk, ref fires);
            Assert.AreEqual(EnemyState.Windup, b.State);
            Run(b, 0.56f, 1.5f, tk, ref fires);
            Assert.AreEqual(0, fires, "ため 0.6秒の間は攻撃しない");
            Run(b, 0.04f, 1.5f, tk, ref fires);
            Assert.AreEqual(1, fires);
            Assert.AreEqual(EnemyState.Attack, b.State);
            Run(b, EnemyBrain.AttackSeconds + 0.02f, 1.5f, tk, ref fires);
            Assert.AreEqual(EnemyState.Recover, b.State);
            Run(b, 0.8f, 5f, tk, ref fires); // 主人公が離れた（すぐ次の攻撃に入らない）
            Assert.AreEqual(EnemyState.Chase, b.State);
            Assert.AreEqual(0, tk.InUse, "すきが終わると順番を返す");
        }

        [Test] // 遠くへ離れると、あきらめてうろうろに戻る
        public void GivesUp_WhenFar()
        {
            var b = new EnemyBrain(Nigori());
            var tk = new AttackTokens();
            int f = 0;
            Run(b, 0.02f, 5f, tk, ref f);
            Assert.AreEqual(EnemyState.Chase, b.State);
            Run(b, 0.02f, 17f, tk, ref f);
            Assert.AreEqual(EnemyState.Wander, b.State);
        }

        [Test] // 設計 6.1：同時に攻撃できるのは2体まで。3体目は待つ
        public void OnlyTwoAttackersAtOnce()
        {
            var tk = new AttackTokens();
            var bs = new[] { new EnemyBrain(Nigori()), new EnemyBrain(Nigori()), new EnemyBrain(Nigori()) };
            int f = 0;
            foreach (var b in bs) Run(b, 0.04f, 1.2f, tk, ref f);
            Assert.AreEqual(EnemyState.Windup, bs[0].State);
            Assert.AreEqual(EnemyState.Windup, bs[1].State);
            Assert.AreEqual(EnemyState.Wait, bs[2].State);
            bs[0].TakeHit(1, tk.Give); // 当たると順番を返す
            Run(bs[2], 0.02f, 1.2f, tk, ref f);
            Assert.AreEqual(EnemyState.Windup, bs[2].State);
        }

        [Test] // 当たると、ためが取り消される。体力 0 で、ぺたん → 0.5秒で粘土になる（1回だけ）
        public void Hit_CancelsWindup_AndDeathBecomesClayOnce()
        {
            var b = new EnemyBrain(Nigori());
            var tk = new AttackTokens();
            int f = 0;
            Run(b, 0.04f, 1.2f, tk, ref f);
            Assert.AreEqual(EnemyState.Windup, b.State);
            Assert.IsFalse(b.TakeHit(1, tk.Give));
            Assert.AreEqual(EnemyState.Stagger, b.State);
            Assert.AreEqual(2, b.Hp);
            Assert.IsTrue(b.TakeHit(2, tk.Give));
            Assert.AreEqual(EnemyState.Dying, b.State);
            Assert.IsFalse(b.Alive);
            Assert.IsFalse(b.TakeHit(5, tk.Give), "倒れたあとは当たらない");
            int clay = 0;
            for (int i = 0; i < 40; i++) { b.Step(Dt, 1f, tk.TryTake, tk.Give); if (b.BecameClayNow) clay++; }
            Assert.AreEqual(1, clay);
            Assert.AreEqual(EnemyState.Dead, b.State);
            Assert.AreEqual(0, tk.InUse);
        }

        [Test] // T-109、設計 6.2：にごり兵とどろっこの数値は表（tuning.json）のとおり
        public void NigoriAndDorokko_NumbersFromTable()
        {
            var t = JsonUtility.FromJson<Tuning>(File.ReadAllText(Path.Combine(Application.dataPath, "_Project/Resources/tuning.json")));
            var n = t.Enemy("nigori");
            Assert.AreEqual((3, 2.5f, 1.6f, 1, 10), (n.hp, n.speed, n.attackRange, n.damage, n.clayDrop));
            var d = t.Enemy("dorokko");
            Assert.AreEqual((1, 3.5f, 1, 5), (d.hp, d.speed, d.damage, d.clayDrop));
            Assert.Greater(d.speed, n.speed, "どろっこは、にごり兵より速い");
            Assert.AreEqual(0.6f, d.windupSeconds, 1e-6f, "どろっこにも 0.6秒のため");
        }

        [Test] // どろっこは体力 1：1回当たるとつぶれ始める
        public void Dorokko_OneHitSquashes()
        {
            var b = new EnemyBrain(new EnemyTuning
            {
                id = "dorokko", hp = 1, speed = 3.5f, attackRange = 1.0f, damage = 1, clayDrop = 5,
                windupSeconds = 0.6f, recoverSeconds = 0.8f, noticeRange = 10, giveUpRange = 16
            });
            Assert.IsTrue(b.TakeHit(1, null));
            Assert.AreEqual(EnemyState.Dying, b.State);
        }
    }
}
