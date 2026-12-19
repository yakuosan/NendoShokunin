using System;
using System.Collections.Generic;

namespace Nendo.Core
{
    /// <summary>
    /// 設定の決まり（R-UI-05、T-115）。音量は 0〜1、視点の速さは倍率 0.4〜2（1 がはじめ）、画質は 自動／高／低。
    /// 自動は、スマホなら低、それ以外は高（設計 R-TECH-07「スマホでは画質を自動で下げる」）。
    /// </summary>
    public static class SettingsRules
    {
        public const float MinLook = 0.4f, MaxLook = 2f;
        public static readonly string[] Qualities = { "auto", "high", "low" };

        public static float Clamp01(float v) => v < 0 ? 0 : v > 1 ? 1 : v;
        public static float ClampLook(float v) => v < MinLook ? MinLook : v > MaxLook ? MaxLook : v;
        public static string CheckQuality(string q) => Array.IndexOf(Qualities, q) >= 0 ? q : "auto";
        public static string CheckLang(string l) => l == "ja" || l == "en" ? l : "";

        /// <summary>実際に使う画質（high か low）。</summary>
        public static string EffectiveQuality(string q, bool mobile) => q == "high" || q == "low" ? q : mobile ? "low" : "high";

        /// <summary>言語：設定にあればそれ、なければブラウザ（端末）の言語（T-116）。</summary>
        public static TextTable.Lang EffectiveLang(string setting, string browserLang) =>
            setting == "ja" ? TextTable.Lang.Ja : setting == "en" ? TextTable.Lang.En : TextTable.FromBrowser(browserLang);

        public static void Normalize(SaveData.Settings s)
        {
            s.lang = CheckLang(s.lang);
            s.bgm = Clamp01(s.bgm);
            s.se = Clamp01(s.se);
            s.look = ClampLook(s.look);
            s.quality = CheckQuality(s.quality);
        }
    }

    /// <summary>記録の型の並び（R-SAVE-02、UI レビューの決めたこと 10）：持っている／影＋？（ふつうの型）／？だけ（隠れた型）。</summary>
    public enum MoldSlot { Owned, Shadow, Hidden }

    public static class RecordRules
    {
        public static readonly HashSet<string> HiddenMolds = new HashSet<string> { "spring", "boomerang", "decoy" };

        /// <summary>遊んだ時間の表示（エンディング）。1時間より短ければ「分:秒」、長ければ「時:分:秒」。</summary>
        public static string PlayTime(float seconds)
        {
            int t = seconds < 0 ? 0 : (int)seconds;
            int h = t / 3600, m = t / 60 % 60, s = t % 60;
            return h > 0 ? $"{h}:{m:00}:{s:00}" : $"{m}:{s:00}";
        }

        public static MoldSlot Slot(GameProgress p, string mold) =>
            p != null && p.HasMold(mold) ? MoldSlot.Owned : HiddenMolds.Contains(mold) ? MoldSlot.Hidden : MoldSlot.Shadow;

        /// <summary>色の割合の円グラフの量（0〜1）。</summary>
        public static float ColorFraction(GameProgress p) => p == null ? 0 : Math.Min(100, p.ColorPercent) / 100f;
    }

    /// <summary>
    /// 島の地図（R-UI-04、設計 7.1 の平面図 Docs/design/島の平面図.png）。座標は平面図の px（1px＝0.25m、北が上）。
    /// ゲームの中は「村の中心が原点、+z が南、+x が西」なので、平面図では x が左、z が下へ進む。
    /// </summary>
    public static class MapLayout
    {
        public const float PxPerMeter = 4f;
        public const float VillageX = 760f, VillageY = 740f;
        public const float Width = 1600f, Height = 1400f;

        public struct Region
        {
            public string id, fountain;
            public float x, y, r;      // 円（平面図の px）
            public float fx, fy;       // 色の泉の位置（なければ fountain が null）
            public Region(string id, float x, float y, float r, string fountain = null, float fx = 0, float fy = 0)
            { this.id = id; this.x = x; this.y = y; this.r = r; this.fountain = fountain; this.fx = fx; this.fy = fy; }
        }

        public static readonly Region[] Regions =
        {
            new Region("0", 760, 740, 125),
            new Region("1", 760, 1052, 183, "green", 760, 1140),
            new Region("2", 408, 700, 183, "pink", 328, 643),
            new Region("3", 1112, 700, 183, "yellow", 1176, 620),
            new Region("4", 952, 332, 183, "blue", 1008, 236),   // T-203 で道順を決めた位置
            new Region("5", 624, 320, 143),   // T-204 で道順を決めた位置
        };

        /// <summary>ゲームの中の位置（x, z）→ 平面図の px。</summary>
        public static void ToMap(float x, float z, out float px, out float py)
        {
            px = VillageX - x * PxPerMeter;
            py = VillageY + z * PxPerMeter;
        }

        /// <summary>ゲームの中の向き（度、+z が 0、+x が 90）→ 地図の上で、北（上）から時計回りの角度。</summary>
        public static float ToMapHeading(float yawDeg)
        {
            // ゲームの +z（南）は地図の下（180°）、+x（西）は地図の左（270°）、−z（北）は上（0°）
            float h = 180f + yawDeg;
            h %= 360f;
            return h < 0 ? h + 360f : h;
        }
    }
}

namespace Nendo.Core
{
    /// <summary>
    /// 描く大きさの決まり（R-TECH-06、T-119）。高い画素の画面（Retina など）では、3D を描く画素の数を抑える（UI の文字はそのまま）。
    /// 画質「高」は約 210万画素（1920×1080 くらい）まで、「低」（スマホの自動もこれ）は約 100万画素まで。それより大きい画面では、描く倍率を下げる。
    /// </summary>
    public static class RenderRules
    {
        public const float HighPixels = 2_100_000f, LowPixels = 1_000_000f, MinScale = 0.5f;

        public static float Scale(int width, int height, string effectiveQuality)
        {
            float px = (float)width * height;
            float target = effectiveQuality == "low" ? LowPixels : HighPixels;
            if (px <= target || px <= 0) return 1f;
            float s = (float)System.Math.Sqrt(target / px);
            return s < MinScale ? MinScale : s;
        }

        /// <summary>影を描く距離（m）。「低」は近くだけ。</summary>
        public static float ShadowDistance(string effectiveQuality) => effectiveQuality == "low" ? 25f : 40f;
    }
}
