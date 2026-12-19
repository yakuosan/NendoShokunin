using System.Collections;
using System.IO;
using Nendo.Core;
using Nendo.Game;
using Nendo.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Nendo.Tests
{
    /// <summary>T-112：HUD の見た目の確かめ（絵を保存するだけ）。NENDO_CAPTURE を指定したときだけ動く。</summary>
    public class HudCapture
    {
        [UnityTest]
        public IEnumerator Capture_Hud()
        {
            string dir = System.Environment.GetEnvironmentVariable("NENDO_CAPTURE");
            if (string.IsNullOrEmpty(dir)) { Assert.Ignore("NENDO_CAPTURE がないので飛ばす"); yield break; }
            Directory.CreateDirectory(dir);
            var scene = SceneManager.CreateScene("HudCap", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(scene);
            var root = new GameObject("Root").transform;
            var loop = new GameObject("SimLoop").AddComponent<SimLoop>();
            loop.transform.SetParent(root);
            loop.PhysicsWorld = scene.GetPhysicsScene();
            loop.Paused = true;
            loop.Source = new ReplayInput(new System.Collections.Generic.List<InputFrame>());
            Greybox.BuildRoom(root);
            var player = Greybox.SpawnPlayer(root, new Vector3(0, 0.05f, -12));
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.Euler(45, 150, 0);
            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.transform.SetParent(root);
            cam.transform.position = player.transform.position + new Vector3(0, 2.2f, -4f);
            cam.transform.LookAt(player.transform.position + Vector3.up * 0.8f);
            var rt = new RenderTexture(1600, 900, 24) { antiAliasing = 4 };
            cam.targetTexture = rt;

            var hud = new GameObject("Hud").AddComponent<Hud>();
            var menu = new GameObject("KneadMenu").AddComponent<KneadMenu>();
            var touch = new GameObject("Touch").AddComponent<TouchControls>();
            touch.ForceVisible = false;
            var knead = player.GetComponent<PlayerKnead>();
            var gauge = player.GetComponent<PlayerClay>().Gauge;
            yield return null;
            foreach (var c in Object.FindObjectsOfType<Canvas>())
            {
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = cam;
                c.planeDistance = 0.5f + (200 - c.sortingOrder) * 0.002f;
            }
            cam.nearClipPlane = 0.1f;

            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            IEnumerator Shot(string name)
            {
                for (int i = 0; i < 3; i++) yield return null;
                Canvas.ForceUpdateCanvases();
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                tex.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            }

            // 1) PC：ハート2つ、粘土45、ハンマー中（残り少なくてひび）、型を見つけた知らせ
            player.GetComponent<PlayerHealth>().Hurt(1, player.transform.position + Vector3.forward);
            gauge.Add(45);
            knead.Logic.AddMold("ladder");
            knead.Logic.AddMold("ball");
            knead.Equip(new ToolInstance("hammer", 1, 2));
            GameState.OnMold?.Invoke("ladder");
            hud.ShowPick(2);   // 数字キーで はしご を選んだところ
            yield return Shot("hud_pc");

            // 2) PC：こねている（はしご・中、減る分をゲージに出す）
            Assert.IsTrue(knead.Logic.Begin());
            knead.Logic.Hold(0.1f, 1f, 0.2f);
            knead.Logic.Hold(0.7f, 0, 0);
            yield return Shot("hud_knead");
            knead.Logic.Cancel();

            // 3) スマホ：左下の道具はなし、ボタンに道具の絵
            hud.ForceMobile = true;
            touch.ForceVisible = true;
            touch.Live = new LiveInput();
            gauge.Add(100);
            yield return Shot("hud_phone");
            Time.timeScale = 1f;
            SceneManager.UnloadSceneAsync(scene);
        }

        /// <summary>T-113：村の中で、村人の吹き出し（日本語の3行と、英語）。</summary>
        [UnityTest]
        public IEnumerator Capture_Talk()
        {
            string dir = System.Environment.GetEnvironmentVariable("NENDO_CAPTURE");
            if (string.IsNullOrEmpty(dir)) { Assert.Ignore("NENDO_CAPTURE がないので飛ばす"); yield break; }
            Directory.CreateDirectory(dir);
            var scene = SceneManager.CreateScene("TalkCap", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(scene);
            var art = ArtSet.Load();
            var root = new GameObject("Root").transform;
            var loop = new GameObject("SimLoop").AddComponent<SimLoop>();
            loop.transform.SetParent(root);
            loop.PhysicsWorld = scene.GetPhysicsScene();
            loop.Paused = true;
            loop.Source = new ReplayInput(new System.Collections.Generic.List<InputFrame>());
            if (art != null && art.sky != null) Atmosphere.Apply(art.sky);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.62f);
            var L = Village.Build(root, art);
            var color = new GameObject("ColorWorld").AddComponent<ColorWorld>();
            color.Restore("village", Vector3.zero, VillageBootstrap.VillageColorRadius, instant: true);
            color.Push();
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(45, 150, 0);
            var player = Greybox.SpawnPlayer(root, Vector3.zero);
            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.transform.SetParent(root);
            cam.fieldOfView = 55;
            var rt = new RenderTexture(1600, 900, 24) { antiAliasing = 4 };
            cam.targetTexture = rt;
            var hud = new GameObject("Hud").AddComponent<Hud>();
            var bubbles = new GameObject("Bubbles").AddComponent<SpeechBubbles>();
            bubbles.Cam = cam;
            yield return null;
            foreach (var c in Object.FindObjectsOfType<Canvas>())
            {
                c.renderMode = RenderMode.ScreenSpaceCamera;
                c.worldCamera = cam;
                c.planeDistance = 0.5f + (200 - c.sortingOrder) * 0.002f;
            }
            cam.nearClipPlane = 0.1f;
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);

            IEnumerator Shot(Villager v, Vector3 from, string name)
            {
                foreach (var o in L.Villagers) o.Logic.Reset();
                var p = v.transform.position + from;
                p.y = Village.Height(p.x, p.z) + 0.05f;
                player.transform.position = p;
                player.GetComponent<Rigidbody>().position = p;
                var look = v.transform.position - p; look.y = 0;
                player.transform.rotation = Quaternion.LookRotation(look);
                cam.transform.position = p - look.normalized * 3.6f + Vector3.up * 2.1f + Vector3.Cross(Vector3.up, look.normalized) * 0.9f;
                cam.transform.LookAt(v.transform.position + Vector3.up * 1.2f);
                for (int i = 0; i < 20; i++) yield return null;
                Canvas.ForceUpdateCanvases();
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                tex.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            }

            Villager Find(string id) { foreach (var v in L.Villagers) if (v.Id == id) return v; return null; }
            yield return Shot(Find("well"), new Vector3(-1.9f, 0, 0.9f), "talk_ja");
            Nendo.Game.Tune.Text.Current = TextTable.Lang.En;
            yield return Shot(Find("gate"), new Vector3(0.6f, 0, -2.1f), "talk_en");
            Nendo.Game.Tune.Text.Current = TextTable.Lang.Ja;
            yield return Shot(Find("oyakata"), new Vector3(1.4f, 0, -1.6f), "talk_oyakata");
            SceneManager.UnloadSceneAsync(scene);
        }

        /// <summary>T-115：タイトル・確認・メニュー・地図・記録・設定。</summary>
        [UnityTest]
        public IEnumerator Capture_Screens()
        {
            string dir = System.Environment.GetEnvironmentVariable("NENDO_CAPTURE");
            if (string.IsNullOrEmpty(dir)) { Assert.Ignore("NENDO_CAPTURE がないので飛ばす"); yield break; }
            Directory.CreateDirectory(dir);
            var p = new GameProgress();
            p.UnlockMold("ladder"); p.UnlockMold("spring");
            p.RestoreFountain("green");
            p.CollectDrop("r1.drop1"); p.CollectDrop("r1.drop2"); p.CollectDrop("r1.drop4");
            p.Visit("1");
            p.TouchSpring(Village.SpringId); p.TouchSpring("r1.spring1"); p.TouchSpring("r1.spring2");
            p.LastSpring = "r1.spring2";
            p.EnemiesDefeated = 12; p.ToolsMade = 9;
            string json = SaveSystem.Encode(SaveCodec.Capture(p, 3, 40, new ToolInstance("ladder", 1, 3), TutorialStep.Done));
            GameScreens.Reload = () => { };
            GameSettings.InMemoryOnly = true;
            var rt = new RenderTexture(1600, 900, 24) { antiAliasing = 4 };
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);

            IEnumerator Boot(BootMode mode, string name)
            {
                var sc = SceneManager.CreateScene(name);
                SceneManager.SetActiveScene(sc);
                VillageBootstrap.StoreOverride = new MemorySaveStore { Json = json };
                GameFlow.NextBoot = mode;
                new GameObject("Boot").AddComponent<VillageBootstrap>();
                VillageBootstrap.StoreOverride = null;
                new GameObject("Hud").AddComponent<Hud>();
                new GameObject("Screens").AddComponent<GameScreens>();
                for (int i = 0; i < 4; i++) yield return null;
            }

            IEnumerator Shot(string name)
            {
                var cam = Camera.main;
                cam.targetTexture = rt;
                foreach (var c in Object.FindObjectsOfType<Canvas>())
                {
                    if (c.gameObject.scene != SceneManager.GetActiveScene()) continue;
                    c.renderMode = RenderMode.ScreenSpaceCamera;
                    c.worldCamera = cam;
                    c.planeDistance = 0.5f + (200 - c.sortingOrder) * 0.002f;
                }
                cam.nearClipPlane = 0.1f;
                for (int i = 0; i < 4; i++) yield return null;
                Canvas.ForceUpdateCanvases();
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                tex.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            }

            yield return Boot(BootMode.Title, "ScrTitle");
            var ui = Object.FindObjectOfType<GameScreens>();
            yield return Shot("screen_title");
            ui.NewGame();
            yield return Shot("screen_confirm");
            ui.Back();
            yield return SceneManager.UnloadSceneAsync(SceneManager.GetActiveScene());

            yield return Boot(BootMode.Continue, "ScrGame");
            ui = Object.FindObjectOfType<GameScreens>();
            for (int i = 0; i < 30; i++) yield return null;
            ui.OpenMenu();
            yield return Shot("screen_menu");
            ui.Show(GameScreens.Panel.Map);
            yield return Shot("screen_map");
            ui.Show(GameScreens.Panel.Records);
            yield return Shot("screen_records");
            ui.OpenSettings(GameScreens.Panel.Menu);
            yield return Shot("screen_settings");
            GameSettings.Set(st => st.lang = "en");
            yield return Shot("screen_settings_en");
            GameSettings.Set(st => st.lang = "ja");
            ui.Show(GameScreens.Panel.Menu);
            ui.CloseMenu();
            GameScreens.Reload = () => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            yield return SceneManager.UnloadSceneAsync(SceneManager.GetActiveScene());
        }

        /// <summary>T-117：縦持ちのスマホの「横にしてね」（日本語と英語）。</summary>
        [UnityTest]
        public IEnumerator Capture_Rotate()
        {
            string dir = System.Environment.GetEnvironmentVariable("NENDO_CAPTURE");
            if (string.IsNullOrEmpty(dir)) { Assert.Ignore("NENDO_CAPTURE がないので飛ばす"); yield break; }
            Directory.CreateDirectory(dir);
            var scene = SceneManager.CreateScene("RotCap");
            SceneManager.SetActiveScene(scene);
            var root = new GameObject("Root").transform;
            Greybox.BuildRoom(root);
            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.transform.position = new Vector3(0, 2, -16);
            var rt = new RenderTexture(720, 1280, 24) { antiAliasing = 4 };
            cam.targetTexture = rt;
            RotateOverlay.ForcePortrait = true;
            var ov = new GameObject("Rotate").AddComponent<RotateOverlay>();
            yield return null;
            var c = ov.GetComponentInChildren<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceCamera;
            c.worldCamera = cam;
            c.planeDistance = 0.5f;
            cam.nearClipPlane = 0.1f;
            var tex = new Texture2D(720, 1280, TextureFormat.RGB24, false);
            foreach (var lang in new[] { TextTable.Lang.Ja, TextTable.Lang.En })
            {
                Nendo.Game.Tune.Text.Current = lang;
                UiKit.RefreshTexts();
                for (int i = 0; i < 3; i++) yield return null;
                Canvas.ForceUpdateCanvases();
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 720, 1280), 0, 0);
                tex.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(dir, "rotate_" + lang.ToString().ToLowerInvariant() + ".png"), tex.EncodeToPNG());
            }
            Nendo.Game.Tune.Text.Current = TextTable.Lang.Ja;
            RotateOverlay.ForcePortrait = null;
            Object.Destroy(ov.gameObject);
            yield return null;
            yield return SceneManager.UnloadSceneAsync(scene);
        }

        /// <summary>T-205：盾・おとり人形（寄っていく敵）、開いたかさ・飛んでいるブーメラン。</summary>
        [UnityTest]
        public IEnumerator Capture_Tools()
        {
            string dir = System.Environment.GetEnvironmentVariable("NENDO_CAPTURE");
            if (string.IsNullOrEmpty(dir)) { Assert.Ignore("NENDO_CAPTURE がないので飛ばす"); yield break; }
            Directory.CreateDirectory(dir);
            var scene = SceneManager.CreateScene("ToolCap", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(scene);
            var root = new GameObject("Root").transform;
            var loop = new GameObject("SimLoop").AddComponent<SimLoop>();
            loop.transform.SetParent(root);
            loop.PhysicsWorld = scene.GetPhysicsScene();
            loop.Paused = true;
            var frames = new System.Collections.Generic.List<InputFrame>();
            loop.Source = new ReplayInput(frames);
            Greybox.BuildRoom(root);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(45, 150, 0);
            var heroPrefab = Resources.Load<GameObject>("Hero/Hero_A");
            PlayerMotor Spawn(Vector3 at)
            {
                var p = Greybox.SpawnPlayer(root, at);
                return p;
            }
            var a = Spawn(new Vector3(-3, 0.05f, -8));
            var b = Spawn(new Vector3(3, 6f, -8));
            yield return null;
            yield return null;
            void Steps(int n, PlayerMotor press = null)
            {
                for (int i = 0; i < n; i++) frames.Add(new InputFrame { buttons = press != null && i == 0 ? (int)Buttons.Use : 0 });
                for (int i = 0; i < n; i++) loop.StepOnce();
            }
            // 左：盾を持った主人公と、置いたおとり人形に寄っていく敵
            a.GetComponent<PlayerKnead>().Equip(new ToolInstance("shield", 1, 5));
            var decoy = PlacedTool.SpawnAt(root, "decoy", 1, new Vector3(-6, 0, -4), Vector3.forward);
            var e = Enemy.Spawn(root, new Vector3(-1, 0.05f, -1), "nigori");
            // 右：空中で開いたかさ、飛んでいるブーメラン
            var kb = b.GetComponent<PlayerKnead>();
            kb.Equip(new ToolInstance("umbrella", 1, -1));
            yield return null;
            Steps(10);
            b.GetComponent<PlayerToolUse>().SimStep(new InputFrame { buttons = (int)Buttons.Use }, 0.02f);
            Steps(40);
            BoomerangFlight.Spawn(root, new Vector3(-1, 1.2f, -6), Vector3.right, new ToolInstance("boomerang", 1, 3), a.GetComponent<PlayerToolUse>());
            Steps(8);   // 飛んでいるところ
            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.transform.SetParent(root);
            cam.transform.position = new Vector3(0, 4.2f, -16);
            cam.transform.LookAt(new Vector3(0, 1.6f, -5));
            cam.fieldOfView = 50;
            var rt = new RenderTexture(1600, 900, 24) { antiAliasing = 4 };
            cam.targetTexture = rt;
            yield return null;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(dir, "tools_new.png"), tex.EncodeToPNG());
            Debug.Log($"[cap] umbrella open {b.GetComponent<PlayerToolUse>().UmbrellaOpen} lured {e.LuredBy != null}");
            yield return SceneManager.UnloadSceneAsync(scene);
        }

        /// <summary>T-201：地方2 お菓子の丘（灰色のとき・色が戻ったあと）。</summary>
        [UnityTest]
        public IEnumerator Capture_Region2()
        {
            string dir = System.Environment.GetEnvironmentVariable("NENDO_CAPTURE");
            if (string.IsNullOrEmpty(dir)) { Assert.Ignore("NENDO_CAPTURE がないので飛ばす"); yield break; }
            Directory.CreateDirectory(dir);
            var scene = SceneManager.CreateScene("R2Cap", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(scene);
            var art = ArtSet.Load();
            var root = new GameObject("Root").transform;
            var loop = new GameObject("SimLoop").AddComponent<SimLoop>();
            loop.transform.SetParent(root);
            loop.PhysicsWorld = scene.GetPhysicsScene();
            loop.Paused = true;
            loop.Source = new ReplayInput(new System.Collections.Generic.List<InputFrame>());
            if (art != null && art.sky != null) Atmosphere.Apply(art.sky);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.62f);
            var color = new GameObject("ColorWorld").AddComponent<ColorWorld>();
            var L = Region2.Build(root, art);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(45, 150, 0);
            var player = Greybox.SpawnPlayer(root, Region2.World(new Vector2(-21f, 6f)) + Vector3.up * 0.05f);
            PlacedTool.SpawnAt(root, "board", 1, Region2.World(new Vector2(-18.1f, 6f)) + new Vector3(0, -0.08f, 0) + Vector3.up * 0f, Vector3.right);
            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.transform.SetParent(root);
            cam.fieldOfView = 55;
            cam.farClipPlane = 220;
            var rt = new RenderTexture(1600, 900, 24) { antiAliasing = 4 };
            cam.targetTexture = rt;
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            yield return null;
            yield return null;
            void Shot(Vector2 from, float h, Vector2 at, float ah, string name)
            {
                cam.transform.position = Region2.World(from) + Vector3.up * h;
                cam.transform.LookAt(Region2.World(at) + Vector3.up * ah);
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                tex.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            }
            Shot(new Vector2(-30f, -4f), 6f, new Vector2(-12f, 10f), 0f, "r2_river");
            Shot(new Vector2(10f, -32f), 7f, new Vector2(22f, -18f), -1f, "r2_pit");
            Shot(new Vector2(-2f, 0f), 9f, new Vector2(20f, 26f), 3f, "r2_plateau");
            color.Restore("pink", Region2.World(Region2.Fountain), 70f, instant: true);
            color.Push();
            yield return null;
            Shot(new Vector2(-2f, 0f), 9f, new Vector2(20f, 26f), 3f, "r2_plateau_color");
            Shot(new Vector2(-30f, -4f), 6f, new Vector2(-12f, 10f), 0f, "r2_river_color");
            yield return SceneManager.UnloadSceneAsync(scene);
        }

        /// <summary>T-202：地方3 おもちゃの町（溝と動く積み木、はしごの時計台、囲いの庭とブリキ将軍）。</summary>
        [UnityTest]
        public IEnumerator Capture_Region3()
        {
            string dir = System.Environment.GetEnvironmentVariable("NENDO_CAPTURE");
            if (string.IsNullOrEmpty(dir)) { Assert.Ignore("NENDO_CAPTURE がないので飛ばす"); yield break; }
            Directory.CreateDirectory(dir);
            var scene = SceneManager.CreateScene("R3Cap", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(scene);
            var art = ArtSet.Load();
            var root = new GameObject("Root").transform;
            var loop = new GameObject("SimLoop").AddComponent<SimLoop>();
            loop.transform.SetParent(root);
            loop.PhysicsWorld = scene.GetPhysicsScene();
            loop.Paused = true;
            var frames = new System.Collections.Generic.List<InputFrame>();
            for (int i = 0; i < 200; i++) frames.Add(new InputFrame());
            loop.Source = new ReplayInput(frames);
            if (art != null && art.sky != null) Atmosphere.Apply(art.sky);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.62f);
            var color = new GameObject("ColorWorld").AddComponent<ColorWorld>();
            var L = Region3.Build(root, art);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(45, 150, 0);
            Greybox.SpawnPlayer(root, Region3.World(new Vector2(-14.6f, -20f)) + Vector3.up * 0.05f);
            var tw = Region3.World(Region3.Tower);
            PlacedTool.SpawnAt(root, "ladder", 1, new Vector3(tw.x + Region3.TowerLowHalf, Region3.Base, tw.z), Vector3.left);
            PlacedTool.SpawnAt(root, "ladder", 1, new Vector3(tw.x + Region3.TowerTopHalf, Region3.Base + Region3.TowerStep, tw.z), Vector3.left);
            yield return null;
            yield return null;
            for (int i = 0; i < 140; i++) loop.StepOnce();   // 積み木が溝のまん中へ
            color.Restore("yellow", Region3.World(Region3.Fountain), 70f, instant: true);
            color.Push();
            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.transform.SetParent(root);
            cam.fieldOfView = 55;
            cam.farClipPlane = 220;
            var rt = new RenderTexture(1600, 900, 24) { antiAliasing = 4 };
            cam.targetTexture = rt;
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            yield return null;
            void Shot(Vector2 from, float h, Vector2 at, float ah, string name)
            {
                cam.transform.position = Region3.World(from) + Vector3.up * h;
                cam.transform.LookAt(Region3.World(at) + Vector3.up * ah);
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
                tex.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            }
            Shot(new Vector2(30f, -4f), 6f, new Vector2(16f, 2f), -1f, "r3_trench");
            Shot(new Vector2(-4f, -12f), 5f, new Vector2(-20f, -20f), 3f, "r3_tower");
            Shot(new Vector2(-18f, 8f), 9f, new Vector2(-18f, 30f), 1f, "r3_arena");
            yield return SceneManager.UnloadSceneAsync(scene);
        }
    }
}
