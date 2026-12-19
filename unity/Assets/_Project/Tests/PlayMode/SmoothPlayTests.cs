using System.Collections;
using Nendo.Core;
using Nendo.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Nendo.Tests
{
    /// <summary>
    /// カメラのガクガク対策：主人公の見た目は、ステップのあいだも少しずつ進む（体はステップごとにしか動かない）。
    /// バッチの中ではフレームの時間がとても短いので、混ぜる割合を決めて、直接たしかめる。
    /// </summary>
    public class SmoothPlayTests
    {
        class Forever : IInputSource
        {
            public bool TryNext(out InputFrame f) { f = new InputFrame { moveY = 1f }; return true; }
        }

        [UnityTest]
        public IEnumerator Visual_MovesBetweenSteps()
        {
            var scene = SceneManager.CreateScene("Smooth", new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(scene);
            var root = new GameObject("Root").transform;
            var loop = new GameObject("SimLoop").AddComponent<SimLoop>();
            loop.transform.SetParent(root);
            loop.PhysicsWorld = scene.GetPhysicsScene();
            loop.Source = new Forever();
            loop.Paused = true;
            Greybox.Box("Floor", new Vector3(5000, -0.5f, 0), new Vector3(20, 1, 400), 0.55f, root);
            var p = Greybox.SpawnPlayer(root, new Vector3(5000, 0.05f, -80));
            var smooth = p.transform.Find("Smooth");
            Assert.IsNotNull(smooth);
            Assert.IsNotNull(smooth.Find("Visual"), "見た目は Smooth の下");
            var sm = p.GetComponent<RenderSmoother>();
            yield return null;
            for (int i = 0; i < 20; i++) loop.StepOnce();   // 歩き出す
            float last = float.NegativeInfinity;
            for (int step = 0; step < 10; step++)
            {
                loop.StepOnce();
                float body = p.transform.position.z;
                foreach (float a in new[] { 0f, 0.25f, 0.5f, 0.75f, 1f })
                {
                    sm.Apply(a);
                    float v = smooth.position.z;
                    Assert.GreaterOrEqual(v, last - 1e-5f, "見た目は戻らない（ステップをまたいでも）");
                    Assert.LessOrEqual(v, body + 1e-4f, "見た目は体より先へ行かない");
                    if (a > 0) Assert.Greater(v, last + 1e-5f, "体が止まっているあいだも、見た目は進む");
                    last = v;
                }
                Assert.AreEqual(body, last, 1e-4f, "混ぜる割合 1 で、体と同じ所");
            }
            // 復活など大きく動いたときは、混ぜずに体の所へ
            var far = p.transform.position + Vector3.forward * 20f;
            p.GetComponent<Rigidbody>().position = far;
            p.transform.position = far;
            sm.Apply(0.3f);
            Assert.AreEqual(far.z, smooth.position.z, 1e-3f);
            Object.Destroy(root.gameObject);
            yield return SceneManager.UnloadSceneAsync(scene);
        }
    }
}
