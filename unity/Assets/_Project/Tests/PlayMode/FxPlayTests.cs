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
    /// <summary>T-015：手ごたえの演出が出て、ゲームの結果は変えないか。</summary>
    public class FxPlayTests
    {
        static int runId;

        class Run
        {
            public Scene scene;
            public SimLoop loop;
            public PlayerMotor player;
            public Enemy enemy;
        }

        static Run Make(List<InputFrame> frames, bool withFx)
        {
            var r = new Run();
            r.scene = SceneManager.CreateScene("Fx" + (++runId), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var root = new GameObject("Root").transform;
            SceneManager.MoveGameObjectToScene(root.gameObject, r.scene);
            r.loop = new GameObject("SimLoop").AddComponent<SimLoop>();
            r.loop.transform.SetParent(root);
            r.loop.PhysicsWorld = r.scene.GetPhysicsScene();
            r.loop.Source = new ReplayInput(frames);
            if (withFx) new GameObject("Fx").AddComponent<FxPresenter>().transform.SetParent(root);
            Greybox.BuildRoom(root);
            r.player = Greybox.SpawnPlayer(root, new Vector3(0, 0.05f, -10));
            r.enemy = Enemy.Spawn(root, new Vector3(0, 0.05f, -8.4f), "nigori");
            return r;
        }

        static List<InputFrame> Fight()
        {
            var f = new List<InputFrame>();
            for (int i = 0; i < 400; i++)
            {
                var x = new InputFrame();
                if (i % 40 == 20 && i < 140) x.buttons = (int)Buttons.Use;
                if (i == 200) x.buttons = (int)Buttons.Jump;
                f.Add(x);
            }
            return f;
        }

        [UnityTest] // 当たると Hit、倒すと Defeat の知らせが出る
        public IEnumerator Fx_Raised_OnHitAndDefeat()
        {
            int hits = 0, defeats = 0;
            System.Action<Vector3, float> onHit = (p, k) => hits++;
            System.Action<Vector3> onDefeat = p => defeats++;
            Fx.Hit += onHit;
            Fx.Defeat += onDefeat;
            var r = Make(Fight(), true);
            yield return null;
            r.player.GetComponent<PlayerKnead>().Equip(new ToolInstance("hammer", 1, 7));
            while (r.loop.StepOnce()) { }
            Fx.Hit -= onHit;
            Fx.Defeat -= onDefeat;
            Assert.GreaterOrEqual(hits, 2);
            Assert.AreEqual(1, defeats);
            SceneManager.UnloadSceneAsync(r.scene);
        }

        [UnityTest] // 演出があってもなくても、ゲームの結果は同じ（R-TECH-04）
        public IEnumerator Fx_DoesNotChangeResults()
        {
            var a = Make(Fight(), false);
            yield return null;
            a.player.GetComponent<PlayerKnead>().Equip(new ToolInstance("hammer", 1, 7));
            while (a.loop.StepOnce()) { }
            var pa = a.player.transform.position;
            int ha = a.player.GetComponent<PlayerHealth>().Logic.Hearts;
            SceneManager.UnloadSceneAsync(a.scene);
            yield return null;
            var b = Make(Fight(), true);
            yield return null;
            b.player.GetComponent<PlayerKnead>().Equip(new ToolInstance("hammer", 1, 7));
            while (b.loop.StepOnce()) { }
            Assert.AreEqual(pa, b.player.transform.position);
            Assert.AreEqual(ha, b.player.GetComponent<PlayerHealth>().Logic.Hearts);
            SceneManager.UnloadSceneAsync(b.scene);
        }

        [UnityTest] // ヒットストップの間はステップが進まず、終わると進む
        public IEnumerator HitStop_PausesSteps()
        {
            var frames = new List<InputFrame>();
            for (int i = 0; i < 1000; i++) frames.Add(new InputFrame());
            var r = Make(frames, false);
            yield return null;
            int before = r.loop.StepCount;
            r.loop.HitStop(0.3f);
            yield return new WaitForSecondsRealtime(0.15f);
            Assert.AreEqual(before, r.loop.StepCount, "止まっている");
            yield return new WaitForSecondsRealtime(0.45f);
            Assert.Greater(r.loop.StepCount, before, "また進む");
            SceneManager.UnloadSceneAsync(r.scene);
        }
    }
}
