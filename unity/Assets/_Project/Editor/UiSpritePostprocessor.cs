using UnityEditor;
using UnityEngine;

namespace Nendo.EditorTools
{
    /// <summary>
    /// UI の画像（tools/ui/make_sprites.py が作る Resources/UI/*.png）を、スプライトとして読み込む（T-112）。
    /// 横長の板とゲージの塗りは、角を保ったまま横にのばせるように、のばさない縁（border）を決める。
    /// </summary>
    public class UiSpritePostprocessor : AssetPostprocessor
    {
        const string Dir = "Assets/_Project/Resources/UI/";

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Dir)) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false;
            ti.sRGBTexture = true;
            ti.textureCompression = TextureImporterCompression.Uncompressed;   // 小さい画像なので、縁がにじまないように
            ti.maxTextureSize = 512;
            ti.spritePixelsPerUnit = 100;
            string name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            ti.wrapMode = name == "gauge_hatch" ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            // のばさない縁（左, 下, 右, 上）
            if (name.StartsWith("plate_pill") || name == "plate_tag" || name == "seg_bg" || name == "slider_track") ti.spriteBorder = new Vector4(100, 96, 100, 90);
            else if (name == "plate_bubble") ti.spriteBorder = new Vector4(110, 110, 110, 104);
            else if (name == "gauge_fill") ti.spriteBorder = new Vector4(46, 0, 46, 0);
            else ti.spriteBorder = Vector4.zero;
        }
    }
}
