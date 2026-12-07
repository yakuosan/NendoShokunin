using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Nendo.EditorTools
{
    /// <summary>
    /// 書き出したモデルを並べて描き、画像に保存する（T-101 の確かめ）。
    /// tools/unity.sh -quit -executeMethod Nendo.EditorTools.ArtPreview.Capture -previewOut &lt;png&gt;
    /// （-nographics を付けない。描くために GPU を使う）
    /// </summary>
    public static class ArtPreview
    {
        public static void Capture()
        {
            string outPath = null;
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-previewOut") outPath = args[i + 1];
            outPath = outPath ?? Path.GetFullPath("art_preview.png");

            AssetDatabase.Refresh();
            ShaderUtil.allowAsyncCompilation = false;
            NendoModelPostprocessor.ReimportArt(); // 仮の色のシェーダーで描かないよう、コンパイルを待つ
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = Vector3.one * 4;
            ground.GetComponent<Renderer>().sharedMaterial = NendoModelPostprocessor.GetOrCreate("ground__93a85a");

            string[] names = { "Rock", "ClaySpring", "ClayPuddle", "Hero_A", "Enemy_Nigori", "Tree", "House" };
            float[] xs = { -6.5f, -4.6f, -2.6f, -0.6f, 1.2f, 3.6f, 7.5f };
            for (int i = 0; i < names.Length; i++)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Art/Models/{names[i]}.fbx");
                if (prefab == null) { Debug.LogError("missing " + names[i]); continue; }
                var go = (GameObject)Object.Instantiate(prefab);
                go.transform.position = new Vector3(xs[i], 0, i == 6 ? 3 : 0);
                go.transform.rotation = Quaternion.Euler(0, 180, 0);
            }
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.6f;
            sun.color = new Color(1f, 0.93f, 0.82f);
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(42, 150, 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.72f, 0.82f);
            RenderSettings.ambientEquatorColor = new Color(0.55f, 0.55f, 0.5f);
            RenderSettings.ambientGroundColor = new Color(0.3f, 0.28f, 0.25f);
            // バッチモードでは周りの光（環境光）が計算されないので、ここで計算する
            var sh = new UnityEngine.Rendering.SphericalHarmonicsL2();
            sh.AddAmbientLight(new Color(0.5f, 0.52f, 0.55f));
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Custom;
            RenderSettings.ambientProbe = sh;
            DynamicGI.UpdateEnvironment();

            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.transform.position = new Vector3(0.5f, 3.2f, -10.5f);
            cam.transform.rotation = Quaternion.Euler(14, 0, 0);
            cam.fieldOfView = 45;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.78f, 0.86f, 0.92f);

            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(outPath, tex.EncodeToPNG());
            Debug.Log("[ArtPreview] saved " + outPath);
        }
    }
}
