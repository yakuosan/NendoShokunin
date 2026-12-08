using System.IO;
using System.Text;
using NUnit.Framework;
using TMPro;
using UnityEngine;

namespace Nendo.Tests
{
    /// <summary>T-118：フォント（M PLUS Rounded 1c）。画面に出す文字が、すべてフォントの中にある（WebGL で文字が抜けない）。</summary>
    public class FontTests
    {
        static readonly string[] Names = { "Fonts/Rounded_Medium SDF", "Fonts/Rounded_ExtraBold SDF" };

        [Test] // 文の表（日本語と英語）の文字が、2つの太さのどちらにもある
        public void TextTable_AllCharactersInFont()
        {
            string text = File.ReadAllText(Path.Combine(Application.dataPath, "_Project/Resources/text.csv"), Encoding.UTF8);
            foreach (var n in Names)
            {
                var fa = Resources.Load<TMP_FontAsset>(n);
                Assert.IsNotNull(fa, n);
                var missing = new StringBuilder();
                foreach (char c in text)
                    if (!char.IsWhiteSpace(c) && !char.IsControl(c) && !fa.HasCharacter(c) && missing.ToString().IndexOf(c) < 0) missing.Append(c);
                Assert.AreEqual("", missing.ToString(), $"{n} に足りない文字（Nendo.EditorTools.FontSetup.Run を流し直す）");
            }
        }

        [Test] // ゲーム中に文字を足さない（元のフォントのファイルがビルドに入らない）。ひらがな・カタカナはすべてある
        public void StaticAtlas_WithAllKana()
        {
            foreach (var n in Names)
            {
                var fa = Resources.Load<TMP_FontAsset>(n);
                Assert.AreEqual(AtlasPopulationMode.Static, fa.atlasPopulationMode, n);
                Assert.IsNull(fa.sourceFontFile, "ビルドに元のフォントが入らない");
                for (char c = 'ぁ'; c <= 'ゖ'; c++) Assert.IsTrue(fa.HasCharacter(c), $"{n}: {c}");
                for (char c = 'ァ'; c <= 'ヶ'; c++) Assert.IsTrue(fa.HasCharacter(c), $"{n}: {c}");
            }
        }
    }
}
