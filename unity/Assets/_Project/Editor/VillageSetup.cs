using System.Collections.Generic;
using System.IO;
using Nendo.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Nendo.EditorTools
{
    /// <summary>
    /// 村（地方0）の場面と、場面で使うモデルの一覧を作る（T-106）。
    /// tools/unity.sh -quit -executeMethod Nendo.EditorTools.VillageSetup.Run
    /// </summary>
    public static class VillageSetup
    {
        public const string VillageScene = "Assets/_Project/Scenes/Village.unity";
        const string ArtSetPath = LookDev.WorldDir + "/ArtSet.asset";
        static readonly string[] Models = { "House", "Tree_Cards", "Tree_Cards_B", "Fence", "Crate", "Barrel", "Rock", "ClayPuddle", "ClaySpring", "Bridge", "Cliff_A", "Cliff_B", "Waterfall", "StonePedestal", "ColorFountain", "Well",
            "JellyBlock", "CookieSteps", "ToyBlocks", "ClockTower", "CloudPlatform", "SkyRock", "BasaltColumns", "Enemy_Nigori" };

        public static void Run()
        {
            AssetDatabase.Refresh();
            ShaderUtil.allowAsyncCompilation = false;
            NendoModelPostprocessor.ReimportArt();
            LookDev.EnsureWorldMaterials();
            EnsureArtSet();
            EnsureScene();
            AssetDatabase.SaveAssets();
            Debug.Log("[VillageSetup] done");
        }

        /// <summary>村の見た目の確かめ（2つの視点）。-previewOut の名前に _a / _b を付けて保存する。</summary>
        public static void Capture()
        {
            string outPath = null;
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-previewOut") outPath = args[i + 1];
            outPath = outPath ?? Path.GetFullPath("village.png");
            Run();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var art = ArtSet.Load();
            Atmosphere.Apply(art.sky);
            var sh = new UnityEngine.Rendering.SphericalHarmonicsL2();
            sh.AddAmbientLight(new Color(0.55f, 0.6f, 0.65f));
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Custom;
            RenderSettings.ambientProbe = sh;
            DynamicGI.UpdateEnvironment();
            var root = new GameObject("World").transform;
            var L = Village.Build(root, art);
            var R1 = Region1.Build(root, art);
            var color = new GameObject("ColorWorld").AddComponent<ColorWorld>();
            color.Restore("village", Vector3.zero, VillageBootstrap.VillageColorRadius, instant: true);
            color.Push();
            var hero = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Resources/Hero/Hero_A.prefab"), root);
            hero.transform.position = L.PlayerStart + new Vector3(0, 0, 4f);
            var enemy = (GameObject)Object.Instantiate(art.Model("Enemy_Nigori"), root);
            enemy.transform.position = new Vector3(Village.EnemyPos.x, Village.Height(Village.EnemyPos.x, Village.EnemyPos.z), Village.EnemyPos.z);
            enemy.transform.rotation = Quaternion.Euler(0, 180, 0);
            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.fieldOfView = 55;
            cam.farClipPlane = 200;
            cam.clearFlags = CameraClearFlags.Skybox;
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            cam.targetTexture = rt;
            void Shot(Vector3 pos, Vector3 look, string suffix)
            {
                cam.transform.position = pos;
                cam.transform.LookAt(look);
                L.Grass?.Draw(cam);
                R1.Grass?.Draw(cam);
                cam.Render();
                RenderTexture.active = rt;
                var t = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                t.Apply();
                File.WriteAllBytes(outPath.Replace(".png", suffix + ".png"), t.EncodeToPNG());
            }
            Shot(new Vector3(0, 4.5f, -29f), new Vector3(0, 0.5f, -6f), "_a");   // 出発点から北（柵と的）
            Shot(new Vector3(-1.2f, 1.5f, -22.2f), new Vector3(-4f, 0.35f, -25f), "_h");   // 粘土の泉（主人公の目線）
            Shot(new Vector3(-6f, 5.5f, -2f), new Vector3(1f, 0.5f, 18f), "_b");  // 的あてから高台と門
            float cz = Region1.CenterZ;
            Shot(new Vector3(0, 6f, 24f), new Vector3(0, 0.5f, 60f), "_c");               // 村の門から南（地方1は灰色）
            Shot(new Vector3(6f, 7f, cz - 24f), new Vector3(-8f, 0f, cz - 4f), "_d");      // 川と橋
            Shot(new Vector3(14f, 6f, cz + 1f), new Vector3(26f, 2f, cz + 14f), "_e");     // 滝と崖
            color.Restore("green", Region1.World(Region1.Fountain), 70f, instant: true);
            color.Push();
            Shot(new Vector3(6f, 7f, cz - 24f), new Vector3(-8f, 0f, cz - 4f), "_f");      // 色が戻ったあと
            // T-108：崖に立てかけたはしご（中 3m）、ばね、板
            var lx = 3f;
            var wallFoot = new Vector3(lx, Region1.Height(lx, cz + 12.9f), cz + Region1.CliffLZ - 0.5f);
            PlacedTool.SpawnAt(root, "ladder", 1, wallFoot, Vector3.forward);
            PlacedTool.SpawnAt(root, "spring", 2, Region1.World(new Vector2(-2.5f, 11.5f)), Vector3.forward);
            PlacedTool.SpawnAt(root, "board", 1, Region1.World(new Vector2(7.5f, 10.5f)) + Vector3.up * 0.1f, Vector3.right);
            hero.transform.position = new Vector3(lx, wallFoot.y, cz + 12.6f);
            hero.transform.rotation = Quaternion.identity;
            Shot(new Vector3(-3f, 3.2f, cz + 5.5f), new Vector3(2f, 1.8f, cz + 13f), "_g");
            // 世界の物の確かめ：色の泉、石の台、村の家と井戸
            var fz = Region1.World(Region1.Fountain);
            Shot(fz + new Vector3(3.5f, 2.3f, -4.5f), fz + new Vector3(0, 1.0f, 0), "_i");
            var pz = Region1.World(Region1.Drops[2]);
            Shot(pz + new Vector3(3.0f, 1.9f, -3.6f), pz + new Vector3(0, 0.5f, 0), "_j");
            Shot(new Vector3(-9f, 2.2f, -13.5f), new Vector3(-16.5f, 1.4f, -20f), "_k");
            Shot(new Vector3(9.5f, 1.6f, -17.5f), new Vector3(6.5f, 0.9f, -21f), "_l");
            var wf = new Vector3(Region1.Pool.x, Region1.Base, Region1.CenterZ + 7.5f);
            Shot(wf + new Vector3(-2.5f, 1.4f, -1.5f), wf + new Vector3(0.5f, 1.4f, 5.5f), "_m");
            // 地方2〜5の地形の物を、島の外に並べて描く（地方を作る T-201〜204 で使う）
            var gal = new GameObject("Gallery").transform;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.transform.SetParent(gal, false);
            floor.transform.position = new Vector3(300f, 0, 0);
            floor.transform.localScale = new Vector3(8, 1, 4);
            floor.GetComponent<Renderer>().sharedMaterial = art.stone;
            string[] galNames = { "JellyBlock", "CookieSteps", "ToyBlocks", "ClockTower", "CloudPlatform", "SkyRock", "BasaltColumns" };
            for (int i = 0; i < galNames.Length; i++)
            {
                bool floating = galNames[i] == "CloudPlatform" || galNames[i] == "SkyRock";
                var at = new Vector3(282f + i * 6f, floating ? 3.0f : 0f, 0);
                art.Place(galNames[i], gal, at, 180f);
                var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                box.transform.SetParent(gal, false);
                box.transform.position = at + new Vector3(2.2f, 0.6f, -1.5f);
                box.transform.localScale = new Vector3(0.7f, 1.2f, 0.7f);
                var bm = Greybox.Grey(0.8f);
                bm.color = new Color(0.85f, 0.64f, 0.48f);
                box.GetComponent<Renderer>().sharedMaterial = bm;
            }
            color.Restore("gallery", new Vector3(300f, 0, 0), 60f, instant: true);   // 並べた物は色つきで見る
            color.Push();
            Shot(new Vector3(300f, 9f, -24f), new Vector3(300f, 2.5f, 0), "_n");
            Shot(new Vector3(287f, 3.5f, -11f), new Vector3(290f, 1.6f, 0), "_o");
            Shot(new Vector3(313f, 3.5f, -11f), new Vector3(310f, 1.8f, 0), "_p");
            Debug.Log($"[VillageSetup] captured props {L.PropTriangles} tris, terrain {L.Terrain.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3} tris");
        }

        public static ArtSet EnsureArtSet()
        {
            var set = AssetDatabase.LoadAssetAtPath<ArtSet>(ArtSetPath);
            if (set == null) { set = ScriptableObject.CreateInstance<ArtSet>(); AssetDatabase.CreateAsset(set, ArtSetPath); }
            set.models = new List<ArtSet.Entry>();
            foreach (var m in Models)
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Art/Models/{m}.fbx");
                if (go != null) set.models.Add(new ArtSet.Entry { name = m, model = go });
                else Debug.LogWarning($"[VillageSetup] model not found: {m}");
            }
            set.terrain = AssetDatabase.LoadAssetAtPath<Material>($"{LookDev.WorldDir}/Terrain.mat");
            set.water = AssetDatabase.LoadAssetAtPath<Material>($"{LookDev.WorldDir}/Water.mat");
            set.grass = AssetDatabase.LoadAssetAtPath<Material>($"{LookDev.WorldDir}/Grass.mat");
            set.sky = AssetDatabase.LoadAssetAtPath<Material>($"{LookDev.WorldDir}/Sky.mat");
            set.stone = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/stone__8b8478.mat");
            set.wood = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/wood__7a4a2a.mat");
            set.glow = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Materials/glow__ffd36a.mat");
            EditorUtility.SetDirty(set);
            return set;
        }

        static void EnsureScene()
        {
            var scene = File.Exists(VillageScene)
                ? EditorSceneManager.OpenScene(VillageScene, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            if (Object.FindObjectOfType<VillageBootstrap>() == null)
                new GameObject("Bootstrap").AddComponent<VillageBootstrap>();
            // 太陽は Atmosphere が作るので、はじめからある光は消す
            foreach (var l in Object.FindObjectsOfType<Light>()) Object.DestroyImmediate(l.gameObject);
            EditorSceneManager.SaveScene(scene, VillageScene);
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            list.RemoveAll(x => x.path == VillageScene);
            list.Insert(0, new EditorBuildSettingsScene(VillageScene, true));
            if (!list.Exists(x => x.path == ProjectSetup.PrototypeScene)) list.Add(new EditorBuildSettingsScene(ProjectSetup.PrototypeScene, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
