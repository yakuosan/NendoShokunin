using System;
using System.Collections.Generic;

namespace Nendo.Core
{
    /// <summary>
    /// 色が戻る（R-WORLD-03、R-ART-02、設計 7.3）。
    /// 色の泉を取り戻すと、泉から色の輪が WaveSeconds かけて広がる。輪の内側は元の色、外側は灰色。
    /// 固定ステップで進める（ゲームの中身）。見た目は、この半径を質感に渡すだけ。
    /// </summary>
    public sealed class ColorRestoreLogic
    {
        public const int MaxSpots = 6;          // 村（はじめから色がある）＋色の泉4つ＋予備1
        public const float WaveSeconds = 4f;    // 設計 7.3：4秒かけて広がる
        const float Eps = 1e-4f;                // 0.02秒を足していくときの誤差の分

        public sealed class Spot
        {
            public string Id;
            public float X, Z;
            public float TargetRadius;
            public float Time;          // 広がり始めてからの時間
            public float Radius => TargetRadius * Ease(Math.Min(1f, Time / WaveSeconds));
            public bool Done => Time >= WaveSeconds;
        }

        readonly List<Spot> spots = new List<Spot>();
        public IReadOnlyList<Spot> Spots => spots;

        /// <summary>泉を取り戻した。同じ泉は2回数えない。instant なら、すぐに広がりきる（続きから遊ぶとき）。</summary>
        public bool Restore(string id, float x, float z, float radius, bool instant = false)
        {
            foreach (var s in spots) if (s.Id == id) return false;
            if (spots.Count >= MaxSpots) throw new InvalidOperationException("色の輪は6つまで");
            spots.Add(new Spot { Id = id, X = x, Z = z, TargetRadius = radius, Time = instant ? WaveSeconds : 0f });
            return true;
        }

        public bool IsRestored(string id)
        {
            foreach (var s in spots) if (s.Id == id) return true;
            return false;
        }

        public void Step(float dt)
        {
            foreach (var s in spots)
            {
                if (s.Done) continue;
                s.Time += dt;
                if (s.Time >= WaveSeconds - Eps) s.Time = WaveSeconds;
            }
        }

        /// <summary>その場所の色の量（0 = 灰色、1 = 元の色）。edge は境目のぼかしの幅。質感（シェーダー）と同じ計算。</summary>
        public float Colorness(float x, float z, float edge)
        {
            float c = 0;
            foreach (var s in spots)
            {
                float r = s.Radius;
                if (r <= 0) continue;
                float dx = x - s.X, dz = z - s.Z;
                float d = (float)Math.Sqrt(dx * dx + dz * dz);
                c = Math.Max(c, Clamp01((r - d) / Math.Max(edge, 0.01f)));
            }
            return c;
        }

        static float Clamp01(float v) => v < 0 ? 0 : v > 1 ? 1 : v;

        /// <summary>はじめは速く、最後はゆっくり広がる。</summary>
        static float Ease(float t) => 1f - (1f - t) * (1f - t) * (1f - t);
    }
}
