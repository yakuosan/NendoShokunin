using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Nendo.Core;
using Nendo.Game;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Nendo.Tests
{
    /// <summary>
    /// 動きを1コマずつ描いて保存する（確かめの動画用。T-103）。
    /// 環境変数 NENDO_CAPTURE に保存先のフォルダがあるときだけ動く。ふだんのテストでは飛ばす。
    /// </summary>
    public class CaptureClips
    {
        [UnityTest, Timeout(1200000)]
        public IEnumerator Capture_Squishy()
        {
            string dir = System.Environment.GetEnvironmentVariable("NENDO_CAPTURE");
            if (string.IsNullOrEmpty(dir)) { Assert.Ignore("NENDO_CAPTURE がないので飛ばす"); yield break; }
            Directory.CreateDirectory(dir);

            const float yaw = 65f;
            var frames = new List<InputFrame>();
            void Add(int n, float mx, float my, int btn = 0) { for (int i = 0; i < n; i++) frames.Add(new InputFrame { moveX = mx, moveY = my, camYaw = yaw, camPitch = 12f, buttons = btn }); }
            Add(25, 0, 0);          // 立つ
            Add(60, 0, 1);          // 走る
            Add(40, 0, 0);          // 止まる（腕と頭が前に揺れる）
            Add(1, 0, 0, (int)Buttons.Jump);
            Add(60, 0, 0);          // 着地
            Add(150, 0, 0);         // 高い所から落ちて転ぶ（下で持ち上げる）

            var scene = SceneManager.CreateScene("Capture", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var root = new GameObject("Root").transform;
            SceneManager.MoveGameObjectToScene(root.gameObject, scene);
            var loop = new GameObject("SimLoop").AddComponent<SimLoop>();
            loop.transform.SetParent(root);
            loop.PhysicsWorld = scene.GetPhysicsScene();
            loop.Source = new ReplayInput(frames);
            loop.Paused = true; // 1コマに1ステップずつ、手で進める
            Greybox.BuildRoom(root);
            var player = Greybox.SpawnPlayer(root, new Vector3(0, 0.05f, -12));
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(45, 150, 0);
            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.transform.SetParent(root);
            var rig = cam.gameObject.AddComponent<CameraRig>();
            rig.Target = player.transform;
            rig.Distance = 3.6f;
            var rt = new RenderTexture(640, 360, 24) { antiAliasing = 4 };
            cam.targetTexture = rt;
            Time.captureDeltaTime = 0.02f;
            yield return null;

            var tex = new Texture2D(640, 360, TextureFormat.RGB24, false);
            int f = 0;
            while (loop.StepOnce())
            {
                if (loop.StepCount == 187) // 高い所へ持ち上げる（落ちて転ぶ）
                {
                    var b = player.GetComponent<Rigidbody>();
                    b.position = player.transform.position + Vector3.up * 5.5f;
                    player.transform.position = b.position;
                    b.velocity = Vector3.zero;
                }
                yield return new WaitForEndOfFrame();
                if (loop.StepCount % 2 == 0)
                {
                    cam.Render();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, 640, 360), 0, 0);
                    tex.Apply();
                    File.WriteAllBytes(Path.Combine(dir, $"f{f++:000}.png"), tex.EncodeToPNG());
                }
            }
            Time.captureDeltaTime = 0;
            Assert.Greater(f, 100);
            Assert.AreEqual(1, player.GetComponent<PlayerHealth>().Logic.Tumbles, "動画の中で1回転ぶ");
            SceneManager.UnloadSceneAsync(scene);
        }
    }
}
