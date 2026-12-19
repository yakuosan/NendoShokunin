using System.Collections.Generic;
using System.IO;
using Nendo.Core;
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
            "JellyBlock", "CookieSteps", "ToyBlocks", "ClockTower", "CloudPlatform", "SkyRock", "BasaltColumns", "Enemy_Nigori",
            "Enemy_Dorokko", "Enemy_Katabutsu", "Enemy_Doronage", "Enemy_Irosui", "Boss_Dekahei", "Boss_Wataame", "Boss_Buriki",
            "Boss_Raiun", "Boss_NigoriOu", "NPC_Villager", "NPC_Oyakata", "NPC_Villager_B", "NPC_Villager_C" };

        /// <summary>粘土の道具 9 種（tools/blender/clay_tools.py）。道具ごとに、並べる形の名前（小・中・大・崩れかけ）。</summary>
        static readonly (string tool, string[] forms)[] ToolForms =
        {
            ("Ball", new[] { "" }), ("Hammer", new[] { "" }), ("Shield", new[] { "" }), ("Boomerang", new[] { "" }),
            ("Umbrella", new[] { "_Closed", "_Open" }), ("Spring", new[] { "_Held", "_Placed" }), ("Decoy", new[] { "_Held", "_Placed" }),
            ("Ladder", new[] { "" }), ("Board", new[] { "" }),
        };

        static List<string> ToolNames(string tool, string[] forms)
        {
            var list = new List<string>();
            foreach (var f in forms) foreach (var s in new[] { "S", "M", "L" }) list.Add($"Tool_{tool}_{s}{f}");
            list.Add($"Tool_{tool}_Crumbled");
            return list;
        }

        static IEnumerable<string> AllModels()
        {
            foreach (var m in Models) yield return m;
            foreach (var (tool, forms) in ToolForms) foreach (var n in ToolNames(tool, forms)) yield return n;
        }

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
            // T-110：泉の番人でか兵（腕が地面に刺さった姿、広がる波、肩に立てかけたはしご）
            if (R1.Boss != null)
            {
                var bp = R1.Boss.transform.position;
                R1.Boss.Preview(BossState.Stuck, 1.0f, 7.5f);
                PlacedTool.SpawnAt(root, "ladder", 1, bp + new Vector3(0, 0, -BossDekahei.BodySize.z * 0.5f), Vector3.forward);
                hero.transform.position = bp + new Vector3(0.3f, BossDekahei.BodyHeight, -0.6f);
                hero.transform.rotation = Quaternion.Euler(0, 180, 0);
                Shot(bp + new Vector3(-9f, 5.5f, -11f), bp + new Vector3(0, 2.0f, -1f), "_w");
                R1.Boss.Preview(BossState.Windup, 0.8f, -1f);
                hero.transform.position = bp + new Vector3(2.5f, 0, -8f);
                Shot(bp + new Vector3(6f, 3.0f, -14f), bp + new Vector3(0, 2.5f, 0), "_x");
            }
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
            // キャラクター（骨はまだない）を、ほかの物と離して並べて描く：手前の列は敵と住人、奥の列はボス
            color.Restore("cast", new Vector3(400f, 0, 0), 60f, instant: true);
            color.Push();
            var floor2 = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor2.transform.SetParent(gal, false);
            floor2.transform.position = new Vector3(400f, 0, 0);
            floor2.transform.localScale = new Vector3(6, 1, 4);
            floor2.GetComponent<Renderer>().sharedMaterial = art.stone;
            string[] small = { "Enemy_Nigori", "Enemy_Dorokko", "Enemy_Katabutsu", "Enemy_Doronage", "Enemy_Irosui", "NPC_Villager", "NPC_Oyakata", "NPC_Villager_B", "NPC_Villager_C" };
            for (int i = 0; i < small.Length; i++)
                art.Place(small[i], gal, new Vector3(391f + i * 3f, small[i] == "Enemy_Irosui" ? 0.8f : 0f, -10f), 180f);
            string[] bosses = { "Boss_Dekahei", "Boss_Wataame", "Boss_Buriki", "Boss_Raiun", "Boss_NigoriOu" };
            for (int i = 0; i < bosses.Length; i++)
                art.Place(bosses[i], gal, new Vector3(388f + i * 6f, bosses[i] == "Boss_Raiun" ? 2.0f : 0f, 2f), 180f);
            Shot(new Vector3(400f, 1.7f, -20f), new Vector3(400f, 0.8f, -10f), "_q");
            Shot(new Vector3(400f, 4.0f, -16f), new Vector3(400f, 2.7f, 2f), "_r");
            // T-109：敵の動き（左から うろうろ・追う・ため・攻撃・すき・ぺたん）。奥はにごり兵、手前はどろっこ
            foreach (Transform c in gal) if (c.name.StartsWith("Enemy_") || c.name.StartsWith("NPC_")) c.gameObject.SetActive(false);
            var poses = new[] { (EnemyState.Wander, 0f, 0.3f), (EnemyState.Chase, 0f, 0.55f), (EnemyState.Windup, 0.5f, 0f),
                                (EnemyState.Attack, 0.12f, 0f), (EnemyState.Recover, 0.4f, 0f), (EnemyState.Dying, 0.3f, 0f) };
            for (int i = 0; i < poses.Length; i++)
            {
                var n = Enemy.Spawn(gal, new Vector3(393f + i * 2.8f, 0, -9f), "nigori");
                n.transform.rotation = Quaternion.Euler(0, 200, 0);
                n.Preview(poses[i].Item1, poses[i].Item2, poses[i].Item3);
                var d = Enemy.Spawn(gal, new Vector3(394.2f + i * 2.4f, 0, -12f), "dorokko");
                d.transform.rotation = Quaternion.Euler(0, 200, 0);
                d.Preview(poses[i].Item1, poses[i].Item2, poses[i].Item3);
            }
            Shot(new Vector3(400.2f, 3.0f, -21.5f), new Vector3(400.2f, 0.5f, -10.5f), "_v");
            // 粘土の道具：小さな道具は 1 行に 1 種（左から 小・中・大・崩れかけ）、はしごと板は別の場所
            color.Restore("tools", new Vector3(500f, 0, 0), 60f, instant: true);
            color.Restore("tools2", new Vector3(590f, 0, 0), 70f, instant: true);   // はしごと板、ゲームの中の道具
            color.Push();
            for (int k = 0; k < 2; k++)
            {
                var fl = GameObject.CreatePrimitive(PrimitiveType.Plane);
                fl.transform.SetParent(gal, false);
                fl.transform.position = new Vector3(k == 0 ? 500f : 560f, 0, 0);
                fl.transform.localScale = new Vector3(4, 1, 4);
                fl.GetComponent<Renderer>().sharedMaterial = art.stone;
            }
            int row = 0;
            foreach (var (tool, forms) in ToolForms)
            {
                bool big = tool == "Ladder" || tool == "Board";
                var names = ToolNames(tool, forms);
                for (int i = 0; i < names.Count; i++)
                {
                    Vector3 at = big
                        ? new Vector3(548f + i * 2.4f, 0, tool == "Board" ? -5f : 2f)
                        : new Vector3(494f + i * 1.9f, 0, -12f + row * 2.6f);
                    var go = art.Place(names[i], gal, at, 180f);
                    if (go == null) continue;
                    // 手に持つ物は原点が握る位置なので、いちばん下を床にそろえて並べる
                    var b = new Bounds(at, Vector3.zero);
                    foreach (var r in go.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds);
                    go.transform.position += Vector3.up * (0f - b.min.y);
                }
                if (!big) row++;
            }
            var heroRef = GameObject.CreatePrimitive(PrimitiveType.Cube);
            heroRef.transform.SetParent(gal, false);
            heroRef.transform.position = new Vector3(491.5f, 0.6f, -12f);
            heroRef.transform.localScale = new Vector3(0.7f, 1.2f, 0.7f);
            heroRef.GetComponent<Renderer>().sharedMaterial = Greybox.Grey(0.7f);
            var heroRef2 = Object.Instantiate(heroRef, gal);
            heroRef2.transform.position = new Vector3(545.5f, 0.6f, 2f);
            Shot(new Vector3(500.5f, 5.5f, -20f), new Vector3(500.5f, 0.2f, -5.5f), "_s");
            Shot(new Vector3(552f, 3.2f, -15f), new Vector3(552f, 1.3f, -1f), "_t");
            // ゲームの中の道具：手前は持つ形（中、柄を立てて）、まん中は置いた形、奥は崩れかけ（消える前の 10 秒）
            var fl3 = GameObject.CreatePrimitive(PrimitiveType.Plane);
            fl3.transform.SetParent(gal, false);
            fl3.transform.position = new Vector3(620f, 0, 0);
            fl3.transform.localScale = new Vector3(4, 1, 4);
            fl3.GetComponent<Renderer>().sharedMaterial = art.stone;
            string[] types = { "ball", "hammer", "shield", "boomerang", "umbrella", "spring", "decoy", "ladder", "board" };
            for (int i = 0; i < types.Length; i++)
            {
                var piv = new GameObject("Held_" + types[i]).transform;
                piv.SetParent(gal, false);
                piv.position = new Vector3(612f + i * 1.9f, 0.05f, -8f);
                piv.rotation = Quaternion.Euler(0, 180, 0);
                ToolVisual.Dress(piv, types[i], 1, 1.05f);
                var bb = new Bounds(piv.position, Vector3.zero);
                foreach (var r in piv.GetComponentsInChildren<Renderer>()) bb.Encapsulate(r.bounds);
                piv.position += Vector3.up * (0f - bb.min.y);
            }
            for (int s = 0; s < 3; s++)
                for (int c = 0; c < 2; c++)
                {
                    float z = c == 0 ? -2f : 4f;
                    var a = PlacedTool.SpawnAt(gal, "ladder", s, new Vector3(610f + s * 1.6f, 0, z), Vector3.forward);
                    var sp = PlacedTool.SpawnAt(gal, "spring", s, new Vector3(617f + s * 1.6f, 0, z - 0.5f), Vector3.forward);
                    var bd = PlacedTool.SpawnAt(gal, "board", s, new Vector3(623.5f + s * 1.8f, 0.08f, z - 0.5f), Vector3.forward);
                    if (c == 1) { a.Crumble(); sp.Crumble(); bd.Crumble(); }
                }
            var heroRef3 = Object.Instantiate(heroRef, gal);
            heroRef3.transform.position = new Vector3(609.5f, 0.6f, -8f);
            Shot(new Vector3(619f, 5.0f, -17f), new Vector3(619f, 0.8f, -1f), "_u");
            // T-118：フォント（M PLUS Rounded 1c）で日本語が出るか。中は Medium、太字は ExtraBold にこげ茶の縁取り
            var med = Resources.Load<TMPro.TMP_FontAsset>("Fonts/Rounded_Medium SDF");
            var bold = Resources.Load<TMPro.TMP_FontAsset>("Fonts/Rounded_ExtraBold SDF");
            void Label(string s, TMPro.TMP_FontAsset f, Vector3 at, float size, bool outline)
            {
                var go = new GameObject("Label");
                go.transform.SetParent(gal, false);
                go.transform.position = at;
                var t = go.AddComponent<TMPro.TextMeshPro>();
                t.font = f; t.text = s; t.fontSize = size; t.alignment = TMPro.TextAlignmentOptions.Center;
                t.rectTransform.sizeDelta = new Vector2(24f, 2f); t.enableWordWrapping = false;
                t.color = outline ? Color.white : new Color(0.227f, 0.165f, 0.125f);
                if (outline) { t.fontMaterial.EnableKeyword("OUTLINE_ON"); t.outlineColor = new Color32(0x3A, 0x2A, 0x20, 255); t.outlineWidth = 0.3f; }
                t.ForceMeshUpdate();
            }
            Label("ねんど職人　こねる・使う・ジャンプ", med, new Vector3(500f, 2.6f, -18f), 7f, false);
            Label("はしごの型を見つけた！　45%", bold, new Vector3(500f, 1.6f, -18f), 7f, false);
            Label("100　+20　にごり兵", bold, new Vector3(500f, 0.5f, -18f), 9f, true);
            Shot(new Vector3(500f, 1.6f, -25f), new Vector3(500f, 1.6f, -18f), "_y");
            Debug.Log($"[VillageSetup] captured props {L.PropTriangles} tris, terrain {L.Terrain.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3} tris");
        }

        public static ArtSet EnsureArtSet()
        {
            var set = AssetDatabase.LoadAssetAtPath<ArtSet>(ArtSetPath);
            if (set == null) { set = ScriptableObject.CreateInstance<ArtSet>(); AssetDatabase.CreateAsset(set, ArtSetPath); }
            set.models = new List<ArtSet.Entry>();
            foreach (var m in AllModels())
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
