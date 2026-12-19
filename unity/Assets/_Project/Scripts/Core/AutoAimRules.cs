using System;
using System.Collections.Generic;

namespace Nendo.Core
{
    /// <summary>
    /// 自動の狙い（R-INPUT-01, 02、設計 4.2）。
    /// 主人公から range 以内で、画面の中心（カメラの向き）から左右 halfAngle 以内にいる相手のうち、いちばん近い相手。
    /// 同じ近さなら、先に登録された方（結果を毎回同じにする）。
    /// </summary>
    public static class AutoAimRules
    {
        public struct Candidate
        {
            public float X, Z;
            public bool Alive;
            public Candidate(float x, float z, bool alive = true) { X = x; Z = z; Alive = alive; }
        }

        /// <summary>選んだ相手の番号。いなければ -1。camYawDeg は 0 で +Z、時計回り（Unity の Y 回転と同じ）。</summary>
        public static int Pick(float px, float pz, float camYawDeg, IList<Candidate> cs, AimTuning t)
        {
            double yaw = camYawDeg * Math.PI / 180.0;
            double fx = Math.Sin(yaw), fz = Math.Cos(yaw);
            double cosLimit = Math.Cos(t.halfAngleDeg * Math.PI / 180.0);
            int best = -1;
            double bestD2 = double.MaxValue;
            for (int i = 0; i < cs.Count; i++)
            {
                var c = cs[i];
                if (!c.Alive) continue;
                double dx = c.X - px, dz = c.Z - pz;
                double d2 = dx * dx + dz * dz;
                if (d2 > t.range * t.range) continue;
                double d = Math.Sqrt(d2);
                if (d > 1e-4)
                {
                    double cos = (dx * fx + dz * fz) / d;
                    if (cos < cosLimit) continue;
                }
                if (d2 < bestD2 - 1e-9) { bestD2 = d2; best = i; }
            }
            return best;
        }

        /// <summary>
        /// 速さ v で、水平に distance 先へ届く投げる角度（低い方）。届かないときは 45°（いちばん遠くへ）。
        /// </summary>
        public static float ThrowAngleFor(float v, float distance, float g)
        {
            double s = g * distance / (v * v);
            if (s >= 1) return 45f;
            return (float)(0.5 * Math.Asin(s) * 180.0 / Math.PI);
        }

        /// <summary>
        /// 速さ v で、水平に dx 先・高さ dy（上が +）の所へ届く投げる角度（低い方）。届かないときは 45°。
        /// 高い所（綿あめ巨人の口など）を狙うため（T-201）。dy = 0 なら ThrowAngleFor と同じ。
        /// </summary>
        public static float ThrowAngleTo(float v, float dx, float dy, float g)
        {
            if (dx < 0.01f) return 45f;
            double v2 = (double)v * v;
            double disc = v2 * v2 - g * (g * (double)dx * dx + 2.0 * dy * v2);
            if (disc < 0) return 45f;
            double tan = (v2 - Math.Sqrt(disc)) / (g * dx);
            return (float)(Math.Atan(tan) * 180.0 / Math.PI);
        }
    }
}
