using System.Collections;
using System.Collections.Generic;
using Nendo.Core;
using Nendo.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Nendo.Tests
{
    /// <summary>T-120：敵の回り道。壁の向こうの主人公へ、歩ける所（NavMesh）をたどって回りこむ。</summary>
    public class NavPlayTests
    {
        static int runId;

        IEnumerator Run(Vector3 o, bool bake, System.Action<Enemy, PlayerMotor, Transform> check)
        {
            var scene = SceneManager.CreateScene("Nav" + (++runId), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(scene);
            var root = new GameObject("Root").transform;
            var loop = new GameObject("SimLoop").AddComponent<SimLoop>();
            loop.transform.SetParent(root);
            loop.PhysicsWorld = scene.GetPhysicsScene();
            loop.Paused = true;
            var frames = new List<InputFrame>();
            for (int i = 0; i < 700; i++) frames.Add(new InputFrame());
            loop.Source = new ReplayInput(frames);
            Greybox.Box("Floor", o + new Vector3(0, -0.5f, 0), new Vector3(30, 1, 30), 0.55f, root);
            Greybox.Box("Wall", o + new Vector3(0, 1f, 0), new Vector3(12, 2, 0.6f), 0.4f, root);   // 跳び越せない壁（両はしは回れる）
            var player = Greybox.SpawnPlayer(root, o + new Vector3(0, 0.05f, 3f));
            var enemy = Enemy.Spawn(root, o + new Vector3(0, 0.05f, -3f), "nigori");
            if (bake) NavBake.Bake(root);
            yield return null;
            yield return null;
            check(enemy, player, root);
            for (int i = 0; i < 650 && loop.StepOnce(); i++) { }
            check(enemy, player, null);
            Object.Destroy(root.gameObject);
            yield return null;
            yield return SceneManager.UnloadSceneAsync(scene);
        }

        [UnityTest] // 歩ける所があると、壁の横を回って、主人公のそばまで来る
        public IEnumerator WithNavMesh_GoesAroundWall()
        {
            var o = new Vector3(600, 0, 600);
            bool reached = false;
            yield return Run(o, true, (e, p, before) =>
            {
                if (before != null)
                {
                    Assert.IsTrue(NavMesh.SamplePosition(o + new Vector3(0, 0, -3), out _, 1f, NavMesh.AllAreas), "歩ける所が焼けている");
                    Assert.IsFalse(NavMesh.SamplePosition(o + new Vector3(0, 0.1f, 0), out var hit, 0.2f, NavMesh.AllAreas) && Mathf.Abs(hit.position.z - o.z) < 0.2f, "壁の上は歩けない");
                    return;
                }
                var d = p.transform.position - e.transform.position; d.y = 0;
                reached = d.magnitude < 2.5f && e.transform.position.z > o.z;
            });
            Assert.IsTrue(reached, "壁を回って、主人公のそば（壁の向こう側）まで来た");
        }

        [UnityTest] // 歩ける所がない（灰色の部屋など）と、前のとおり、まっすぐ向かって壁で止まる
        public IEnumerator WithoutNavMesh_StopsAtWall()
        {
            var o = new Vector3(900, 0, 900);
            bool blocked = false;
            yield return Run(o, false, (e, p, before) =>
            {
                if (before != null) return;
                blocked = e.transform.position.z < o.z && !e.FollowingPath;
            });
            Assert.IsTrue(blocked, "まっすぐ向かうので、壁の手前で止まる（T-013 の問題）");
        }
    }
}
