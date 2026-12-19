using System.IO;
using Nendo.Core;
using Nendo.Game;
using NUnit.Framework;
using UnityEngine;

namespace Nendo.Tests
{
    /// <summary>T-202：地方3 おもちゃの町の形と、ブリキ将軍・動く積み木の決まり。</summary>
    public class Region3RulesTests
    {
        static Tuning T() => JsonUtility.FromJson<Tuning>(File.ReadAllText(Path.Combine(Application.dataPath, "_Project/Resources/tuning.json")));

        [Test] // おもちゃ箱の溝は跳んでは越えられない。動く積み木は両岸に届く。時計台の段は、中のはしごの長さ以下。囲いは跳び越せない
        public void Shapes()
        {
            var t = T();
            float v = Mathf.Sqrt(2f * 9.81f * t.player.jumpHeight);
            float jump = t.player.walkSpeed * 2f * v / 9.81f;
            Assert.Greater(Region3.TrenchHalf * 2f, jump + 1f, "溝は跳んで越えられない");
            Assert.Greater(Region3.BlockReach + 1.2f, Region3.TrenchHalf + 0.6f, "積み木は岸まで来る（端が岸にかかる）");
            Assert.LessOrEqual(Region3.TowerStep, ToolRules.PlaceLength(t.Tool("ladder"), 1), "時計台は中のはしごで1段ずつ登れる");
            Assert.Greater(Region3.TowerStep, t.player.jumpHeight + 0.5f, "跳んでは登れない");
            Assert.Greater(2.2f, t.player.jumpHeight + 0.5f, "囲いの壁は跳び越せない");
            Assert.Less(Region3.ShieldMold.x, Region3.Half, "盾の型は入口のそば");
            Assert.Greater(Region3.ShieldMold.x, Region3.TrenchX + Region3.TrenchHalf, "盾の型は溝を渡る前");
            Assert.That(Region3.Fountain.x, Is.InRange(Region3.ArenaX0, Region3.ArenaX1));
            Assert.That(Region3.Fountain.y, Is.InRange(Region3.ArenaZ0, Region3.ArenaZ1));
        }

        [Test] // 動く積み木：端で止まって、行って、止まって、戻る
        public void MovingBlock_Path()
        {
            var go = new GameObject("mb");
            var mb = go.AddComponent<MovingBlock>();
            mb.A = Vector3.zero; mb.B = new Vector3(10, 0, 0); mb.TravelSeconds = 3f; mb.PauseSeconds = 1f;
            Assert.AreEqual(0f, mb.PositionAt(0.5f).x, 1e-4f, "はじめは A で止まっている");
            Assert.AreEqual(5f, mb.PositionAt(1f + 1.5f).x, 1e-3f, "半分の時間で、まん中");
            Assert.AreEqual(10f, mb.PositionAt(4.5f).x, 1e-4f, "B で止まる");
            Assert.AreEqual(0f, mb.PositionAt(mb.Cycle + 0.2f).x, 1e-4f, "一周して A");
            Object.DestroyImmediate(go);
        }

        [Test] // ブリキ将軍：ねらう → 突進。壁にぶつかると目を回し、その間だけゼンマイが効く。3回で倒れる。ぶつからなければ少し止まるだけ
        public void Buriki_CrashAndWin()
        {
            var b = new BurikiBrain();
            b.Step(0.02f, 30f);
            Assert.AreEqual(BurikiState.Idle, b.State);
            bool started = false;
            for (int i = 0; i < 200 && !b.Charging; i++) { b.Step(0.02f, 10f); started |= b.ChargeStartNow; }
            Assert.IsTrue(b.Charging && started);
            Assert.IsFalse(b.KeyHit(), "突進中は効かない");
            for (int i = 0; i < 200 && b.Charging; i++) b.Step(0.02f, 10f);
            Assert.AreEqual(BurikiState.Halt, b.State, "ぶつからずに巻きがなくなると、少し止まる");
            Assert.IsFalse(b.KeyHit(), "止まっているだけでは効かない");
            for (int i = 0; i < 300 && !b.Charging; i++) b.Step(0.02f, 10f);
            b.Crash();
            Assert.AreEqual(BurikiState.Stunned, b.State);
            Assert.IsTrue(b.KeyHit()); Assert.IsTrue(b.KeyHit()); Assert.IsTrue(b.KeyHit());
            Assert.AreEqual(BurikiState.Dying, b.State);
        }

        [Test] // 目を回している間に叩かなければ、起きてまた突進する
        public void Buriki_RecoversFromStun()
        {
            var b = new BurikiBrain();
            for (int i = 0; i < 200 && !b.Charging; i++) b.Step(0.02f, 10f);
            b.Crash();
            for (int i = 0; i < 400 && b.State != BurikiState.Aim; i++) b.Step(0.02f, 10f);
            Assert.AreEqual(BurikiState.Aim, b.State);
            Assert.AreEqual(1, b.Crashes);
        }
    }
}
