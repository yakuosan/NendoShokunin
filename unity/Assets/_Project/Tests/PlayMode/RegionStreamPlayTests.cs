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
    /// <summary>T-111：地方の読み込み。近くの地方だけを出し、近づいた地方は少しずつ作る（境目で止まらない）。</summary>
    public class RegionStreamPlayTests
    {
        static int runId;

        class World
        {
            public Scene scene;
            public SimLoop loop;
            public PlayerMotor player;
            public RegionStreamer streamer;
            public Village.Layout village;
            public Region1.Layout r1;
        }

        class Moves : IInputSource
        {
            public int N;
            public float MoveY;
            public bool TryNext(out InputFrame f) { f = new InputFrame { moveY = MoveY }; return N-- > 0; }
        }

        static IEnumerator Make(World w, IInputSource src, Vector3 start)
        {
            w.scene = SceneManager.CreateScene("Stream" + (++runId), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var root = new GameObject("World").transform;
            SceneManager.MoveGameObjectToScene(root.gameObject, w.scene);
            w.loop = new GameObject("SimLoop").AddComponent<SimLoop>();
            w.loop.transform.SetParent(root);
            w.loop.PhysicsWorld = w.scene.GetPhysicsScene();
            w.loop.Paused = true;
            w.loop.Source = src;
            var r0 = new GameObject("Region_0").transform;
            r0.SetParent(root, false);
            w.village = Village.Build(r0, null);
            w.player = Greybox.SpawnPlayer(root, start);
            w.streamer = RegionStreamer.Create(root, w.player.transform);
            w.streamer.AddBuilt(Village.Area, r0);
            w.streamer.AddLazy(Region1.Area, root, t => { w.r1 = new Region1.Layout(); return Region1.BuildSteps(t, null, true, w.r1); });
            yield return null;
        }

        static void Teleport(World w, Vector3 p)
        {
            var body = w.player.GetComponent<Rigidbody>();
            body.velocity = Vector3.zero;
            body.position = p;
            w.player.transform.position = p;
        }

        static Vector3 V(float x, float z) => new Vector3(x, Village.Height(x, z) + 0.05f, z);
        static Vector3 R(float lx, float lz) => Region1.World(new Vector2(lx, lz)) + Vector3.up * 0.05f;

        [UnityTest] // 遠いうちは作らない。近づくと、何ステップかに分けて作る。中に入ると村はしまい、戻ると出す
        public IEnumerator NearOnly_BuiltInSteps_FarUnloaded()
        {
            var w = new World();
            yield return Make(w, new Moves { N = 100000 }, V(0, -25f));
            var v = w.streamer.Find("0");
            var r = w.streamer.Find("1");
            for (int i = 0; i < 10; i++) w.loop.StepOnce();
            Assert.IsFalse(r.Built, "村の北の端（地方1 まで 55m）では、地方1 を作らない");
            Assert.IsNull(r.Building);

            Teleport(w, V(0, 0f));
            w.loop.StepOnce();
            Assert.IsNotNull(r.Building, "村のまん中（地方1 まで 30m）で作り始める");
            Assert.IsFalse(r.Built, "1ステップで全部は作らない");
            int steps = 1;
            while (!r.Built && steps < 100) { w.loop.StepOnce(); steps++; }
            Assert.IsTrue(r.Built);
            Assert.GreaterOrEqual(r.BuildSteps, 8, "少しずつ作る（地形・壁・川・橋・崖…）");
            Assert.IsNotNull(w.r1.Boss, "番人まで作った");

            Teleport(w, R(0f, 40f));
            w.loop.StepOnce();
            Assert.IsFalse(v.Active, "地方1 の南の端（村まで 89m）では、村をしまう");
            Assert.IsFalse(v.Root.gameObject.activeSelf);
            Assert.IsTrue(r.Active);

            Teleport(w, R(0f, 1f));     // 村まで 50m：しまったものは 40m まで近づかないと出さない
            w.loop.StepOnce();
            Assert.IsFalse(v.Active);
            Teleport(w, R(0f, -14f));   // 村まで 35m
            w.loop.StepOnce();
            Assert.IsTrue(v.Active, "近づくと、また出す");

            // しまって出し直した練習の敵も、また動く
            var e = w.village.PracticeEnemy;
            float t0 = e.Brain.StateTime;
            for (int i = 0; i < 20; i++) w.loop.StepOnce();
            Assert.Greater(e.Brain.StateTime + (e.Brain.State != EnemyState.Wander ? 1f : 0f), t0 + 0.3f, "出し直したあとも動く");
            SceneManager.UnloadSceneAsync(w.scene);
        }

        [UnityTest] // まだ作っていない地方の中へ（復活などで）いきなり入ると、その場で全部作る
        public IEnumerator JumpInside_BuildsAtOnce()
        {
            var w = new World();
            yield return Make(w, new Moves { N = 100000 }, R(0f, 0f));
            var r = w.streamer.Find("1");
            w.loop.StepOnce();
            Assert.IsTrue(r.Built, "中にいれば待たない");
            for (int i = 0; i < 50; i++) w.loop.StepOnce();
            Assert.Greater(w.player.transform.position.y, Region1.World(Vector2.zero).y - 0.5f, "地面ができていて、落ちない");
            SceneManager.UnloadSceneAsync(w.scene);
        }

        [UnityTest] // 同じ入力なら、同じ所で同じ順番に読み込む（再現性）
        public IEnumerator SameInput_SameResult()
        {
            var a = new World();
            yield return Make(a, new Moves { N = 900, MoveY = 1f }, V(0, 5f));
            while (a.loop.StepOnce()) { }
            var b = new World();
            yield return Make(b, new Moves { N = 900, MoveY = 1f }, V(0, 5f));
            while (b.loop.StepOnce()) { }
            Assert.AreEqual(a.player.transform.position, b.player.transform.position);
            Assert.AreEqual(a.streamer.Find("1").BuildSteps, b.streamer.Find("1").BuildSteps);
            Assert.IsTrue(a.streamer.Find("1").Built);
            SceneManager.UnloadSceneAsync(a.scene);
            SceneManager.UnloadSceneAsync(b.scene);
        }
    }
}
