using System.IO;
using Nendo.Core;
using Nendo.Game;
using NUnit.Framework;
using UnityEngine;

namespace Nendo.Tests
{
    /// <summary>T-203：地方4 雲の上の形と、雷雲・上昇気流の決まり。</summary>
    public class Region4RulesTests
    {
        static Tuning T() => JsonUtility.FromJson<Tuning>(File.ReadAllText(Path.Combine(Application.dataPath, "_Project/Resources/tuning.json")));

        [Test] // 雲の切れ間は跳んで越えられず、浮かぶ足場なら渡れる。雲の壁は、はしご・ばね・跳びでは越えられない（かさと風だけ）
        public void Shapes()
        {
            var t = T();
            float v = Mathf.Sqrt(2f * 9.81f * t.player.jumpHeight);
            float jump = t.player.walkSpeed * 2f * v / 9.81f;
            Assert.Greater(Region4.GapHalf * 2f, jump + 1f, "切れ間は跳んで越えられない");
            // 足場どうし・岸との間は、跳べる長さ
            float south = Region4.GapZ + Region4.GapHalf + 0.6f, north = Region4.GapZ - Region4.GapHalf - 0.6f, h = Region4.StepSize * 0.5f;
            Assert.Less(south - (Region4.Steps[0].z + h), jump - 1f, "岸 → 足場1");
            Assert.Less((Region4.Steps[0].z - h) - (Region4.Steps[1].z + h), jump - 1f, "足場1 → 足場2");
            Assert.Less((Region4.Steps[1].z - h) - north, jump - 1f, "足場2 → 向こう岸");
            Assert.Less(Region4.Steps[1].y, t.player.jumpHeight - 0.3f, "足場は跳んで乗れる高さ");
            float ladder = ToolRules.PlaceLength(t.Tool("ladder"), 2);
            float spring = (float)t.Tool("spring").value[2];
            Assert.Greater(Region4.CloudWallHeight, ladder + 1.5f, "大きいはしごでも届かない");
            Assert.Greater(Region4.CloudWallHeight, spring + t.player.jumpHeight + 0.5f, "大きいばねでも届かない");
            Assert.Greater(Region4.TowerHeight, ladder + 1f, "雲の塔も、はしごでは登れない");
            Assert.Greater(Region4.UmbrellaMold.y, Region4.GapZ + Region4.GapHalf, "かさの型は切れ間の手前");
            Assert.Greater(Region4.Springs[1].y, Region4.CloudWallZ1, "粘土の泉2 は壁の手前");
            Assert.Less(Region4.Springs[2].y, Region4.CloudWallZ0, "粘土の泉3 は壁の向こう");
        }

        [Test] // 雷雲：地面から投げたボールは、下りてきても届かない。雲の塔の上からなら届く
        public void Raiun_OnlyFromTower()
        {
            var t = T();
            float v = ToolRules.ThrowSpeed(t.Tool("ball"), 0);
            float reach = v * v / (2f * ToolRules.Gravity);           // まっすぐ上へ投げた高さ
            float hand = 1.1f;
            Assert.Greater(BossRaiun.LowHeight - BossRaiun.CoreRadius, hand + reach, "地面からは、いちばん高く投げても届かない");
            float dy = BossRaiun.LowHeight - (Region4.TowerHeight + hand);
            float dx = Region4.TowerDist - Region4.TowerHalf;      // 塔の内側の端から
            float a = AutoAimRules.ThrowAngleTo(v, dx, dy, ToolRules.Gravity);
            float g = ToolRules.Gravity;
            Assert.Greater(v * v * v * v - g * (g * dx * dx + 2f * dy * v * v), 0f, "塔の上からは届く角度がある");
            Assert.AreNotEqual(45f, a);
            Assert.LessOrEqual(Region4.TowerDist, t.aim.range, "狙える距離");
        }

        [Test] // 雷雲：回る → 印 → 雷 を3回、そのあと疲れて下りる。疲れている間だけ中心が効く。痛がったあと、休みが残っていればまた疲れた状態。5回で倒れる
        public void Raiun_CycleAndWin()
        {
            var b = new RaiunBrain();
            b.Step(0.02f, 40f);
            Assert.AreEqual(RaiunState.Idle, b.State);
            int aims = 0, strikes = 0;
            for (int i = 0; i < 2000 && b.State != RaiunState.Tired; i++)
            {
                b.Step(0.02f, 5f);
                if (b.AimNow) aims++;
                if (b.StrikeNow) { strikes++; Assert.AreEqual(aims, strikes, "印を出してから落とす"); }
                if (b.State != RaiunState.Tired) Assert.IsFalse(b.CoreHit(), "疲れていない間は効かない");
            }
            Assert.AreEqual(RaiunState.Tired, b.State);
            Assert.AreEqual(RaiunBrain.StrikesPerCycle, strikes);
            Assert.IsTrue(b.Vulnerable);
            Assert.IsTrue(b.CoreHit());
            Assert.AreEqual(RaiunState.Hurt, b.State);
            for (int i = 0; i < 60; i++) b.Step(0.02f, 5f);
            Assert.AreEqual(RaiunState.Tired, b.State, "休みが残っていれば、また下りたまま");
            for (int i = 0; i < 4; i++) { Assert.IsTrue(b.CoreHit()); for (int k = 0; k < 40 && b.State == RaiunState.Hurt; k++) b.Step(0.02f, 5f); }
            Assert.AreEqual(RaiunState.Dying, b.State);
            for (int i = 0; i < 200 && b.State != RaiunState.Dead; i++) b.Step(0.02f, 5f);
            Assert.AreEqual(RaiunState.Dead, b.State);
        }

        [Test] // 休みが終わると、また空へ戻って雷を落とす
        public void Raiun_RestEnds()
        {
            var b = new RaiunBrain();
            for (int i = 0; i < 2000 && b.State != RaiunState.Tired; i++) b.Step(0.02f, 5f);
            for (int i = 0; i < 2000 && b.State == RaiunState.Tired; i++) b.Step(0.02f, 5f);
            Assert.AreEqual(RaiunState.Drift, b.State);
            Assert.AreEqual(1, b.Rests);
            Assert.AreEqual(0f, b.RestLeft, 1e-4f);
        }

        [Test] // 上昇気流：円の中だけ。上の端に近いほど弱く、上の端で 0
        public void Wind_Lift()
        {
            var g = new GameObject("wind");
            var w = g.AddComponent<WindColumn>();
            w.Radius = 1.5f; w.BottomY = 0f; w.TopY = 8f;
            Assert.AreEqual(WindColumn.LiftSpeed, w.LiftHere(new Vector3(0.5f, 2f, 0)), 1e-4f);
            Assert.AreEqual(0f, w.LiftHere(new Vector3(2f, 2f, 0)), 1e-4f, "円の外");
            Assert.AreEqual(0f, w.LiftHere(new Vector3(0, 8f, 0)), 1e-4f, "上の端");
            Assert.That(w.LiftHere(new Vector3(0, 7.4f, 0)), Is.InRange(0.1f, WindColumn.LiftSpeed - 0.1f), "上の端の手前は弱い");
            Assert.AreEqual(0f, w.LiftHere(new Vector3(0, 9f, 0)), 1e-4f, "上の端より上");
            Object.DestroyImmediate(g);
        }
    }
}
