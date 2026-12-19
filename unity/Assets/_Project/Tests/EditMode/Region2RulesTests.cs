using System.IO;
using Nendo.Core;
using Nendo.Game;
using NUnit.Framework;
using UnityEngine;

namespace Nendo.Tests
{
    /// <summary>T-201：地方2 お菓子の丘の形と、綿あめ巨人の決まり。</summary>
    public class Region2RulesTests
    {
        static Tuning T() => JsonUtility.FromJson<Tuning>(File.ReadAllText(Path.Combine(Application.dataPath, "_Project/Resources/tuning.json")));

        [Test] // チョコの川は跳んでは越えられないが、中の板（3m）と小さな跳びで渡れる
        public void ChocolateRiver_NeedsBoard()
        {
            var t = T();
            float v = Mathf.Sqrt(2f * 9.81f * t.player.jumpHeight);
            float jump = t.player.walkSpeed * 2f * v / 9.81f;          // 同じ高さに戻るまでに進む距離
            // 沈む所（地面が チョコの面 −0.2m より下）の幅
            float y = Region2.ChocolateSurface - 0.2f;
            float edge = 0;
            for (float d = 0; d < 5f; d += 0.01f) if (Region2.Height(Region2.CenterX + Region2.RiverX + d, Region2.CenterZ + 6f) < y) edge = d;
            float gap = edge * 2f;
            Assert.Greater(gap, jump + 0.3f, $"川（{gap:F1}m）は跳ぶ（{jump:F1}m）だけでは越えられない");
            float boardM = ToolRules.PlaceLength(t.Tool("board"), 1);
            Assert.Less(gap, 0.45f + boardM + jump - 0.5f, "中の板の先から跳べば届く");
        }

        [Test] // 高台とゼリーの穴は、跳ねるゼリーで越えられる。色の泉・粘土の泉3・しずく5 は高台の上
        public void Plateau_And_Pit_ByJelly()
        {
            Assert.Greater(Region2.JellyBounceHeight, Region2.PlateauHeight + 0.5f);
            Assert.Greater(Region2.JellyBounceHeight, Region2.PitDepth + 0.5f);
            Assert.IsTrue(Region2.OnPlateau(Region2.Fountain.x, Region2.Fountain.y));
            Assert.IsTrue(Region2.OnPlateau(Region2.Springs[2].x, Region2.Springs[2].y));
            Assert.IsTrue(Region2.OnPlateau(Region2.Drops[4].x, Region2.Drops[4].y));
            Assert.IsTrue(Region2.OnPlateau(Region2.BossSpot.x, Region2.BossSpot.y));
            Assert.IsFalse(Region2.OnPlateau(Region2.BoardMold.x, Region2.BoardMold.y), "板の型は入口（川の手前）");
            Assert.Less(Region2.BoardMold.x, Region2.RiverX - Region2.RiverHalf, "板の型は川を渡る前に取れる");
            var pit = Region2.World(Region2.Pit);
            Assert.Less(pit.y, Region2.Base - Region2.PitDepth + 0.6f, "ゼリーの穴は深い");
            Assert.AreEqual(5, Region2.Drops.Length);
            Assert.AreEqual(3, Region2.Springs.Length);
        }

        [Test] // 綿あめ巨人：気づく → 3回投げる → 口を開ける。口が開いている時だけボールが効く。3回で倒れる
        public void Wataame_CycleAndWin()
        {
            var b = new WataameBrain();
            b.Step(0.02f, 40f);
            Assert.AreEqual(WataameState.Idle, b.State);
            Assert.IsFalse(b.MouthHit(), "口が閉じている");
            int throws = 0;
            for (int i = 0; i < 2000 && b.State != WataameState.Gape; i++) { b.Step(0.02f, 10f); if (b.ThrowNow) throws++; }
            Assert.AreEqual(WataameState.Gape, b.State);
            Assert.AreEqual(WataameBrain.ThrowsPerCycle, throws, "3回投げてから口を開ける");
            Assert.IsTrue(b.MouthHit());
            Assert.AreEqual(WataameState.Hurt, b.State, "当たると口を閉じて痛がる");
            Assert.IsFalse(b.MouthHit(), "痛がっている間は数えない");
            for (int hit = 2; hit <= 3; hit++)
            {
                for (int i = 0; i < 2000 && b.State != WataameState.Gape; i++) b.Step(0.02f, 10f);
                Assert.IsTrue(b.MouthHit());
            }
            Assert.AreEqual(WataameState.Dying, b.State);
            bool died = false;
            for (int i = 0; i < 200; i++) { b.Step(0.02f, 10f); died |= b.DiedNow; }
            Assert.IsTrue(died);
            Assert.AreEqual(WataameState.Dead, b.State);
        }

        [Test] // 口を開けている間に当てなければ、閉じてまた投げ始める
        public void Wataame_GapeTimesOut()
        {
            var b = new WataameBrain();
            for (int i = 0; i < 2000 && b.State != WataameState.Gape; i++) b.Step(0.02f, 10f);
            for (int i = 0; i < 200 && b.State == WataameState.Gape; i++) b.Step(0.02f, 10f);
            Assert.AreEqual(WataameState.Stand, b.State);
            Assert.AreEqual(0, b.MouthHits);
        }
    }
}
