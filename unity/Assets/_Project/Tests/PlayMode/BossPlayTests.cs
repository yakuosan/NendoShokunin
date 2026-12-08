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
    /// <summary>T-110：泉の番人でか兵。設計 6.4 の勝ち方（はしごで肩に登り、腕が刺さった間に頭をハンマーで3回）で倒せる。</summary>
    public class BossPlayTests
    {
        static int runId;
        Scene scene;
        SimLoop loop;
        PlayerMotor player;
        Transform root;

        void Make(IInputSource source, Vector3 start)
        {
            scene = SceneManager.CreateScene("Boss" + (++runId), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            root = new GameObject("Root").transform;
            SceneManager.MoveGameObjectToScene(root.gameObject, scene);
            loop = new GameObject("SimLoop").AddComponent<SimLoop>();
            loop.transform.SetParent(root);
            loop.PhysicsWorld = scene.GetPhysicsScene();
            loop.Paused = true;
            loop.Source = source;
            Greybox.Box("Floor", new Vector3(0, -0.5f, 0), new Vector3(60, 1, 60), 0.55f, root);
            player = Greybox.SpawnPlayer(root, start);
        }

        class Still : IInputSource
        {
            public int N;
            public bool TryNext(out InputFrame f) { f = new InputFrame(); return N-- > 0; }
        }

        [UnityTest] // 波は、離れて地面に立っている主人公に当たる。足もと（2.4m より内側）にいれば当たらない
        public IEnumerator Wave_HurtsAway_SafeAtFeet()
        {
            Make(new Still { N = 260 }, new Vector3(0, 0.05f, -2f));
            var far = BossDekahei.Spawn(root, new Vector3(0, 0, 5f));
            yield return null;
            int n = 0;
            while (loop.StepOnce()) if (++n % 500 == 0) yield return null;
            Assert.GreaterOrEqual(far.Brain.Slams, 1);
            Assert.AreEqual(1, far.WaveHitsOnPlayer, "7m 離れて立っていると、波に当たる");
            SceneManager.UnloadSceneAsync(scene);

            Make(new Still { N = 260 }, new Vector3(0, 0.05f, 3.2f));
            var near = BossDekahei.Spawn(root, new Vector3(0, 0, 5f));
            yield return null;
            n = 0;
            while (loop.StepOnce()) if (++n % 500 == 0) yield return null;
            Assert.GreaterOrEqual(near.Brain.Slams, 1);
            Assert.AreEqual(0, near.WaveHitsOnPlayer, "足もとは安全");
            SceneManager.UnloadSceneAsync(scene);
        }

        /// <summary>はしごを立てかけ → ハンマーに持ちかえ → たたいたら登る → 肩の上で、刺さっている間に頭をたたく。</summary>
        class Fighter : IInputSource
        {
            public BossPlayTests T;
            public BossDekahei Boss;
            public int Step, Swings;
            int phase, wait;
            public bool TryNext(out InputFrame f)
            {
                f = new InputFrame { camYaw = 0, camPitch = 12f };
                Step++;
                if (Step > 4000 || Boss.Defeated) return false;
                var knead = T.player.GetComponent<PlayerKnead>();
                var s = Boss.Brain.State;
                switch (phase)
                {
                    case 0: // はしごを立てかける
                        if (Step == 5) f.buttons = (int)Buttons.Use;
                        if (Step == 20) { knead.Equip(new ToolInstance("hammer", 1, 7)); phase = 1; }
                        break;
                    case 1: // たたくのを待って、登る
                        if (s == BossState.Slam || s == BossState.Stuck) phase = 2;
                        break;
                    case 2:
                        f.moveY = 1f;
                        if (Boss.PlayerOnTop && T.player.transform.position.y > BossDekahei.BodyHeight - 0.3f) phase = 3;
                        break;
                    case 3: // 肩の上で、後ろ（頭の方）を向いて、刺さっている間にたたく
                        f.camYaw = 180f;
                        if (s == BossState.Stuck && --wait <= 0) { f.buttons = (int)Buttons.Use; Swings++; wait = 35; }
                        break;
                }
                return true;
            }
        }

        [UnityTest] // 設計 6.4 の勝ち方で倒せる。倒すと、守っていた色の泉が開き、粘土だまりになる
        public IEnumerator Ladder_Hammer_ThreeHeadHits_Wins()
        {
            var fighter = new Fighter { T = this };
            Make(fighter, new Vector3(0, 0.05f, 3.0f));
            var fountain = ColorFountain.Spawn(root, new Vector3(0, 0, -6f), "test", null, null);
            var boss = BossDekahei.Spawn(root, new Vector3(0, 0, 5f), fountain);
            fighter.Boss = boss;
            Assert.IsTrue(fountain.Locked, "番人がいる間は、色の泉は開かない");
            var knead = player.GetComponent<PlayerKnead>();
            knead.Equip(new ToolInstance("ladder", 1, -1));
            yield return null;
            int n = 0;
            while (loop.StepOnce()) if (++n % 500 == 0) yield return null;
            for (int i = 0; i < 120; i++) loop.StepOnce();
            Assert.IsNotNull(player.GetComponent<PlayerToolUse>().LastPlaced, "はしごを立てかけた");
            Assert.AreEqual(3, boss.Brain.HeadHits, $"頭に3回（ステップ {fighter.Step}、振った数 {fighter.Swings}、状態 {boss.Brain.State}）");
            Assert.IsTrue(boss.Defeated);
            Assert.IsFalse(fountain.Locked, "倒すと色の泉が開く");
            int clay = 0;
            foreach (var p in Object.FindObjectsOfType<ClayPuddle>()) if (p.gameObject.scene == scene) clay += p.Logic.Amount;
            Assert.AreEqual(DekaheiBrain.ClayDrop, clay + player.GetComponent<PlayerClay>().Gauge.Amount);
            SceneManager.UnloadSceneAsync(scene);
        }

        [UnityTest] // 地面からハンマーを振っても、頭には届かない
        public IEnumerator Hammer_FromGround_CannotReachHead()
        {
            var frames = new List<InputFrame>();
            for (int i = 0; i < 600; i++) frames.Add(new InputFrame { buttons = i % 30 == 0 ? (int)Buttons.Use : 0 });
            Make(new ReplayInput(frames), new Vector3(0, 0.05f, 3.0f));
            var boss = BossDekahei.Spawn(root, new Vector3(0, 0, 5f));
            player.GetComponent<PlayerKnead>().Equip(new ToolInstance("hammer", 2, 99));
            yield return null;
            int n = 0;
            while (loop.StepOnce()) if (++n % 500 == 0) yield return null;
            Assert.GreaterOrEqual(boss.Brain.Slams, 1);
            Assert.AreEqual(0, boss.Brain.HeadHits);
            SceneManager.UnloadSceneAsync(scene);
        }
    }
}
