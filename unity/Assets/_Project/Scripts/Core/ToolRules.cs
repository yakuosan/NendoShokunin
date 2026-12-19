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

        // ---- 盾（設計 5.2）：持っている間、前から来た攻撃を防ぐ。防げる回数がなくなると崩れる。「使う」で前の敵を押し返す
        /// <summary>守れる角度（度。90／110／130）。正面から左右に半分ずつ。</summary>
        public static float ShieldAngle(ToolTuning t, int size) => t.value[size];
        /// <summary>攻撃の来た向きと、主人公の向きのあいだの角度（度）で、防げるか。</summary>
        public static bool ShieldCovers(ToolTuning t, int size, float angleFromFacingDeg) => angleFromFacingDeg <= ShieldAngle(t, size) * 0.5f;
        public const float ShoveReach = 2.4f;       // SPEC-QUESTION: Q027 盾で押し返す届く距離（仕様にない。仮の値）
        public const float ShoveHalfAngle = 60f;    // 押し返す範囲（正面から左右に）
        public const float ShoveBusy = 0.35f;
        public const float ShoveSpeed = 7f;         // 押し返す強さ（m/秒）。板で押す 4 より強い：崖から落とせるように

        // ---- かさ（設計 5.2）：空中で「使う」と開いて、ゆっくり落ちる。着地で閉じる。開いた時間が lifeSeconds（30秒）で崩れる
        public static float UmbrellaFallSpeed(ToolTuning t, int size) => t.value[size];
        public static bool UmbrellaWornOut(ToolTuning t, ToolInstance tool) => tool.worn >= t.lifeSeconds;

        // ---- ブーメラン（設計 5.3）：投げると value（10／12／14m）まで飛んで戻ってくる。通り道の敵みんなに当たる
        public static float BoomerangRange(ToolTuning t, int size) => t.value[size];
        public const float BoomerangSpeed = 16f;        // SPEC-QUESTION: Q027 飛ぶ速さ・戻る速さ・受け取る距離（仕様にない。仮の値）
        public const float BoomerangReturnSpeed = 18f;
        public const float BoomerangCatchRadius = 1.0f;
        public const float BoomerangHitRadius = 0.7f;
        public const float BoomerangMaxSeconds = 4f;    // これより長く戻れないときは、その場に落ちて粘土に戻る

        // ---- おとり人形（設計 5.3）：置くと lifeSeconds（8秒）の間、value（8m）以内の敵がそちらへ寄っていく
        public static float DecoyRadius(ToolTuning t, int size) => t.value[size];
    }
}
