using NUnit.Framework;
using Nendo.Core;

namespace Nendo.Tests
{
    /// <summary>T-111：近くの地方だけを出す決まり（R-TECH-05）。</summary>
    public class RegionRulesTests
    {
        static readonly RegionRules.Area A = new RegionRules.Area("a", -10, 10, 0, 20);

        [Test] // 地方の端までの距離。中にいれば 0
        public void Distance_ToEdge()
        {
            Assert.AreEqual(0f, RegionRules.Distance(A, 0, 5), 1e-5f);
            Assert.AreEqual(5f, RegionRules.Distance(A, 0, -5), 1e-5f);
            Assert.AreEqual(5f, RegionRules.Distance(A, 15, 10), 1e-5f);
            Assert.AreEqual(5f, RegionRules.Distance(A, 13, 24), 1e-5f, "角は斜めの距離");
        }

        [Test] // 40m 以内で出す。いったん出したら 60m より遠くなるまでしまわない（境目で出し入れをくり返さない）
        public void Load_Unload_WithGap()
        {
            Assert.IsTrue(RegionRules.WantActive(false, 40f));
            Assert.IsFalse(RegionRules.WantActive(false, 41f));
            Assert.IsTrue(RegionRules.WantActive(true, 55f), "出ているものは 60m まで出したまま");
            Assert.IsFalse(RegionRules.WantActive(true, 61f));
            Assert.Less(RegionRules.LoadDistance, RegionRules.UnloadDistance);
        }
    }
}
