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
    /// <summary>T-011：ハンマーとボールが、大きさどおりに働くか。</summary>
    public class ToolPlayTests
    {
        static int runId;
        Scene scene;
        SimLoop loop;
        PlayerMotor player;
        PlayerKnead knead;
        Transform root;

        void Make(List<InputFrame> frames)
        {
            scene = SceneManager.CreateScene("Tool" + (++runId), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            root = new GameObject("Root").transform;
            SceneManager.MoveGameObjectToScene(root.gameObject, scene);
            loop = new GameObject("SimLoop").AddComponent<SimLoop>();
            loop.transform.SetParent(root);
            loop.PhysicsWorld = scene.GetPhysicsScene();
            loop.Source = new ReplayInput(frames);
            Greybox.BuildRoom(root);
            player = Greybox.SpawnPlayer(root, new Vector3(0, 0.05f, -10));
            knead = player.GetComponent<PlayerKnead>();
        }

        static List<InputFrame> PressUseEvery(int times, int gap, int tail = 60)
        {
            var f = new List<InputFrame>();
            for (int i = 0; i < 5; i++) f.Add(new InputFrame());
            for (int t = 0; t < times; t++)
            {
                f.Add(new InputFrame { buttons = (int)Buttons.Use });
                for (int i = 0; i < gap; i++) f.Add(new InputFrame());
            }
            for (int i = 0; i < tail; i++) f.Add(new InputFrame());
            return f;
        }

        [UnityTest] // ハンマー：前の的に当たり、強さどおりに効く。回数がなくなると崩れて粘土だまりになる
        public IEnumerator Hammer_HitsTarget_ThenBreaks()
        {
            Make(PressUseEvery(5, 50));
            var target = PracticeTarget.Spawn(root, new Vector3(0, 0, -8.5f));
            yield return null;
            knead.Equip(new ToolInstance("hammer", 0, 5));
            while (loop.StepOnce()) { }
            Assert.AreEqual(5, target.Hits);
            Assert.AreEqual(5, target.DamageTaken, "小のハンマーは強さ 1");
            Assert.IsNull(knead.Held, "5回で崩れる");
            var puddles = new List<ClayPuddle>();
            foreach (var p in Object.FindObjectsOfType<ClayPuddle>()) if (p.gameObject.scene == scene) puddles.Add(p);
            Assert.AreEqual(1, puddles.Count, "崩れると粘土だまりができる");
            Assert.AreEqual(10, puddles[0].Logic.Amount + player.GetComponent<PlayerClay>().Gauge.Amount, "小（20）の半分");
            SceneManager.UnloadSceneAsync(scene);
        }

        [UnityTest] // 大のハンマーは強さ 3 で、少し遠くまで届く
        public IEnumerator BigHammer_HitsHarder_AndFarther()
        {
            Make(PressUseEvery(1, 60));
            var target = PracticeTarget.Spawn(root, new Vector3(0, 0, -7.9f)); // 小では届かない距離
            yield return null;
            knead.Equip(new ToolInstance("hammer", 2, 9));
            while (loop.StepOnce()) { }
            Assert.AreEqual(1, target.Hits);
            Assert.AreEqual(3, target.DamageTaken);
            Assert.AreEqual(8, knead.Held.usesLeft);
            SceneManager.UnloadSceneAsync(scene);
        }

        float lastDistance;

        IEnumerator ThrowDistance(int size)
        {
            float landedZ = float.NaN;
            Make(PressUseEvery(1, 1, 300));
            yield return null; // Start で登録させる
            knead.Equip(new ToolInstance("ball", size, 1));
            for (int i = 0; i < 6; i++) loop.StepOnce();
            var ball = Object.FindObjectOfType<ClayBall>();
            Assert.IsNotNull(ball, "投げた");
            ball.OnLanded += p => landedZ = p.z;
            Assert.IsNull(knead.Held, "ボールは投げると手から離れる");
            while (loop.StepOnce()) { }
            SceneManager.UnloadSceneAsync(scene);
            lastDistance = landedZ - (-10f);
        }

        [UnityTest] // ボール：小ほど遠くへ届く（14／11／8 m）
        public IEnumerator Ball_RangeBySize()
        {
            yield return ThrowDistance(0);
            float s = lastDistance;
            yield return null;
            yield return ThrowDistance(2);
            float l = lastDistance;
            Assert.Greater(s, l + 3f, $"小 {s:F1}m は 大 {l:F1}m より遠い");
            var b = Tune.Data.Tool("ball");
            Assert.AreEqual(b.value[0], s, 3.5f);
            Assert.AreEqual(b.value[2], l, 3.5f);
        }
    }
}
