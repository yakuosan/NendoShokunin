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
    /// <summary>T-014：ハートと、泉からの復活。</summary>
    public class HealthPlayTests
    {
        static int runId;
        Scene scene;
        SimLoop loop;
        PlayerMotor player;
        PlayerHealth health;
        Transform root;

        void Make(List<InputFrame> frames)
        {
            scene = SceneManager.CreateScene("Health" + (++runId), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            root = new GameObject("Root").transform;
            SceneManager.MoveGameObjectToScene(root.gameObject, scene);
            loop = new GameObject("SimLoop").AddComponent<SimLoop>();
            loop.transform.SetParent(root);
            loop.PhysicsWorld = scene.GetPhysicsScene();
            loop.Source = new ReplayInput(frames);
            Greybox.BuildRoom(root);
            player = Greybox.SpawnPlayer(root, new Vector3(0, 0.05f, -10));
            health = player.GetComponent<PlayerHealth>();
        }

        static List<InputFrame> Idle(int n, Buttons hold = Buttons.None)
        {
            var f = new List<InputFrame>();
            for (int i = 0; i < n; i++) f.Add(new InputFrame { buttons = (int)hold });
            return f;
        }

        [UnityTest] // にごり兵に何度も攻撃されると、ハートがなくなり、泉で復活する
        public IEnumerator Enemy_Hits_Until_RespawnAtSpring()
        {
            Make(Idle(1500));
            var spring = ClaySpring.Spawn(root, new Vector3(0, 0, -16));
            Enemy.Spawn(root, new Vector3(0, 0.05f, -7), "nigori");
            yield return null;
            // まず泉に触れたことにする（復活の場所）
            health.RespawnPoint = spring.transform.position + Vector3.up * 0.05f;
            int minHearts = 3;
            while (loop.StepOnce() && health.Respawns == 0) minHearts = Mathf.Min(minHearts, health.Logic.Hearts);
            Assert.AreEqual(0, minHearts, "ハートが 0 になった");
            Assert.AreEqual(1, health.Respawns);
            Assert.AreEqual(3, health.Logic.Hearts, "復活するとハートは元どおり");
            Assert.Less(Vector3.Distance(player.transform.position, spring.transform.position), 0.5f, "泉の上で復活");
            SceneManager.UnloadSceneAsync(scene);
        }

        [UnityTest] // こねている途中に攻撃されると、こねるのは取り消し、粘土は減らない
        public IEnumerator Hit_InterruptsKnead_WithoutSpendingClay()
        {
            Make(Idle(400, Buttons.Knead));
            yield return null;
            player.GetComponent<PlayerClay>().Gauge.Add(60);
            var knead = player.GetComponent<PlayerKnead>();
            for (int i = 0; i < 5; i++) loop.StepOnce();
            Assert.IsTrue(knead.Logic.Active);
            health.Hurt(1, player.transform.position + Vector3.forward);
            loop.StepOnce();
            Assert.IsFalse(knead.Logic.Active);
            Assert.AreEqual(1f, loop.TimeScale, 1e-6f, "時間も元に戻る");
            Assert.AreEqual(60, player.GetComponent<PlayerClay>().Gauge.Amount);
            Assert.IsNull(knead.Held);
            SceneManager.UnloadSceneAsync(scene);
        }

        [UnityTest] // 落ちると、最後に触った泉で復活する（触れた泉に切りかわる）
        public IEnumerator Fall_RespawnsAtLastTouchedSpring()
        {
            var frames = new List<InputFrame>();
            for (int i = 0; i < 60; i++) frames.Add(new InputFrame { moveY = 1f }); // 前の泉へ歩く
            for (int i = 0; i < 200; i++) frames.Add(new InputFrame());
            Make(frames);
            var s2 = ClaySpring.Spawn(root, new Vector3(0, 0, -6));
            yield return null;
            for (int i = 0; i < 60; i++) loop.StepOnce();
            Assert.IsTrue(s2.IsCurrent, "歩いて触れた泉が復活の場所になる");
            // 床の外へ落とす
            var body = player.GetComponent<Rigidbody>();
            body.position = new Vector3(40, -6, 40);
            player.transform.position = body.position;
            while (loop.StepOnce() && health.Respawns == 0) { }
            Assert.AreEqual(1, health.Respawns);
            Assert.Less(Vector3.Distance(player.transform.position, s2.transform.position), 0.5f);
            Assert.AreEqual(3, health.Logic.Hearts);
            SceneManager.UnloadSceneAsync(scene);
        }
    }
}
