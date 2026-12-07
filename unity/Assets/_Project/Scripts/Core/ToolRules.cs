using System;

namespace Nendo.Core
{
    /// <summary>
    /// 道具の決まり（R-CLAY-03, 07、設計 5.2）。数値は tuning.json の tools から。
    /// </summary>
    public static class ToolRules
    {
        public const float Gravity = 9.81f;
        /// <summary>投げる角度（上向き）。SPEC-QUESTION: Q007 仕様にない。仮の値</summary>
        public const float ThrowAngleDeg = 20f;
        /// <summary>振る当たりの届く距離と幅（大きさで広がる）。SPEC-QUESTION: Q008 仕様にない。仮の値</summary>
        public static float SwingReach(int size) => 1.1f + 0.3f * size;
        public static float SwingRadius(int size) => 0.55f + 0.15f * size;

        /// <summary>振る時間（秒）。</summary>
        public static float SwingSeconds(ToolTuning t, int size) => t.value[size];

        /// <summary>振り始めから当たるまで（振る時間の半分）。</summary>
        public static float SwingHitAt(ToolTuning t, int size) => t.value[size] * 0.5f;

        /// <summary>平らな所で、届く距離（value）になる投げる速さ。</summary>
        public static float ThrowSpeed(ToolTuning t, int size)
        {
            double r = t.value[size];
            double s = Math.Sin(2 * ThrowAngleDeg * Math.PI / 180.0);
            return (float)Math.Sqrt(r * Gravity / s);
        }

        public static int Damage(ToolTuning t, int size) => t.damage[size];

        /// <summary>置く道具（はしご・板）の長さ（m）。設計 5.2：2／3／4。</summary>
        public static float PlaceLength(ToolTuning t, int size) => t.value[size];

        /// <summary>ばねで跳ぶ高さ（m、設計 5.3：3／4／5）になる、上向きの速さ。</summary>
        public static float SpringLaunchSpeed(ToolTuning t, int size) => (float)Math.Sqrt(2.0 * Gravity * t.value[size]);

        /// <summary>はしごを登る速さ（m/秒）。SPEC-QUESTION: Q019 仕様にない。仮の値</summary>
        public const float ClimbSpeed = 2.5f;

        /// <summary>はしごを立てかけられる壁までの距離（主人公の中心から、m）。SPEC-QUESTION: Q019 仮の値</summary>
        public const float LadderReach = 1.6f;

        /// <summary>1回使う。崩れたら true（回数でなく時間で崩れる道具は、ここでは崩れない）。</summary>
        public static bool UseOnce(ToolInstance tool)
        {
            if (tool.usesLeft < 0) return false;
            tool.usesLeft = Math.Max(0, tool.usesLeft - 1);
            return tool.usesLeft == 0;
        }
    }
}
