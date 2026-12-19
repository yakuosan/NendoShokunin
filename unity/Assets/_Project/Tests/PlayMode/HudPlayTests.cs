using System.Collections;
using Nendo.Core;
using Nendo.Game;
using Nendo.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Nendo.Tests
{
    /// <summary>T-112：ゲーム中の表示（HUD）。常に出すのは3つまで、ゲームの状態どおりに変わる、知らせは出てすぐ消える。</summary>
    public class HudPlayTests
    {
        static int runId;
        Scene scene;
        SimLoop loop;
        PlayerMotor player;
        Hud hud;

        IEnumerator Make(bool mobile = false)
        {
            scene = SceneManager.CreateScene("Hud" + (++runId), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(scene);
            var root = new GameObject("Root").transform;
            loop = new GameObject("SimLoop").AddComponent<SimLoop>();
            loop.transform.SetParent(root);
            loop.PhysicsWorld = scene.GetPhysicsScene();
            loop.Paused = true;
            loop.Source = new ReplayInput(new System.Collections.Generic.List<InputFrame>());
            Greybox.Box("Floor", new Vector3(0, -0.5f, 0), new Vector3(20, 1, 20), 0.55f, root);
            player = Greybox.SpawnPlayer(root, new Vector3(0, 0.05f, 0));
            hud = new GameObject("Hud").AddComponent<Hud>();
            hud.transform.SetParent(root);
            hud.Health = player.GetComponent<PlayerHealth>();
            hud.Clay = player.GetComponent<PlayerClay>();
            hud.Knead = player.GetComponent<PlayerKnead>();
            hud.ForceMobile = mobile;
            yield return null;
            yield return null;
        }

        [UnityTest] // R-UX-06：常に出すのは3つ（ハートと粘土ゲージ、持っている道具、メニュー）。スマホでは道具を使うボタンに出すので2つ
        public IEnumerator AlwaysOn_AtMostThree()
        {
            yield return Make();
            Assert.AreEqual(3, hud.AlwaysOnCount);
            hud.ForceMobile = true;
            yield return null;
            Assert.AreEqual(2, hud.AlwaysOnCount, "スマホでは左下の道具を出さない（親指の下になる）");
            Assert.IsFalse(hud.GoalShowing, "練習の目的は、練習のときだけ出る");
            SceneManager.UnloadSceneAsync(scene);
        }

        [UnityTest] // ハートと粘土ゲージは、ゲームの状態どおり。粘土が足りないと警告、満タンで光る
        public IEnumerator HeartsAndGauge_FollowGame()
        {
            yield return Make();
            Assert.AreEqual(3, hud.HeartsShown);
            player.GetComponent<PlayerHealth>().Hurt(1, player.transform.position + Vector3.forward);
            yield return null;
            Assert.AreEqual(2, hud.HeartsShown);
            var gauge = player.GetComponent<PlayerClay>().Gauge;
            Assert.IsTrue(hud.GaugeWarning, "はじめの粘土は 0：小も作れない");
            gauge.Add(gauge.Max);
            yield return null;
            Assert.IsFalse(hud.GaugeWarning);
            Assert.IsTrue(hud.GaugeFull);
            SceneManager.UnloadSceneAsync(scene);
        }

        [UnityTest] // こねている間は、減る分だけをゲージに出す（大きさが上がると広がる）
        public IEnumerator Knead_ShowsCost()
        {
            yield return Make();
            var knead = player.GetComponent<PlayerKnead>();
            player.GetComponent<PlayerClay>().Gauge.Add(100);
            Assert.AreEqual(0f, hud.CostShownWidth);
            Assert.IsTrue(knead.Logic.Begin());
            yield return null;
            float small = hud.CostShownWidth;
            Assert.Greater(small, 0f);
            knead.Logic.Hold(1.3f, 0, 0);
            yield return null;
            Assert.Greater(hud.CostShownWidth, small * 2.5f, "大（60）は小（20）の3倍");
            knead.Logic.Cancel();
            yield return null;
            Assert.AreEqual(0f, hud.CostShownWidth);
            SceneManager.UnloadSceneAsync(scene);
        }

        [UnityTest] // 道具の残りが少ないとひび（数字は出さない）
        public IEnumerator FewUses_ShowsCrack()
        {
            yield return Make();
            var knead = player.GetComponent<PlayerKnead>();
            knead.Equip(new ToolInstance("hammer", 1, 7));
            yield return null;
            Assert.IsFalse(hud.CrackShown);
            knead.Equip(new ToolInstance("hammer", 1, 2));
            yield return null;
            Assert.IsTrue(hud.CrackShown, "7回のうち残り2回（3割以下）");
            SceneManager.UnloadSceneAsync(scene);
        }

        [UnityTest] // 型を見つけた知らせは出て、数秒で消える
        public IEnumerator Notice_AppearsThenFades()
        {
            yield return Make();
            GameState.OnMold?.Invoke("ladder");
            yield return null;
            Assert.AreEqual(1, hud.NoticeCount);
            yield return new WaitForSecondsRealtime(Hud.NoticeSeconds + 0.4f);
            Assert.AreEqual(0, hud.NoticeCount, "出てすぐ消える（R-UX-07）");
            SceneManager.UnloadSceneAsync(scene);
        }

        [UnityTest] // 数字キーで型を選ぶと、左下に「3 はしご」のように少しの間だけ出る
        public IEnumerator Pick_ShowsChip()
        {
            yield return Make();
            var knead = player.GetComponent<PlayerKnead>();
            knead.Logic.AddMold("ladder");
            var frames = new System.Collections.Generic.List<InputFrame> { new InputFrame { pick = 3 }, new InputFrame() };
            loop.Source = new ReplayInput(frames);
            loop.StepOnce();
            yield return null;
            Assert.AreEqual("ladder", Molds.Ring[knead.Logic.Selected]);
            Assert.IsTrue(hud.PickShowing);
            StringAssert.Contains(Tune.T("tool.ladder"), hud.PickText);
            StringAssert.Contains("3", hud.PickText);
            yield return new WaitForSecondsRealtime(Hud.PickShowSeconds + 0.3f);
            Assert.IsFalse(hud.PickShowing, "少しの間で消える");
            SceneManager.UnloadSceneAsync(scene);
        }

        [UnityTest] // 数字キーで「すぐ作る」：はしご（3）が、前の大きさ（中）ですぐできる。同じ物を持っていれば作らない
        public IEnumerator NumberKey_QuickMakes()
        {
            yield return Make();
            var knead = player.GetComponent<PlayerKnead>();
            knead.Logic.AddMold("ladder");
            var gauge = player.GetComponent<PlayerClay>().Gauge;
            gauge.Add(100);
            var frames = new System.Collections.Generic.List<InputFrame> { new InputFrame { pick = 3 } };
            for (int i = 0; i < 30; i++) frames.Add(new InputFrame());
            frames.Add(new InputFrame { pick = 3 });
            for (int i = 0; i < 30; i++) frames.Add(new InputFrame());
            loop.Source = new ReplayInput(frames);
            for (int i = 0; i < 31; i++) loop.StepOnce();
            Assert.IsNotNull(knead.Held);
            Assert.AreEqual("ladder", knead.Held.type);
            Assert.AreEqual(1, knead.Held.size, "中");
            Assert.AreEqual(60, gauge.Amount);
            for (int i = 0; i < 31; i++) loop.StepOnce();
            Assert.AreEqual(60, gauge.Amount, "同じはしごを持っているので、もう作らない");
            yield return null;
            StringAssert.Contains(Tune.T("size.1"), hud.PickText, "選んだ型と大きさを出す");
            SceneManager.UnloadSceneAsync(scene);
        }

        [UnityTest] // でか兵の腕が刺さると「はしごで肩に登ろう」の案内が出る
        public IEnumerator Hint_DekaheiStuck()
        {
            yield return Make();
            var boss = BossDekahei.Spawn(player.transform.parent, player.transform.position + new Vector3(0, 0, 6f));
            yield return null;
            boss.Preview(BossState.Stuck, 1f, 0f);
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.AreEqual("hint.dekahei.climb", hud.LastHint);
            Assert.Greater(hud.NoticeCount, 0);
            SceneManager.UnloadSceneAsync(scene);
        }
    }
}
