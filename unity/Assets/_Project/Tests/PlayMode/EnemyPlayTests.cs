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
    /// <summary>T-013：仮のにごり兵が、灰色の部屋で設計どおりに動くか。</summary>
    public class EnemyPlayTests
    {
        static int runId;
        Scene scene;
        SimLoop loop;
        PlayerMotor player;
        Transform root;

        void Make(int steps, int useAtStep = -1, int useEvery = 0, int useCount = int.MaxValue)
        {
            var frames = new List<InputFrame>();
            for (int i = 0; i < steps; i++)
            {
                var f = new InputFrame();
                if (useAtStep >= 0 && i >= useAtStep && useEvery > 0 && (i - useAtStep) % useEvery == 0
                    && (i - useAtStep) / useEvery < useCount) f.buttons = (int)Buttons.Use;
                frames.Add(f);
            }
            scene = SceneManager.CreateScene("Enemy" + (++runId), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            root = new GameObject("Root").transform;
            SceneManager.MoveGameObjectToScene(root.gameObject, scene);
            loop = new GameObject("SimLoop").AddComponent<SimLoop>();
            loop.transform.SetParent(root);
            loop.PhysicsWorld = scene.GetPhysicsScene();
            loop.Source = new ReplayInput(frames);
            Greybox.BuildRoom(root);
            player = Greybox.SpawnPlayer(root, new Vector3(0, 0.05f, -10));
        }

        [UnityTest] // 近づいて攻撃する。攻撃の前には必ず「ため」がある
        public IEnumerator Chases_AndAttacks_AfterWindup()
        {
            Make(500);
            var e = Enemy.Spawn(root, new Vector3(0, 0.05f, -4), "nigori");
            yield return null;
            var prev = EnemyState.Wander;
            float windupTime = 0;
            int attacks = 0;
            while (loop.StepOnce())
            {
                var s = e.Brain.State;
                if (s == EnemyState.Windup) windupTime = e.Brain.StateTime;
                if (s == EnemyState.Attack && prev != EnemyState.Attack)
                {
                    attacks++;
                    Assert.AreEqual(EnemyState.Windup, prev, "攻撃の前は必ずため");
                    Assert.GreaterOrEqual(windupTime + 0.021f, Tune.Data.Enemy("nigori").windupSeconds);
                }
                prev = s;
            }
            Assert.GreaterOrEqual(attacks, 2);
            Assert.GreaterOrEqual(e.AttacksLanded, 1, "止まっている主人公に当たる");
            SceneManager.UnloadSceneAsync(scene);
        }

        [UnityTest] // 倒すと、ぺたんとつぶれて、粘土だまり（10）になって消える
        public IEnumerator Defeated_BecomesClayPuddle()
        {
            Make(400, 40, 40, 3); // 3回だけ振る（ハンマーは崩れない）
            var e = Enemy.Spawn(root, new Vector3(0, 0.05f, -8.4f), "nigori");
            var knead = player.GetComponent<PlayerKnead>();
            yield return null;
            knead.Equip(new ToolInstance("hammer", 1, 7)); // 強さ 2 → 2回で体力 3 が 0
            bool sawDying = false;
            while (loop.StepOnce())
            {
                if (e != null && e.Brain.State == EnemyState.Dying) sawDying = true;
            }
            yield return null; // Destroy を反映
            Assert.IsTrue(sawDying);
            Assert.IsTrue(e == null, "粘土になって消えた");
            int left = 0, count = 0;
            foreach (var p in Object.FindObjectsOfType<ClayPuddle>())
                if (p.gameObject.scene == scene) { count++; left += p.Logic.Amount; }
            Assert.LessOrEqual(count, 1);
            Assert.AreEqual(Tune.Data.Enemy("nigori").clayDrop, left + player.GetComponent<PlayerClay>().Gauge.Amount,
                "落とした粘土 10（すくった分と、残っている分を合わせて）");
            SceneManager.UnloadSceneAsync(scene);
        }

        [UnityTest] // 設計 6.1：まわりを囲まれても、同時に攻撃してくるのは2体まで
        public IEnumerator AtMostTwoAttackers()
        {
            Make(600);
            var es = new List<Enemy>();
            for (int i = 0; i < 4; i++)
            {
                float a = i * 90f * Mathf.Deg2Rad;
                es.Add(Enemy.Spawn(root, new Vector3(Mathf.Sin(a) * 4, 0.05f, -10 + Mathf.Cos(a) * 4), "nigori"));
            }
            yield return null;
            int maxBusy = 0;
            while (loop.StepOnce())
            {
                int busy = 0;
                foreach (var e in es)
                {
                    var s = e.Brain.State;
                    if (s == EnemyState.Windup || s == EnemyState.Attack || s == EnemyState.Recover) busy++;
                }
                maxBusy = Mathf.Max(maxBusy, busy);
            }
            Assert.AreEqual(2, maxBusy);
            SceneManager.UnloadSceneAsync(scene);
        }
    }
}
