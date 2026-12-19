using Nendo.Core;
using Nendo.Game;
using NUnit.Framework;

namespace Nendo.Tests
{
    /// <summary>T-115：設定・地図・記録の決まり。</summary>
    public class MenuRulesTests
    {
        [Test] // R-UI-05：値は決まった範囲に。言語は設定か、なければブラウザの言語。画質の「自動」はスマホなら低
        public void Settings_Normalize()
        {
            var s = new SaveData.Settings { lang = "fr", bgm = 3f, se = -1f, look = 9f, quality = "ultra" };
            SettingsRules.Normalize(s);
            Assert.AreEqual("", s.lang);
            Assert.AreEqual(1f, s.bgm);
            Assert.AreEqual(0f, s.se);
            Assert.AreEqual(SettingsRules.MaxLook, s.look);
            Assert.AreEqual("auto", s.quality);
            Assert.AreEqual("low", SettingsRules.EffectiveQuality("auto", true));
            Assert.AreEqual("high", SettingsRules.EffectiveQuality("auto", false));
            Assert.AreEqual("low", SettingsRules.EffectiveQuality("low", false));
            Assert.AreEqual(TextTable.Lang.En, SettingsRules.EffectiveLang("en", "ja-JP"));
            Assert.AreEqual(TextTable.Lang.Ja, SettingsRules.EffectiveLang("", "ja-JP"));
            Assert.AreEqual(TextTable.Lang.En, SettingsRules.EffectiveLang("", "de"));
        }

        [Test] // R-UI-04：ゲームの中の位置と向き → 平面図の上（北が上、+z が南、+x が西）
        public void Map_Coordinates()
        {
            MapLayout.ToMap(0, 0, out float x0, out float y0);
            Assert.AreEqual(MapLayout.VillageX, x0);
            Assert.AreEqual(MapLayout.VillageY, y0);
            var f = Region1.World(Region1.Fountain);
            MapLayout.ToMap(f.x, f.z, out float fx, out float fy);
            Assert.AreEqual(760f, fx, 1f);
            Assert.AreEqual(1140f, fy, 10f, "地方1 の色の泉は、平面図の ◆ の所");
            MapLayout.ToMap(10, 0, out float wx, out _);
            Assert.Less(wx, x0, "+x（西）は地図の左");
            Assert.AreEqual(180f, MapLayout.ToMapHeading(0), 0.01f, "+z（南）を向くと、地図では下");
            Assert.AreEqual(270f, MapLayout.ToMapHeading(90), 0.01f, "+x（西）を向くと、地図では左");
            Assert.AreEqual(0f, MapLayout.ToMapHeading(180), 0.01f, "−z（北）を向くと、地図では上");
            Assert.AreEqual(6, MapLayout.Regions.Length);
        }

        [Test] // 記録の型：持っている／影＋？（ふつうの型）／？だけ（隠れた型）
        public void Records_MoldSlots()
        {
            var p = new GameProgress();
            Assert.AreEqual(MoldSlot.Owned, RecordRules.Slot(p, "hammer"));
            Assert.AreEqual(MoldSlot.Shadow, RecordRules.Slot(p, "ladder"));
            Assert.AreEqual(MoldSlot.Hidden, RecordRules.Slot(p, "spring"));
            p.UnlockMold("spring");
            Assert.AreEqual(MoldSlot.Owned, RecordRules.Slot(p, "spring"));
            p.RestoreFountain("green");
            p.CollectDrop("a");
            Assert.AreEqual(0.21f, RecordRules.ColorFraction(p), 0.001f);
        }

        [Test] // 地図のための記録（行った地方・触れた泉）も保存する
        public void Save_KeepsMapProgress()
        {
            var p = new GameProgress();
            Assert.IsTrue(p.Visited("0"), "村には、はじめからいる");
            p.Visit("1");
            p.TouchSpring("r1.spring1");
            var d = SaveCodec.Capture(p, 3, 0, null, TutorialStep.Done);
            SaveSystem.Decode(SaveSystem.Encode(d), out var back);
            var q = new GameProgress();
            SaveCodec.Apply(back, q);
            Assert.IsTrue(q.Visited("1"));
            Assert.IsTrue(q.Touched("r1.spring1"));
            Assert.IsFalse(q.Visited("2"));
        }
    }
}

namespace Nendo.Tests
{
    /// <summary>T-119：描く大きさの決まり。</summary>
    public class RenderRulesTests
    {
        [NUnit.Framework.Test]
        public void Scale_CapsPixels()
        {
            NUnit.Framework.Assert.AreEqual(1f, Nendo.Core.RenderRules.Scale(1920, 1080, "high"), "1920×1080 はそのまま");
            float s = Nendo.Core.RenderRules.Scale(3840, 2160, "high");
            NUnit.Framework.Assert.AreEqual(2_100_000f, 3840f * s * 2160f * s, 50_000f, "4K は 210万画素くらいに抑える");
            float low = Nendo.Core.RenderRules.Scale(2340, 1080, "low");
            NUnit.Framework.Assert.Less(2340f * low * 1080f * low, 1_010_000f, "スマホ（低）は 100万画素くらい");
            NUnit.Framework.Assert.AreEqual(Nendo.Core.RenderRules.MinScale, Nendo.Core.RenderRules.Scale(10000, 10000, "low"), "下げすぎない");
            NUnit.Framework.Assert.Less(Nendo.Core.RenderRules.ShadowDistance("low"), Nendo.Core.RenderRules.ShadowDistance("high"));
        }
    }
}
