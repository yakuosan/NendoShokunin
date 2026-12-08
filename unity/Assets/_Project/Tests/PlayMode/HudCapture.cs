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
    }
}
