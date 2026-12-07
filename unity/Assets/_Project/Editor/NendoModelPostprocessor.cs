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
            else { ti.textureType = TextureImporterType.Default; ti.sRGBTexture = true; }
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
                    if (n.Contains("__")) mats[i] = GetOrCreate(n);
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
                default: return (null, 1f, 0f, 0f, 0.3f, true);
            }
        }

        public static Material GetOrCreate(string name)
        {
            Directory.CreateDirectory(MatDir);
            string path = $"{MatDir}/{name}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            string kind = name, hex = "ffffff";
            int sep = name.IndexOf("__");
            if (sep > 0) { kind = name.Substring(0, sep); hex = name.Substring(sep + 2); }
            var col = ParseHex(hex);
            var r = Rule(kind);
            var m = new Material(Shader.Find("Nendo/Triplanar"));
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
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static Color ParseHex(string hex)
        {
            if (hex.Length < 6 || !int.TryParse(hex.Substring(0, 6), NumberStyles.HexNumber, null, out int v)) return Color.white;
            var c = new Color(((v >> 16) & 255) / 255f, ((v >> 8) & 255) / 255f, (v & 255) / 255f);
            return c; // sRGB の色（Linear 色空間では Unity が変換する）
        }
    }
}
