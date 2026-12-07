using System;

namespace Nendo.Core
{
    public enum TouchZone { None, Stick, Look, Use, Knead, Jump, Menu }

    /// <summary>
    /// スマホの画面の割り当て（R-UX-02, 10、設計 4）。
    /// 基準解像度 1920×1080 の px で書く。ボタンは画面の右端からの距離で置くので、横長の画面でも右に寄る。
    /// </summary>
    public static class TouchLayout
    {
        public const float RefW = 1920f, RefH = 1080f;

        public struct Button
        {
            public TouchZone Zone;
            public float FromRight;   // 右端から中心までの距離
            public float FromBottom;  // 下端から中心までの距離
            public float Diameter;
            public Button(TouchZone z, float r, float b, float d) { Zone = z; FromRight = r; FromBottom = b; Diameter = d; }
        }

        /// <summary>画面に常に出すボタン。使う・こねる・ジャンプの3つと、メニュー1つだけ（R-UX-02）。</summary>
        public static readonly Button[] Buttons =
        {
            new Button(TouchZone.Use, 230, 240, 220),
            new Button(TouchZone.Knead, 500, 150, 170),
            new Button(TouchZone.Jump, 170, 520, 160),
            new Button(TouchZone.Menu, 100, 980, 140),
        };

        /// <summary>スティックの、指を動かせる半径（基準 px）。</summary>
        public const float StickRadius = 120f;

        /// <summary>しるしの当たりを少し広げる（押しやすさ）。</summary>
        public const float HitSlop = 1.15f;

        /// <summary>画面の大きさに合わせる倍率（基準 px ÷ 画面 px）。高さに合わせる。</summary>
        public static float RefPerPixel(float screenH) => screenH <= 0 ? 1f : RefH / screenH;

        /// <summary>指が触れ始めた場所が、どの役割か。y は下から測る（Input System と同じ）。</summary>
        public static TouchZone Classify(float x, float y, float screenW, float screenH)
        {
            float s = RefPerPixel(screenH);
            float rx = (screenW - x) * s;
            float ry = y * s;
            foreach (var b in Buttons)
            {
                float dx = rx - b.FromRight, dy = ry - b.FromBottom;
                float r = b.Diameter * 0.5f * HitSlop;
                if (dx * dx + dy * dy <= r * r) return b.Zone;
            }
            return x < screenW * 0.5f ? TouchZone.Stick : TouchZone.Look;
        }

        /// <summary>画面上のボタンの中心（画面 px、y は下から）。</summary>
        public static void Center(Button b, float screenW, float screenH, out float x, out float y)
        {
            float s = RefPerPixel(screenH);
            x = screenW - b.FromRight / s;
            y = b.FromBottom / s;
        }

        public static Buttons ToButton(TouchZone z)
        {
            switch (z)
            {
                case TouchZone.Use: return Nendo.Core.Buttons.Use;
                case TouchZone.Knead: return Nendo.Core.Buttons.Knead;
                case TouchZone.Jump: return Nendo.Core.Buttons.Jump;
                case TouchZone.Menu: return Nendo.Core.Buttons.Menu;
                default: return Nendo.Core.Buttons.None;
            }
        }

        /// <summary>スティックの入力（-1〜1）。動かした量（画面 px）から求める。</summary>
        public static void StickValue(float dxPx, float dyPx, float screenH, out float mx, out float my)
        {
            float s = RefPerPixel(screenH);
            mx = dxPx * s / StickRadius;
            my = dyPx * s / StickRadius;
            float len = (float)Math.Sqrt(mx * mx + my * my);
            if (len > 1f) { mx /= len; my /= len; }
        }
    }
}
