using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Nendo.Core;
using Nendo.Game;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Nendo.Tests
{
    public class DeterminismTests
    {
        static int runId;
        static List<InputFrame> Script()
        {
            var list = new List<InputFrame>();
            for (int i = 0; i < 300; i++)
            {
                var f = new InputFrame { camYaw = 30f + i * 0.4f, camPitch = 15f };
                f.moveY = i < 200 ? 1f : 0f;
                f.moveX = (i / 40) % 2 == 0 ? 0.5f : -0.5f;
                if (i == 20 || i == 21 || i == 120) f.buttons |= (int)Buttons.Jump;
                list.Add(f);
            }
            return list;
        }

        static Vector3 RunOnce(List<InputFrame> frames, out float maxHeight)
        {
            // 毎回まっさらな物理の世界で動かす
            var scene = SceneManager.CreateScene("Determinism" + (++runId),
                new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var root = new GameObject("TestRoot").transform;
            SceneManager.MoveGameObjectToScene(root.gameObject, scene);
            var loop = new GameObject("SimLoop").AddComponent<SimLoop>();
            loop.transform.SetParent(root);
            loop.PhysicsWorld = scene.GetPhysicsScene();
            loop.Source = new ReplayInput(frames);
            var start = Greybox.BuildRoom(root);
            var player = Greybox.SpawnPlayer(root, start);
            loop.Register(player);
            maxHeight = 0;
            while (loop.StepOnce()) maxHeight = Mathf.Max(maxHeight, player.transform.position.y);
            var end = player.transform.position;
            SceneManager.UnloadSceneAsync(scene);
            return end;
        }

        [UnityTest] // R-TECH-04：同じ入力を2回再生して、同じ結果になる
        public IEnumerator SameInput_SameResult()
        {
            var frames = Script();
            var a = RunOnce(frames, out var ha);
            yield return null;
            var b = RunOnce(frames, out var hb);
            Assert.AreEqual(a.x, b.x, 0f);
            Assert.AreEqual(a.y, b.y, 0f);
            Assert.AreEqual(a.z, b.z, 0f);
            Assert.Greater(Vector3.Distance(a, Vector3.zero), 5f, "ちゃんと動いた");
            Assert.Greater(ha, 0.6f, "ちゃんと跳んだ");
        }

        [UnityTest] // 設計 3.3：ジャンプの高さはおよそ jumpHeight
        public IEnumerator Jump_ReachesDesignHeight()
        {
            var frames = new List<InputFrame>();
            for (int i = 0; i < 120; i++)
            {
                var f = new InputFrame();
                if (i == 30) f.buttons = (int)Buttons.Jump;
                frames.Add(f);
            }
            RunOnce(frames, out var h);
            yield return null;
            Assert.AreEqual(Tune.Data.player.jumpHeight, h, 0.15f);
        }
    }
}
