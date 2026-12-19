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
    /// <summary>T-113：村人に近づくと、頭の上に3行までの吹き出しが出る。離れると消える。</summary>
    public class VillagerPlayTests
    {
        static int runId;

        [UnityTest]
        public IEnumerator Approach_ShowsBubble_LeaveHides()
        {
            var scene = SceneManager.CreateScene("Villager" + (++runId), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(scene);
            var root = new GameObject("Root").transform;
            var loop = new GameObject("SimLoop").AddComponent<SimLoop>();
            loop.transform.SetParent(root);
            loop.PhysicsWorld = scene.GetPhysicsScene();
            loop.Paused = true;
            loop.Source = new ReplayInput(new System.Collections.Generic.List<InputFrame>());
            Greybox.Box("Floor", new Vector3(0, -0.5f, 0), new Vector3(20, 1, 20), 0.55f, root);
            var player = Greybox.SpawnPlayer(root, new Vector3(0, 0.05f, -8f));
            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.transform.SetParent(root);
            cam.transform.position = new Vector3(0, 2.5f, -6f);
            cam.transform.LookAt(new Vector3(0, 1.2f, 0));
            var v = Villager.Spawn(root, Vector3.zero, 180f, "gate", "NPC_Villager", ArtSet.Load());
            v.Player = player.transform;
            var ui = new GameObject("Bubbles").AddComponent<SpeechBubbles>();
            ui.transform.SetParent(root);
            ui.Cam = cam;
            yield return null;
            yield return null;
            Assert.AreEqual(0, ui.ShowingCount, "遠いと出ない");

            player.transform.position = new Vector3(0, 0.05f, -2f);
            player.GetComponent<Rigidbody>().position = player.transform.position;
            yield return null;
            yield return null;
            Assert.AreEqual(1, ui.ShowingCount, "2.5m 以内で、ボタンなしで出る（R-UX-04）");
            Assert.AreEqual("ladder_where", v.Topic);
            Assert.AreEqual(v.PageText, ui.TextOf(v));
            Assert.That(ui.LineCount(v), Is.InRange(1, 3), "3行まで");

            player.transform.position = new Vector3(0, 0.05f, -8f);
            player.GetComponent<Rigidbody>().position = player.transform.position;
            yield return null;
            yield return null;
            Assert.AreEqual(0, ui.ShowingCount, "離れると消える");
            SceneManager.UnloadSceneAsync(scene);
        }

        [UnityTest] // 続きのページは自動で送り、▼ は続きがあるときだけ
        public IEnumerator Pages_AutoAdvance()
        {
            var scene = SceneManager.CreateScene("Villager" + (++runId), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(scene);
            var root = new GameObject("Root").transform;
            var player = new GameObject("P").transform;
            player.SetParent(root);
            player.position = new Vector3(0, 0, -1.5f);
            var cam = new GameObject("Cam").AddComponent<Camera>();
            cam.transform.SetParent(root);
            cam.transform.position = new Vector3(0, 2.5f, -6f);
            cam.transform.LookAt(new Vector3(0, 1.2f, 0));
            var v = Villager.Spawn(root, Vector3.zero, 180f, "river", "NPC_Villager", null);
            v.Player = player;
            v.enabled = false;   // 時間はテストで進める
            Villager.All.Add(v);
            var ui = new GameObject("Bubbles").AddComponent<SpeechBubbles>();
            ui.transform.SetParent(root);
            ui.Cam = cam;
            yield return null;
            v.Tick(0.02f);
            yield return null;
            Assert.AreEqual(2, v.PageCount);
            Assert.IsTrue(ui.MoreShown(v), "続きがあると ▼");
            string first = ui.TextOf(v);
            for (int i = 0; i < 400 && v.Logic.Page == 0; i++) v.Tick(0.02f);
            yield return null;
            Assert.AreEqual(1, v.Logic.Page);
            Assert.AreNotEqual(first, ui.TextOf(v));
            Assert.IsFalse(ui.MoreShown(v), "最後のページには ▼ がない");
            for (int i = 0; i < 400 && v.Logic.Showing; i++) v.Tick(0.02f);
            yield return null;
            Assert.AreEqual(0, ui.ShowingCount, "読み終わると消える");
            Villager.All.Remove(v);
            SceneManager.UnloadSceneAsync(scene);
        }
    }
}
