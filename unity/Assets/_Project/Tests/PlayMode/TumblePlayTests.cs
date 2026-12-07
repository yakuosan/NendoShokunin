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
    /// <summary>T-103：高い所から落ちて着地すると、ぐにゃっと転ぶ。ふつうのジャンプでは転ばない。</summary>
    public class TumblePlayTests
    {
        static int runId;

        static (Scene, SimLoop, PlayerMotor) Make(List<InputFrame> frames, Vector3 start)
        {
            var scene = SceneManager.CreateScene("Tumble" + (++runId), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var root = new GameObject("Root").transform;
            SceneManager.MoveGameObjectToScene(root.gameObject, scene);
            var loop = new GameObject("SimLoop").AddComponent<SimLoop>();
            loop.transform.SetParent(root);
            loop.PhysicsWorld = scene.GetPhysicsScene();
            loop.Source = new ReplayInput(frames);
            Greybox.BuildRoom(root);
            return (scene, loop, Greybox.SpawnPlayer(root, start));
        }

        [UnityTest]
        public IEnumerator HighFall_Tumbles_ThenRecovers()
        {
            var frames = new List<InputFrame>();
            for (int i = 0; i < 200; i++) frames.Add(new InputFrame { moveY = 1f }); // ずっと前へ
            var (scene, loop, player) = Make(frames, new Vector3(0, 6f, -10));
            var health = player.GetComponent<PlayerHealth>();
            yield return null;
            bool sawTumble = false;
            float zWhenTumbled = 0, zAfterHalf = 0;
            int stepAt = -1;
            while (loop.StepOnce())
            {
                if (!sawTumble && health.Logic.Life == PlayerLife.Tumble)
                {
                    sawTumble = true;
                    zWhenTumbled = player.transform.position.z;
                    stepAt = loop.StepCount;
                }
                if (sawTumble && loop.StepCount == stepAt + 25) zAfterHalf = player.transform.position.z;
            }
            Assert.IsTrue(sawTumble, "6m から落ちると転ぶ");
            Assert.AreEqual(1, health.Logic.Tumbles);
            Assert.Less(zAfterHalf - zWhenTumbled, 1.0f, "転んでいる間は、ほとんど進めない");
            Assert.AreEqual(PlayerLife.Ok, health.Logic.Life, "起き上がる");
            SceneManager.UnloadSceneAsync(scene);
        }

        [UnityTest]
        public IEnumerator NormalJump_DoesNotTumble()
        {
            var frames = new List<InputFrame>();
            for (int i = 0; i < 150; i++) frames.Add(new InputFrame { moveY = 1f, buttons = i % 50 == 10 ? (int)Buttons.Jump : 0 });
            var (scene, loop, player) = Make(frames, new Vector3(0, 0.05f, -10));
            yield return null;
            while (loop.StepOnce()) { }
            Assert.AreEqual(0, player.GetComponent<PlayerHealth>().Logic.Tumbles);
            SceneManager.UnloadSceneAsync(scene);
        }
    }
}
