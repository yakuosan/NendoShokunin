using System.Collections;
using System.Collections.Generic;
using Nendo.Core;
using Nendo.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Nendo.Tests
{
    /// <summary>T-114：自動保存（R-SAVE-03）と、続きから遊ぶ。</summary>
    public class SavePlayTests
    {
        static int runId;

        [UnityTest] // 型を取る、粘土の泉に触れる、しずくを取る → そのたびに保存。保存した印を出す合図も出る
        public IEnumerator AutoSave_OnPickupsAndSprings()
        {
            var scene = SceneManager.CreateScene("Save" + (++runId), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(scene);
            var root = new GameObject("Root").transform;
            var loop = new GameObject("SimLoop").AddComponent<SimLoop>();
            loop.transform.SetParent(root);
            loop.PhysicsWorld = scene.GetPhysicsScene();
            loop.Paused = true;
            var frames = new List<InputFrame>();
            for (int i = 0; i < 200; i++) frames.Add(new InputFrame());
            loop.Source = new ReplayInput(frames);   // 入力が尽きると進まないので、何もしない入力を入れておく
            var gs = new GameObject("GameState").AddComponent<GameState>();
            gs.transform.SetParent(root);
            Greybox.Box("Floor", new Vector3(0, -0.5f, 0), new Vector3(40, 1, 40), 0.55f, root);
            var player = Greybox.SpawnPlayer(root, new Vector3(0, 0.05f, 0));
            var store = new MemorySaveStore();
            var save = new GameObject("Save").AddComponent<SaveSystem>();
            save.transform.SetParent(root);
            save.Store = store;
            save.Player = player;
            int signals = 0;
            System.Action onSaved = () => signals++;
            SaveSystem.OnSaved += onSaved;
            var mold = Pickup.Spawn(root, new Vector3(6, 1f, 0), Pickup.Kind.Mold, "ladder", null, null);
            var drop = Pickup.Spawn(root, new Vector3(12, 1f, 0), Pickup.Kind.Drop, "r1.drop3", null, null);
            var spring = ClaySpring.Spawn(root, new Vector3(-6, 0, 0));
            spring.Id = "r1.spring1";
            yield return null;
            loop.StepOnce();
            Assert.AreEqual(0, store.Writes, "何も起きなければ保存しない");

            void Warp(Vector3 p) { player.transform.position = p; player.GetComponent<Rigidbody>().position = p; }
            Warp(new Vector3(6, 0.05f, -1f));   // 型の台（当たりあり）のとなり
            for (int i = 0; i < 3; i++) loop.StepOnce();
            Assert.IsTrue(mold.Taken);
            Assert.AreEqual(1, store.Writes, "型を取ったら保存");
            StringAssert.Contains("ladder", store.Json);
            Warp(new Vector3(-6, 0.05f, 0));
            for (int i = 0; i < 3; i++) loop.StepOnce();
            Assert.AreEqual(2, store.Writes, "粘土の泉に触れたら保存");
            StringAssert.Contains("r1.spring1", store.Json);
            for (int i = 0; i < 20; i++) loop.StepOnce();
            Assert.AreEqual(2, store.Writes, "同じ泉にいる間は、何度も保存しない");
            Warp(new Vector3(12, 0.05f, 0));
            for (int i = 0; i < 3; i++) loop.StepOnce();
            Assert.AreEqual(3, store.Writes, "しずくを取ったら保存");
            StringAssert.Contains("r1.drop3", store.Json);
            Assert.AreEqual(3, signals);
            SaveSystem.OnSaved -= onSaved;
            SceneManager.UnloadSceneAsync(scene);
        }

        [UnityTest] // 保存があると、続きから：最後の粘土の泉から、型・道具・ハート・粘土・取った物・色がそろう
        public IEnumerator Continue_RestoresWorld()
        {
            var d = SaveCodec.Capture(Progress(), 2, 50, new ToolInstance("ladder", 1, 3), TutorialStep.Done);
            var store = new MemorySaveStore { Json = SaveSystem.Encode(d) };
            var scene = SceneManager.CreateScene("SaveContinue" + (++runId));
            SceneManager.SetActiveScene(scene);
            VillageBootstrap.StoreOverride = store;
            GameFlow.NextBoot = BootMode.Continue;
            var boot = new GameObject("Boot").AddComponent<VillageBootstrap>();
            VillageBootstrap.StoreOverride = null;
            Assert.AreEqual(LoadStatus.Ok, boot.Save.LastLoad);
            SaveSystem.SpringPoint("r1.spring2", out var springPos);
            Assert.Less((boot.Player.transform.position - springPos).magnitude, 0.2f, "最後に触った粘土の泉から始まる");
            for (int i = 0; i < 30 && boot.Region1Layout?.Fountain == null; i++) yield return null;
            yield return null;
            var L = boot.Region1Layout;
            Assert.IsNotNull(L, "地方1 の中から始めると、地方1 を作る");
            var hp = boot.Player.GetComponent<PlayerHealth>();
            Assert.AreEqual(2, hp.Logic.Hearts);
            Assert.AreEqual(50, boot.Player.GetComponent<PlayerClay>().Gauge.Amount);
            var knead = boot.Player.GetComponent<PlayerKnead>();
            Assert.IsTrue(knead.Logic.Owns(Molds.IndexOf("ladder")), "取った型を持っている");
            Assert.AreEqual("ladder", knead.Held?.type, "持っていた道具");
            Assert.AreEqual(3, knead.Held.usesLeft);
            Assert.AreEqual(TutorialStep.Done, boot.Tutorial.Logic.Step, "練習は終わっている");
            foreach (var f in boot.Layout.Fences) Assert.IsTrue(f.Broken, "練習の柵は壊れたまま");
            Assert.IsTrue(L.Ladder.Taken, "取った型は出ない");
            Assert.IsTrue(L.Drops[0].Taken);
            Assert.IsFalse(L.Drops[1].Taken);
            Assert.IsTrue(L.Fountain.Restored, "取り戻した泉");
            Assert.IsNull(L.Boss, "番人はもういない");
            Assert.AreEqual(21, GameState.Instance.Progress.ColorPercent);
            Assert.IsTrue(ColorWorld.Instance.Logic.IsRestored("green"), "地方1 は、はじめから色がある");
            Object.Destroy(boot.gameObject);
            SceneManager.UnloadSceneAsync(scene);
        }

        [UnityTest] // 保存が壊れていたら、はじめから（練習の広場の出発点）
        public IEnumerator BrokenSave_StartsNew()
        {
            var store = new MemorySaveStore { Json = "{broken" };
            var scene = SceneManager.CreateScene("SaveBroken" + (++runId));
            SceneManager.SetActiveScene(scene);
            VillageBootstrap.StoreOverride = store;
            GameFlow.NextBoot = BootMode.Continue;
            var boot = new GameObject("Boot").AddComponent<VillageBootstrap>();
            VillageBootstrap.StoreOverride = null;
            yield return null;
            Assert.AreEqual(LoadStatus.Broken, boot.Save.LastLoad);
            Assert.Less((boot.Player.transform.position - boot.Layout.PlayerStart).magnitude, 0.5f);
            Assert.AreEqual(TutorialStep.Move, boot.Tutorial.Logic.Step);
            Object.Destroy(boot.gameObject);
            SceneManager.UnloadSceneAsync(scene);
        }

        static GameProgress Progress()
        {
            var p = new GameProgress();
            p.UnlockMold("ladder");
            p.RestoreFountain("green");
            p.CollectDrop("r1.drop1");
            p.LastSpring = "r1.spring2";
            return p;
        }
    }
}
