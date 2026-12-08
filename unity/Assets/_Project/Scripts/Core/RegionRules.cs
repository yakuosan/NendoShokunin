using System;

namespace Nendo.Core
{
    /// <summary>
    /// 地方の読み込みの決まり（T-111、R-TECH-05「近くの地方だけを読み込む」）。
    /// 地方は平らな長方形（x と z の範囲）。主人公から地方の端までの距離で決める：
    /// LoadDistance 以内に来たら作る・出す。いったん出したら、UnloadDistance より遠くなるまでしまわない（境目を行き来しても、出し入れをくり返さない）。
    /// </summary>
    public static class RegionRules
    {
        // SPEC-QUESTION: Q022 読み込む距離・しまう距離は仕様にない。仮の値（地方1 は 90m 四方）
        public const float LoadDistance = 40f;
        public const float UnloadDistance = 60f;

        public struct Area
        {
            public string id;
            public float minX, maxX, minZ, maxZ;
            public Area(string id, float minX, float maxX, float minZ, float maxZ)
            {
                this.id = id; this.minX = minX; this.maxX = maxX; this.minZ = minZ; this.maxZ = maxZ;
            }
        }

        /// <summary>地方の端までの水平の距離（中にいれば 0）。</summary>
        public static float Distance(Area a, float x, float z)
        {
            float dx = Math.Max(0, Math.Max(a.minX - x, x - a.maxX));
            float dz = Math.Max(0, Math.Max(a.minZ - z, z - a.maxZ));
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>この地方を出しておくか（今出ているかどうかで、しきい値が変わる）。</summary>
        public static bool WantActive(bool active, float distance) => active ? distance <= UnloadDistance : distance <= LoadDistance;
    }
}
