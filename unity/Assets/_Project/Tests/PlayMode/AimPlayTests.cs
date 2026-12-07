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
    /// <summary>T-012：自動の狙いで、正面からずれた相手にも当たるか。</summary>
    public class AimPlayTests
    {
        static int runId;
        Scene scene;
        SimLoop loop;
        PlayerKnead knead;
        PlayerAim aim;
        Transform root;

        void Make(List<InputFrame> frames)
        {
            scene = SceneManager.CreateScene("Aim" + (++runId), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            root = new GameObject("Root").transform;
            SceneManager.MoveGameObjectToScene(root.gameObject, scene);
            loop = new GameObject("SimLoop").AddComponent<SimLoop>();
            loop.transform.SetParent(root);
            loop.PhysicsWorld = scene.GetPhysicsScene();
            loop.Source = new ReplayInput(frames);
            Greybox.BuildRoom(root);
            var p = Greybox.SpawnPlayer(root, new Vector3(0, 0.05f, -10));
            knead = p.GetComponent<PlayerKnead>();
            aim = p.GetComponent<PlayerAim>();
        }

        static List<InputFrame> UseOnce(int tail)
        {
            var f = new List<InputFrame>();
            for (int i = 0; i < 5; i++) f.Add(new InputFrame());
            f.Add(new InputFrame { buttons = (int)Buttons.Use });
            for (int i = 0; i < tail; i++) f.Add(new InputFrame());
            return f;
        }

        static Vector3 Off(float deg, float dist) =>
            new Vector3(Mathf.Sin(deg * Mathf.Deg2Rad) * dist, 0, -10 + Mathf.Cos(deg * Mathf.Deg2Rad) * dist);

        [UnityTest] // 正面から 30° ずれた的にも、ハンマーが向きを変えて当たる
        public IEnumerator Hammer_TurnsToTarget()
        {
            Make(UseOnce(60));
            var t = PracticeTarget.Spawn(root, Off(30, 1.7f));
            yield return null;
            knead.Equip(new ToolInstance("hammer", 0, 5));
            loop.StepOnce();
            Assert.AreSame(t, aim.Current, "狙いの印はこの的");
            while (loop.StepOnce()) { }
            Assert.AreEqual(1, t.Hits);
            SceneManager.UnloadSceneAsync(scene);
        }

        [UnityTest] // 狙える範囲の外の的は狙わない（ハンマーは画面の中心へ振るので当たらない）
        public IEnumerator Hammer_IgnoresTargetOutsideCone()
        {
            Make(UseOnce(60));
            var t = PracticeTarget.Spawn(root, Off(60, 1.7f));
            yield return null;
            knead.Equip(new ToolInstance("hammer", 0, 5));
            loop.StepOnce();
            Assert.IsNull(aim.Current);
            while (loop.StepOnce()) { }
            Assert.AreEqual(0, t.Hits);
            SceneManager.UnloadSceneAsync(scene);
        }

        [UnityTest] // ボール：大（届く距離 8m）でも、6m 先の斜めの的に当たる角度で投げる
        public IEnumerator Ball_ArcsOntoTarget()
        {
            Make(UseOnce(300));
            var t = PracticeTarget.Spawn(root, Off(-25, 6f));
            yield return null;
            knead.Equip(new ToolInstance("ball", 2, 1));
            while (loop.StepOnce()) { }
            Assert.AreEqual(1, t.Hits);
            Assert.AreEqual(3, t.DamageTaken);
            SceneManager.UnloadSceneAsync(scene);
        }
    }
}
