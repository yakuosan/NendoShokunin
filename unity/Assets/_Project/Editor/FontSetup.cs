using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

namespace Nendo.EditorTools
{
    /// <summary>
    /// フォント（T-118）：M PLUS Rounded 1c（SIL OFL）から、TextMesh Pro の文字の絵（SDF）を作る。
    /// - ゲームで使う文字だけ（文の表 text.csv、スクリプトの中の日本語、かな、英数字、記号）を入れる。WebGL を軽くするため。
    /// - 作ったあとは「静的」（ゲーム中に文字を足さない）。元のフォントのファイルはビルドに入らない。
    /// - 文の表に文字を足したら、もう一度これを流す（テストが、足りない文字を教える）。
    /// tools/unity.sh -quit -executeMethod Nendo.EditorTools.FontSetup.Run
    /// </summary>
    public static class FontSetup
    {
        public const string FontDir = "Assets/_Project/Art/Fonts";
        public const string OutDir = "Assets/_Project/Resources/Fonts";
        public const string MediumName = "Rounded_Medium SDF";
        public const string BoldName = "Rounded_ExtraBold SDF";
        const string EssentialsPackage = "Packages/com.unity.textmeshpro/Package Resources/TMP Essential Resources.unitypackage";

        public static void Run()
        {
            EnsureEssentials();
            string chars = CharacterSet();
            Debug.Log($"[FontSetup] characters: {chars.Length}");
            var medium = Make($"{FontDir}/MPLUSRounded1c-Medium.ttf", MediumName, chars);
            Make($"{FontDir}/MPLUSRounded1c-ExtraBold.ttf", BoldName, chars);
            SetDefault(medium);
            AssetDatabase.SaveAssets();
            Debug.Log("[FontSetup] done");
        }

        /// <summary>TextMesh Pro の基本の素材（シェーダーと設定）。パッケージの中にあるので、外からのダウンロードはない。</summary>
        static void EnsureEssentials()
        {
            if (AssetDatabase.LoadAssetAtPath<TMP_Settings>("Assets/TextMesh Pro/Resources/TMP Settings.asset") != null) return;
            AssetDatabase.ImportPackage(EssentialsPackage, false);
            AssetDatabase.Refresh();
        }

        /// <summary>入れる文字：英数字と記号、かな、全角の記号、文の表とスクリプトの中の文字。</summary>
        public static string CharacterSet()
        {
            var set = new SortedSet<char>();
            for (char c = (char)0x20; c <= 0x7E; c++) set.Add(c);                 // 英数字・記号
            for (char c = (char)0x3000; c <= 0x30FF; c++) set.Add(c);              // 全角の記号・ひらがな・カタカナ
            for (char c = (char)0xFF01; c <= 0xFF5E; c++) set.Add(c);              // 全角の英数字・記号
            foreach (char c in "・ー〜…―‐←→↑↓×÷±％○◯●△▲▼□■☆★♪！？「」『』（）【】") set.Add(c);
            foreach (char c in File.ReadAllText("Assets/_Project/Resources/text.csv", Encoding.UTF8)) set.Add(c);
            var literal = new Regex("\"([^\"\\\\]|\\\\.)*\"");
            foreach (var path in Directory.GetFiles("Assets/_Project/Scripts", "*.cs", SearchOption.AllDirectories))
                foreach (Match m in literal.Matches(File.ReadAllText(path, Encoding.UTF8)))
                    foreach (char c in m.Value) if (c > 0x7E) set.Add(c);
            set.RemoveWhere(c => char.IsControl(c) || char.IsSurrogate(c));
            return new string(set.ToArray());
        }

        static TMP_FontAsset Make(string ttfPath, string name, string chars)
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(ttfPath);
            if (font == null) { Debug.LogError($"[FontSetup] font not found: {ttfPath}"); return null; }
            Directory.CreateDirectory(OutDir);
            string path = $"{OutDir}/{name}.asset";
            AssetDatabase.DeleteAsset(path);
            // 太い縁取り（基準の大きさで 9px）が出せるように、余白は大きめ
            var fa = TMP_FontAsset.CreateFontAsset(font, 56, 10, GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true);
            fa.name = name;
            fa.TryAddCharacters(chars, out string missing);
            if (!string.IsNullOrEmpty(missing)) Debug.LogWarning($"[FontSetup] {name}: not in font: {missing}");
            AssetDatabase.CreateAsset(fa, path);
            for (int i = 0; i < fa.atlasTextures.Length; i++)
            {
                var tex = fa.atlasTextures[i];
                tex.name = $"{name} Atlas {i}";
                AssetDatabase.AddObjectToAsset(tex, fa);
            }
            fa.material.name = $"{name} Material";
            AssetDatabase.AddObjectToAsset(fa.material, fa);
            fa.atlasPopulationMode = AtlasPopulationMode.Static;   // ゲーム中に文字を足さない（元のフォントはビルドに入らない）
            EditorUtility.SetDirty(fa);
            AssetDatabase.SaveAssets();
            Debug.Log($"[FontSetup] {name}: glyphs {fa.characterTable.Count}, atlases {fa.atlasTextures.Length}");
            return fa;
        }

        static void SetDefault(TMP_FontAsset fa)
        {
            var settings = AssetDatabase.LoadAssetAtPath<TMP_Settings>("Assets/TextMesh Pro/Resources/TMP Settings.asset");
            if (settings == null || fa == null) return;
            var so = new SerializedObject(settings);
            so.FindProperty("m_defaultFontAsset").objectReferenceValue = fa;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
