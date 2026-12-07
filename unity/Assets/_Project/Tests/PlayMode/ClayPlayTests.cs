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
    /// <summary>T-009, T-010：灰色の部屋で、すくう・こねるが固定ステップで動くか。</summary>
    public class ClayPlayTests
    {
        static int runId;

        class World
        {
            public Scene scene;
            public SimLoop loop;
            public PlayerMotor player;
            public PlayerClay clay;
            public PlayerKnead knead;
        }

        static World Make(List<InputFrame> frames, Vector3 puddleAt)
        {
            var w = new World();
            w.scene = SceneManager.CreateScene("Clay" + (++runId), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var root = new GameObject("Root").transform;
            SceneManager.MoveGameObjectToScene(root.gameObject, w.scene);
            w.loop = new GameObject("SimLoop").AddComponent<SimLoop>();
            w.loop.transform.SetParent(root);
            w.loop.PhysicsWorld = w.scene.GetPhysicsScene();
            w.loop.Source = new ReplayInput(frames);
            Greybox.BuildRoom(root);
            w.player = Greybox.SpawnPlayer(root, new Vector3(0, 0.05f, 0));
            w.clay = w.player.GetComponent<PlayerClay>();
            w.knead = w.player.GetComponent<PlayerKnead>();
            ClayPuddle.Spawn(root, puddleAt, w.clay);
            return w;
        }

        [UnityTest] // R-CLAY-01：粘土だまりの上に立つと、自動ですくう
        public IEnumerator StandOnPuddle_Scoops()
        {
            var frames = new List<InputFrame>();
            for (int i = 0; i < 200; i++) frames.Add(new InputFrame());
            var w = Make(frames, new Vector3(0, 0.02f, 0));
            yield return null; // Start を呼ばせる
            for (int i = 0; i < 26; i++) w.loop.StepOnce();
            Assert.AreEqual(20, w.clay.Gauge.Amount);
            while (w.loop.StepOnce()) { }
            Assert.AreEqual(60, w.clay.Gauge.Amount, "粘土だまりの 60 を全部すくう");
            SceneManager.UnloadSceneAsync(w.scene);
        }

        [UnityTest] // R-CLAY-05：こねる間は時間が 0.3倍、離すと道具ができる
        public IEnumerator Knead_SlowsTime_AndMakesTool()
        {
            var frames = new List<InputFrame>();
            for (int i = 0; i < 80; i++) frames.Add(new InputFrame());        // 1.6秒：3回すくう（0.5秒ごと）
            for (int i = 0; i < 12; i++) frames.Add(new InputFrame { buttons = (int)Buttons.Knead }); // 0.24秒（現実 0.8秒相当）
            for (int i = 0; i < 30; i++) frames.Add(new InputFrame());
            var w = Make(frames, new Vector3(0, 0.02f, 0));
            yield return null;
            for (int i = 0; i < 80; i++) w.loop.StepOnce();
            Assert.AreEqual(60, w.clay.Gauge.Amount);
            w.loop.StepOnce();
            Assert.IsTrue(w.knead.Logic.Active);
            Assert.AreEqual(Tune.Data.knead.timeScale, w.loop.TimeScale, 1e-6f);
            for (int i = 0; i < 11; i++) w.loop.StepOnce();
            Assert.AreEqual(1, w.knead.Logic.Size, "現実の時間で 0.6秒を超えたので中");
            w.loop.StepOnce(); // 離した
            Assert.IsFalse(w.knead.Logic.Active);
            Assert.AreEqual(1f, w.loop.TimeScale, 1e-6f);
            for (int i = 0; i < 20; i++) w.loop.StepOnce(); // 作る動き 0.3秒
            Assert.IsNotNull(w.knead.Held);
            Assert.AreEqual("hammer", w.knead.Held.type);
            Assert.AreEqual(1, w.knead.Held.size);
            Assert.AreEqual(20, w.clay.Gauge.Amount, "中は粘土 40 を使う");
            SceneManager.UnloadSceneAsync(w.scene);
        }
    }
}
