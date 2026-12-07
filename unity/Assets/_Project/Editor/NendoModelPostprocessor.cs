using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Nendo.EditorTools
{
    /// <summary>
    /// Blender から書き出したモデルと質感の画像を、決まった設定で読み込む（T-101、設計 8.1）。
    /// 質感の名前「種類__色」（例：clay__d9a27a）を見て、Nendo/Triplanar の質感を作って付ける。
    /// </summary>
    public class NendoModelPostprocessor : AssetPostprocessor
    {
        /// <summary>
        /// 読み込む順番をそろえる：シェーダー → 質感の模様 → モデル（モデルの質感を作るときに、シェーダーと模様が要る）。
        /// </summary>
        public static void ReimportArt()
        {
            foreach (var g in AssetDatabase.FindAssets("t:Shader", new[] { "Assets/_Project/Art/Shaders" }))
                AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(g), ImportAssetOptions.ForceSynchronousImport);
            foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { TexDir }))
                AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(g), ImportAssetOptions.ForceSynchronousImport);
            foreach (var g in AssetDatabase.FindAssets("t:Model", new[] { ModelDir }))
                AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(g), ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
            ApplyWorldGrey();
        }

        /// <summary>
        /// 灰色の世界の決まり（T-105、R-ART-02）：世界（地面・家・木・石など）は灰色になり、
        /// 粘土（主人公・敵・道具）は灰色にならない。質感の名前の種類で決める。
        /// </summary>
        public static void ApplyWorldGrey()
        {
            foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { MatDir }))
            {
                var path = AssetDatabase.GUIDToAssetPath(g);
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null || !m.HasProperty("_WorldGrey")) continue;
                string kind = m.name;
                int sep = kind.IndexOf("__");
                if (sep > 0) kind = kind.Substring(0, sep);
                float wg = kind == "clay" || kind == "gloss" || kind == "glow" ? 0f : 1f;
                if (m.GetFloat("_WorldGrey") != wg) { m.SetFloat("_WorldGrey", wg); EditorUtility.SetDirty(m); }
            }
            AssetDatabase.SaveAssets();
        }

        const string ModelDir = "Assets/_Project/Art/Models";
        const string TexDir = "Assets/_Project/Art/Textures";
        const string MatDir = "Assets/_Project/Art/Materials";

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(TexDir)) return;
            var ti = (TextureImporter)assetImporter;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.mipmapEnabled = true;
            ti.maxTextureSize = 512;
            if (assetPath.EndsWith("_n.png")) ti.textureType = TextureImporterType.NormalMap;
            else
            {
                ti.textureType = TextureImporterType.Default;
                // 濃淡の模様（_d）は「色」ではなく「掛ける量」なので、そのままの値で読む（sRGB にしない）
                ti.sRGBTexture = !assetPath.EndsWith("_d.png");
            }
            if (assetPath.EndsWith("leafcard.png") || assetPath.EndsWith("grass.png"))
            {
                ti.alphaIsTransparency = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.mipMapsPreserveCoverage = true;   // 遠くでも葉が痩せない
                ti.alphaTestReferenceValue = 0.45f;
            }
        }

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(ModelDir)) return;
            var mi = (ModelImporter)assetImporter;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
            mi.importCameras = false;
            mi.importLights = false;
            mi.isReadable = false;
            mi.meshCompression = ModelImporterMeshCompression.Medium; // ビルドの大きさ（R-TECH-07）
            bool rigged = assetPath.Contains("_Rig");
            mi.animationType = rigged ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
            mi.importAnimation = rigged;
        }

        /// <summary>ずっと続く動き（立つ・走る・こねる）は繰り返す。</summary>
        void OnPreprocessAnimation()
        {
            if (!assetPath.StartsWith(ModelDir)) return;
            var mi = (ModelImporter)assetImporter;
            var clips = mi.defaultClipAnimations;
            foreach (var c in clips)
            {
                string n = c.name.Contains("|") ? c.name.Substring(c.name.LastIndexOf('|') + 1) : c.name;
                c.name = n;
                c.loopTime = n == "Idle" || n == "Run" || n == "Knead";
            }
            mi.clipAnimations = clips;
        }

        /// <summary>読み込んだあと、質感を「種類__色」の Nendo/Triplanar の質感に差しかえる。</summary>
        void OnPostprocessModel(GameObject root)
        {
            if (!assetPath.StartsWith(ModelDir)) return;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string n = mats[i].name.Replace(" (Instance)", "");
                    if (!n.Contains("__")) continue;
                    var made = GetOrCreate(n);
                    if (made != null) mats[i] = made;
                }
                r.sharedMaterials = mats;
            }
        }

        /// <summary>種類ごとの決まり（模様、細かさ、凹凸、つや、物の向きか）。</summary>
        static (string tex, float scale, float normal, float detail, float smooth, bool objectSpace) Rule(string kind)
        {
            switch (kind)
            {
                case "clay": return ("clay", 2.2f, 0.9f, 0.6f, 0.35f, true);
                case "stone": return ("stone", 0.7f, 1.0f, 1.0f, 0.15f, false);
                case "wood": return ("wood", 1.2f, 0.8f, 0.9f, 0.25f, true);
                case "plaster": return ("plaster", 0.8f, 0.8f, 0.8f, 0.1f, false);
                case "tiles": return ("tiles", 0.9f, 1.0f, 1.0f, 0.3f, true);
                case "leaves": return ("leaves", 1.3f, 1.0f, 1.0f, 0.2f, false);
                case "ground": return ("ground", 0.3f, 0.8f, 1.0f, 0.1f, false);
                case "gloss": return (null, 1f, 0f, 0f, 0.85f, true);
                case "glow": return (null, 1f, 0f, 0f, 0.5f, true);
                // 地方2〜5の世界の物（T-201〜204 で使う）
                case "jelly": return (null, 1f, 0f, 0f, 0.9f, true);
                case "candy": return (null, 1f, 0f, 0f, 0.8f, true);
                case "cookie": return ("ground", 0.6f, 0.9f, 1.0f, 0.15f, true);
                case "choco": return ("clay", 1.6f, 0.6f, 0.5f, 0.55f, true);
                case "toy": return ("wood", 1.4f, 0.4f, 0.5f, 0.5f, true);
                case "cloud": return ("plaster", 0.6f, 0.4f, 0.5f, 0.05f, false);
                case "lava": return (null, 1f, 0f, 0f, 0.4f, true);
                case "water": return (null, 1f, 0f, 0f, 0.9f, true);   // ゲームでは動く水の質感に差しかえる
                default: return (null, 1f, 0f, 0f, 0.3f, true);
            }
        }

        public static Material GetOrCreate(string name)
        {
            Directory.CreateDirectory(MatDir);
            string path = $"{MatDir}/{name}.mat";
            string kind = name, hex = "ffffff";
            int sep = name.IndexOf("__");
            if (sep > 0) { kind = name.Substring(0, sep); hex = name.Substring(sep + 2); }
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                // 前に作った質感にも、灰色の世界の決まりを入れる（T-105）
                if (existing.HasProperty("_WorldGrey"))
                {
                    float wg = kind == "clay" || kind == "gloss" || kind == "glow" ? 0f : 1f;
                    if (existing.GetFloat("_WorldGrey") != wg) { existing.SetFloat("_WorldGrey", wg); EditorUtility.SetDirty(existing); }
                }
                return existing;
            }
            var col = ParseHex(hex);
            if (kind == "foliage") return CreateFoliage(path, col, "leafcard");
            var r = Rule(kind);
            var tri = Shader.Find("Nendo/Triplanar");
            if (tri == null) return null;
            var m = new Material(tri);
            m.SetColor("_BaseColor", col);
            m.SetFloat("_Scale", r.scale);
            m.SetFloat("_NormalStrength", r.normal);
            m.SetFloat("_DetailStrength", r.detail);
            m.SetFloat("_Smoothness", r.smooth);
            m.SetFloat("_ObjectSpace", r.objectSpace ? 1f : 0f);
            if (r.tex != null)
            {
                m.SetTexture("_DetailTex", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{r.tex}_d.png"));
                m.SetTexture("_NormalTex", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{r.tex}_n.png"));
            }
            if (kind == "glow") m.SetColor("_EmissionColor", col * 3f);
            if (kind == "lava") m.SetColor("_EmissionColor", col * 2f);
            // 主人公・住人・敵・道具（粘土、目、光る目）は、色を奪われた世界でも色のまま（R-ART-02 は世界の話）
            m.SetFloat("_WorldGrey", kind == "clay" || kind == "gloss" || kind == "glow" ? 0f : 1f);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        public static Material CreateFoliage(string path, Color col, string tex)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            var sh = Shader.Find("Nendo/Foliage");
            if (sh == null) return null;   // シェーダーがまだ読み込まれていない（ArtPipeline.Reimport で読み直す）
            var m = new Material(sh);
            m.SetColor("_BaseColor", col);
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{TexDir}/{tex}.png"));
            m.SetFloat("_Cutoff", 0.45f);
            m.EnableKeyword("_ALPHATEST_ON");      // 借りた影のパスでも切り抜く
            m.SetFloat("_AlphaClip", 1f);
            m.enableInstancing = true;
            Directory.CreateDirectory(MatDir);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        public static Color ParseHex(string hex)
        {
            if (hex.Length < 6 || !int.TryParse(hex.Substring(0, 6), NumberStyles.HexNumber, null, out int v)) return Color.white;
            var c = new Color(((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f);
            return c; // sRGB の色（Linear 色空間では Unity が変換する）
        }
    }
}
