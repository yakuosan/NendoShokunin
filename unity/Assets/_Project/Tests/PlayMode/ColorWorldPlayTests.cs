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
    /// <summary>T-105：泉を取り戻すと、紙吹雪が出て、色の輪がゲームの時間で 4秒かけて広がり、質感に半径が渡る。</summary>
    public class ColorWorldPlayTests
    {
        [UnityTest]
        public IEnumerator Restore_SpreadsOverSimTime_AndPushesToShaders()
        {
            var scene = SceneManager.CreateScene("Color1", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var root = new GameObject("Root");
            SceneManager.MoveGameObjectToScene(root, scene);
            var frames = new List<InputFrame>();
            for (int i = 0; i < 260; i++) frames.Add(new InputFrame());
            var loop = new GameObject("SimLoop").AddComponent<SimLoop>();
            loop.transform.SetParent(root.transform);
            loop.PhysicsWorld = scene.GetPhysicsScene();
            loop.Source = new ReplayInput(frames);
            var world = new GameObject("ColorWorld").AddComponent<ColorWorld>();
            world.transform.SetParent(root.transform);
            int confetti = 0;
            System.Action<Vector3> on = p => confetti++;
            Fx.ColorReturn += on;
            yield return null;   // Start で SimLoop に登録される

            Assert.IsTrue(world.Restore("village", new Vector3(3, 0, 4), 40f));
            Assert.IsFalse(world.Restore("village", new Vector3(3, 0, 4), 40f), "同じ泉は2回取り戻せない");
            Assert.AreEqual(1, confetti, "紙吹雪は1回だけ");
            for (int i = 0; i < 100; i++) loop.StepOnce();   // 2秒
            var s = world.Logic.Spots[0];
            Assert.That(s.Radius, Is.GreaterThan(20f).And.LessThan(40f));
            for (int i = 0; i < 100; i++) loop.StepOnce();   // 4秒
            Assert.IsTrue(s.Done);
            world.Push();
            var spots = Shader.GetGlobalVectorArray("_ColorSpots");
            Assert.AreEqual(new Vector4(3, 0, 4, 40f), spots[0]);
            Assert.AreEqual(1f, Shader.GetGlobalFloat("_NendoGreyOn"));

            Fx.ColorReturn -= on;
            Object.Destroy(root);
            yield return null;
            Assert.AreEqual(0f, Shader.GetGlobalFloat("_NendoGreyOn"), "場面が終わったら灰色の決まりを切る");
            yield return SceneManager.UnloadSceneAsync(scene);
        }
    }
}
