using System.Collections.Generic;
using NUnit.Framework;
using Nendo.Core;
using UnityEngine;
using C = Nendo.Core.AutoAimRules.Candidate;

namespace Nendo.Tests
{
    public class AutoAimTests
    {
        static readonly AimTuning T = new AimTuning { range = 12, halfAngleDeg = 35 };

        static C At(float deg, float dist, bool alive = true)
        {
            float r = deg * Mathf.Deg2Rad;
            return new C(Mathf.Sin(r) * dist, Mathf.Cos(r) * dist, alive);
        }

        [Test] // R-INPUT-01：12m 以内、左右 35° 以内で、いちばん近い相手
        public void Picks_NearestInsideCone()
        {
            var cs = new List<C> { At(0, 10), At(20, 5), At(-30, 7) };
            Assert.AreEqual(1, AutoAimRules.Pick(0, 0, 0, cs, T));
        }

        [Test]
        public void Ignores_OutOfRange_OutOfAngle_AndDead()
        {
            Assert.AreEqual(-1, AutoAimRules.Pick(0, 0, 0, new List<C> { At(0, 12.5f) }, T), "12m より遠い");
            Assert.AreEqual(-1, AutoAimRules.Pick(0, 0, 0, new List<C> { At(40, 3) }, T), "35° より外");
            Assert.AreEqual(0, AutoAimRules.Pick(0, 0, 0, new List<C> { At(34, 3) }, T), "35° の内側");
            Assert.AreEqual(-1, AutoAimRules.Pick(0, 0, 0, new List<C> { At(0, 3, false) }, T), "倒れた相手");
            Assert.AreEqual(-1, AutoAimRules.Pick(0, 0, 0, new List<C> { At(180, 2) }, T), "後ろ");
        }

        [Test] // カメラの向き（yaw）に合わせて範囲が回る。同じ近さなら先に登録された方
        public void FollowsCameraYaw_AndTieBreaksByOrder()
        {
            var cs = new List<C> { At(90, 5), At(0, 5) };
            Assert.AreEqual(1, AutoAimRules.Pick(0, 0, 0, cs, T));
            Assert.AreEqual(0, AutoAimRules.Pick(0, 0, 90, cs, T), "右を向けば右の相手");
            var tie = new List<C> { At(10, 5), At(-10, 5) };
            Assert.AreEqual(0, AutoAimRules.Pick(0, 0, 0, tie, T));
        }

        [Test] // 狙った距離に届く角度。届かなければ 45°
        public void ThrowAngle_ReachesDistance()
        {
            float v = 12f, g = 9.81f;
            float a = AutoAimRules.ThrowAngleFor(v, 6f, g);
            float range = v * v * Mathf.Sin(2 * a * Mathf.Deg2Rad) / g;
            Assert.AreEqual(6f, range, 0.01f);
            Assert.Less(a, 45f, "低い方の角度");
            Assert.AreEqual(45f, AutoAimRules.ThrowAngleFor(v, 100f, g));
        }

        [NUnit.Framework.Test] // T-201：高さの差も入れて投げる角度。同じ高さなら前と同じ、高い所はもっと上へ
        public void ThrowAngleTo_IncludesHeight()
        {
            float flat = AutoAimRules.ThrowAngleFor(14f, 10f, 9.81f);
            NUnit.Framework.Assert.AreEqual(flat, AutoAimRules.ThrowAngleTo(14f, 10f, 0f, 9.81f), 0.01f);
            float up = AutoAimRules.ThrowAngleTo(14f, 10f, 2f, 9.81f);
            NUnit.Framework.Assert.Greater(up, flat);
            // その角度で投げると、10m 先で 2m 上を通る
            double a = up * System.Math.PI / 180.0, t = 10.0 / (14.0 * System.Math.Cos(a));
            double y = 14.0 * System.Math.Sin(a) * t - 0.5 * 9.81 * t * t;
            NUnit.Framework.Assert.AreEqual(2.0, y, 0.01);
            NUnit.Framework.Assert.AreEqual(45f, AutoAimRules.ThrowAngleTo(5f, 30f, 0f, 9.81f), "届かないときは 45°");
        }
    }
}
