using System.IO;
using Nendo.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Nendo.EditorTools
{
    /// <summary>
    /// 見た目の確かめ（T-104）：モックの「探検中」に近い村の一角を組み、描いて保存する。三角形の数も出す（設計 8.2）。
    /// tools/unity.sh -quit -executeMethod Nendo.EditorTools.LookDev.Capture -previewOut &lt;png&gt;
    /// </summary>
    public static class LookDev
    {
        public const string WorldDir = "Assets/_Project/Resources/World";

        /// <summary>世界の質感（地面・水・草・空）。なければ作る。</summary>
        public static void EnsureWorldMaterials()
        {
            Directory.CreateDirectory(WorldDir);
            const string tex = "Assets/_Project/Art/Textures";
            Material Make(string name, string shader, System.Action<Material> setup)
            {
                string p = $"{WorldDir}/{name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(p);
                if (m == null) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, p); }
                setup(m);
                EditorUtility.SetDirty(m);
                return m;
            }
            Texture2D T(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{tex}/{n}.png");
            Make("Terrain", "Nendo/Terrain", m =>
            {
                m.SetTexture("_GroundTex", T("ground_d")); m.SetTexture("_GroundNormal", T("ground_n"));
                m.SetTexture("_RockTex", T("stone_d")); m.SetTexture("_RockNormal", T("stone_n"));
                m.SetFloat("_RockScale", 0.9f);
                m.SetFloat("_GroundScale", 0.35f);
            });
            Make("Water", "Nendo/Water", m => m.SetTexture("_NormalTex", T("plaster_n")));
            var grass = NendoModelPostprocessor.CreateFoliage($"{WorldDir}/Grass.mat", NendoModelPostprocessor.ParseHex("7da24a"), "grass");
            grass.SetFloat("_Wind", 0.12f);
            grass.SetFloat("_Cutoff", 0.4f);
            Make("Sky", "Skybox/Procedural", m =>
            {
                m.SetFloat("_SunSize", 0.03f);
                m.SetFloat("_AtmosphereThickness", 0.8f);
                m.SetColor("_SkyTint", new Color(0.55f, 0.68f, 0.85f));
                m.SetColor("_GroundColor", new Color(0.55f, 0.6f, 0.62f));
                m.SetFloat("_Exposure", 1.15f);
            });
            AssetDatabase.SaveAssets();
        }

        // 見た目の確かめ用の地形：なだらかな丘、川、奥の崖（モックと同じ並び）
        static float H(float x, float z)
        {
            float h = (Mathf.PerlinNoise(x * 0.06f + 3.1f, z * 0.06f + 7.7f) - 0.5f) * 0.9f;
            float river = 7f + 0.8f * Mathf.Sin(x * 0.18f);
            h -= 1.1f * Mathf.Exp(-Mathf.Pow((z - river) / 1.3f, 2));
            float cliff = 16.5f + 1.8f * Mathf.Sin(x * 0.15f) + 1.2f * (Mathf.PerlinNoise(x * 0.25f, 3.1f) - 0.5f);
            float k = Mathf.Clamp01((z - (cliff - 0.7f)) / 1.4f);
            h += 3f * k * k * (3 - 2 * k);
            return h;
        }

        public static void Capture()
        {
            string outPath = null;
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-previewOut") outPath = args[i + 1];
            outPath = outPath ?? Path.GetFullPath("lookdev.png");
            AssetDatabase.Refresh();
            ShaderUtil.allowAsyncCompilation = false;
            NendoModelPostprocessor.ReimportArt();
            EnsureWorldMaterials();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("World").transform;
            var terrainMat = AssetDatabase.LoadAssetAtPath<Material>($"{WorldDir}/Terrain.mat");
            var terrain = TerrainPatch.Build(root, new Vector2(-40, -20), new Vector2(40, 60), 0.5f, H, terrainMat);
            var water = GameObject.CreatePrimitive(PrimitiveType.Plane);
            water.transform.position = new Vector3(0, -0.45f, 7);
            water.transform.localScale = new Vector3(8, 1, 0.5f);
            water.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{WorldDir}/Water.mat");
            int tris = 0;
            GameObject Put(string model, float x, float z, float rot = 0, float s = 1)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Art/Models/{model}.fbx");
                var go = (GameObject)Object.Instantiate(prefab, root);
                go.transform.position = new Vector3(x, H(x, z) - 0.05f, z);
                go.transform.rotation = Quaternion.Euler(0, rot, 0);
                go.transform.localScale = Vector3.one * s;
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>()) tris += mf.sharedMesh.triangles.Length / 3;
                foreach (var sm in go.GetComponentsInChildren<SkinnedMeshRenderer>()) tris += sm.sharedMesh.triangles.Length / 3;
                return go;
            }
            Put("House", -6.5f, 3.2f, 160);
            Put("House", 5.2f, 2.8f, 200, 1.1f);
            Put("House", 9.5f, 12.5f, 190);
            Put("House", -4f, 21f, 170, 0.95f);
            Put("Tree_Cards", -10f, 0f, 0, 1.1f);
            Put("Tree_Cards_B", 12f, 4f, 40);
            Put("Tree_Cards", -12f, 9f, 80, 1.0f);
            Put("Tree_Cards_B", 14f, 11f, 200, 1.1f);
            Put("Tree_Cards", -6.5f, 13f, 120, 0.9f);
            Put("Tree_Cards_B", 5f, 24f, 10, 1.2f);
            Put("Fence", -2f, -0.4f, 20);
            Put("Crate", 3.4f, 0.6f, 10); Put("Crate", 3.9f, 1.2f, 40); Put("Barrel", 4.4f, 0f);
            Put("Rock", -5f, 7.5f, 0, 0.7f); Put("Rock", 6.5f, 7f, 90, 0.6f); Put("Rock", 9f, 15.8f, 30, 0.8f);
            Put("ClayPuddle", 2.6f, 1.6f);
            Put("ClaySpring", -1.5f, -3.5f);
            var hero = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Resources/Hero/Hero_A.prefab"), root);
            hero.transform.position = new Vector3(0.6f, H(0.6f, -1f), -1f);
            hero.transform.rotation = Quaternion.Euler(0, 10, 0);
            foreach (var sm in hero.GetComponentsInChildren<SkinnedMeshRenderer>()) tris += sm.sharedMesh.triangles.Length / 3;

            var sun = Atmosphere.Apply(AssetDatabase.LoadAssetAtPath<Material>($"{WorldDir}/Sky.mat"));
            var sh = new UnityEngine.Rendering.SphericalHarmonicsL2();
            sh.AddAmbientLight(new Color(0.55f, 0.6f, 0.65f));
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Custom;
            RenderSettings.ambientProbe = sh;
            DynamicGI.UpdateEnvironment();

            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.transform.position = new Vector3(-2.0f, H(-2f, -6.2f) + 2.4f, -6.2f);
            cam.transform.LookAt(new Vector3(1.6f, 0.9f, 6f));
            cam.fieldOfView = 55;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.farClipPlane = 200;

            var grass = new GrassField(AssetDatabase.LoadAssetAtPath<Material>($"{WorldDir}/Grass.mat"), new Vector2(-30, -15), new Vector2(30, 45), 3.5f, H,
                (x, z) => Mathf.Abs(z - (7f + 0.8f * Mathf.Sin(x * 0.18f))) > 1.6f, 99);
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            cam.targetTexture = rt;
            int grassDrawn = 0;
            void Shot(string path)
            {
                grassDrawn = grass.Draw(cam);
                cam.Render();
                RenderTexture.active = rt;
                var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                t.Apply();
                File.WriteAllBytes(path, t.EncodeToPNG());
            }
            if (System.Array.IndexOf(args, "-colorWave") >= 0)
            {
                // T-105：色が戻る様子。泉から 4秒かけて色が広がる（0, 1, 2, 4 秒）
                var world = new GameObject("ColorWorld").AddComponent<ColorWorld>();
                world.Logic.Restore("village", -1.5f, -3.5f, 45f);
                float now = 0;
                foreach (float at in new[] { 0f, 1f, 2f, 4f })
                {
                    while (now < at - 1e-4f) { world.Logic.Step(0.02f); now += 0.02f; }
                    world.Push();
                    Shot(outPath.Replace(".png", $"_{at:0}s.png"));
                }
                world.GreyWorld = false;
                world.Push();
                Shader.SetGlobalFloat("_NendoGreyOn", 0f);
            }
            else Shot(outPath);
            int terrainTris = terrain.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3;
            Debug.Log($"[LookDev] saved {outPath} props {tris} tris, terrain {terrainTris} tris, grass {grassDrawn}/{grass.Count} clumps x4 tris = {grassDrawn * 4}");
        }
    }
}
