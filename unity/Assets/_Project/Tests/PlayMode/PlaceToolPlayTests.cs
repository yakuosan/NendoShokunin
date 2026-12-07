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
    /// <summary>T-108：置く道具（はしご・板・ばね）。崖を登れる、谷（川）を渡れる、高く跳べる。</summary>
    public class PlaceToolPlayTests
    {
        static int runId;
        Scene scene;
        SimLoop loop;
        PlayerMotor player;
        PlayerKnead knead;
        PlayerToolUse use;
        Transform root;

        void Make(List<InputFrame> frames, Vector3 start)
        {
            scene = SceneManager.CreateScene("Place" + (++runId), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            root = new GameObject("Root").transform;
            SceneManager.MoveGameObjectToScene(root.gameObject, scene);
            loop = new GameObject("SimLoop").AddComponent<SimLoop>();
            loop.transform.SetParent(root);
            loop.PhysicsWorld = scene.GetPhysicsScene();
            loop.Paused = true;
            loop.Source = new ReplayInput(frames);
            Greybox.Box("Floor", new Vector3(0, -0.5f, 0), new Vector3(60, 1, 60), 0.55f, root);
            player = Greybox.SpawnPlayer(root, start);
            knead = player.GetComponent<PlayerKnead>();
            use = player.GetComponent<PlayerToolUse>();
        }

        /// <summary>少し待つ → 使う → 前へ歩く。</summary>
        static List<InputFrame> PlaceThenWalk(int walk, int tail = 50)
        {
            var f = new List<InputFrame>();
            for (int i = 0; i < 5; i++) f.Add(new InputFrame());
            f.Add(new InputFrame { buttons = (int)Buttons.Use });
            for (int i = 0; i < 20; i++) f.Add(new InputFrame());
            for (int i = 0; i < walk; i++) f.Add(new InputFrame { moveY = 1f });
            for (int i = 0; i < tail; i++) f.Add(new InputFrame());
            return f;
        }

        IEnumerator RunAll(System.Action perStep = null)
        {
            int n = 0;
            while (loop.StepOnce()) { perStep?.Invoke(); if (++n % 500 == 0) yield return null; }
        }

        [UnityTest] // はしご（中 3m）：3m の壁に立てかけて、上まで登れる
        public IEnumerator Ladder_Medium_ClimbsThreeMeterWall()
        {
            Make(PlaceThenWalk(250), new Vector3(0, 0.05f, -8.2f));
            Greybox.Box("Wall", new Vector3(0, 1.5f, 8f), new Vector3(8, 3, 30), 0.6f, root);   // 手前の面は z = -7（奥行きを長くして、上で歩いても落ちない）
            yield return null;
            knead.Equip(new ToolInstance("ladder", 1, -1));
            bool climbed = false;
            yield return RunAll(() => climbed |= player.Climbing);
            var p = player.transform.position;
            Debug.Log($"[Ladder] end {p} places {use.Places} fails {use.PlaceFails}");
            Assert.AreEqual(1, use.Places, "壁に立てかけられた");
            Assert.IsNull(knead.Held, "置いたら手からなくなる");
            Assert.IsTrue(climbed, "登った");
            Assert.Greater(p.y, 2.9f, "壁の上に乗った");
            Assert.Greater(p.z, -6.8f);
            SceneManager.UnloadSceneAsync(scene);
            yield return null;
        }

        [UnityTest] // はしご（小 2m）では 3m の壁の上には届かない。壁がない所には置けない
        public IEnumerator Ladder_Small_TooShort_AndNeedsWall()
        {
            Make(PlaceThenWalk(250), new Vector3(0, 0.05f, -8.2f));
            Greybox.Box("Wall", new Vector3(0, 1.5f, 8f), new Vector3(8, 3, 30), 0.6f, root);
            yield return null;
            knead.Equip(new ToolInstance("ladder", 0, -1));
            yield return RunAll();
            Assert.AreEqual(1, use.Places);
            Assert.Less(player.transform.position.y, 2.5f, "小のはしごでは上に乗れない");
            SceneManager.UnloadSceneAsync(scene);
            yield return null;

            Make(PlaceThenWalk(10), new Vector3(0, 0.05f, -8.2f));   // 前に壁がない
            yield return null;
            knead.Equip(new ToolInstance("ladder", 1, -1));
            yield return RunAll();
            Assert.AreEqual(0, use.Places);
            Assert.AreEqual(1, use.PlaceFails);
            Assert.IsNotNull(knead.Held, "置けなかったら、手に持ったまま");
            SceneManager.UnloadSceneAsync(scene);
            yield return null;
        }

        [UnityTest] // 板（大 4m）：3m の谷に橋をかけて渡れる。板がなければ谷に落ちる。90秒で崩れる
        public IEnumerator Board_BridgesGap_ThenCrumbles()
        {
            for (int withBoard = 1; withBoard >= 0; withBoard--)
            {
                var frames = PlaceThenWalk(110);
                Make(frames, new Vector3(0, 2.05f, -2.2f));
                // 高さ 2m の台が2つ、間に 3m の谷（川の代わり）
                Greybox.Box("BankN", new Vector3(0, 1f, -6f), new Vector3(4, 2, 8), 0.6f, root);   // z -10〜-2
                Greybox.Box("BankS", new Vector3(0, 1f, 5f), new Vector3(4, 2, 8), 0.6f, root);    // z 1〜9
                yield return null;
                if (withBoard == 1) knead.Equip(new ToolInstance("board", 2, -1));
                float minY = 10;
                yield return RunAll(() => minY = Mathf.Min(minY, player.transform.position.y));
                var p = player.transform.position;
                Debug.Log($"[Board] with {withBoard} end {p} minY {minY:F2}");
                if (withBoard == 1)
                {
                    Assert.AreEqual(1, use.Places);
                    Assert.Greater(p.z, 2f, "向こう岸に着いた");
                    Assert.Greater(minY, 1.8f, "谷に落ちなかった");
                    // 90秒たつと崩れる
                    for (int i = 0; i < 4600; i++) frames.Add(new InputFrame());
                    var board = use.LastPlaced;
                    yield return RunAll();
                    Assert.IsTrue(board == null, "90秒で崩れて消えた");
                }
                else Assert.Less(minY, 0.5f, "板がなければ谷に落ちる");
                SceneManager.UnloadSceneAsync(scene);
                yield return null;
            }
        }

        [UnityTest] // ばね：乗ると 3／5 m 跳ぶ。着地で転ばない
        public IEnumerator Spring_LaunchesBySize_NoTumble()
        {
            foreach (int size in new[] { 0, 2 })
            {
                Make(PlaceThenWalk(20, 200), new Vector3(0, 0.05f, 0));
                yield return null;
                knead.Equip(new ToolInstance("spring", size, -1));
                float maxY = 0;
                bool tumbled = false;
                var hp = player.GetComponent<PlayerHealth>();
                yield return RunAll(() =>
                {
                    maxY = Mathf.Max(maxY, player.transform.position.y);
                    tumbled |= hp.Logic.Life == PlayerLife.Tumble;
                });
                Debug.Log($"[Spring] size {size} maxY {maxY:F2} jumps {player.SpringJumps}");
                Assert.AreEqual(1, use.Places);
                Assert.GreaterOrEqual(player.SpringJumps, 1);
                Assert.That(maxY, Is.InRange(3f + size - 0.4f, 3f + size + 0.6f), "大きさどおりの高さ");
                Assert.IsFalse(tumbled, "ばねの着地では転ばない");
                SceneManager.UnloadSceneAsync(scene);
                yield return null;
            }
        }
    }
}
