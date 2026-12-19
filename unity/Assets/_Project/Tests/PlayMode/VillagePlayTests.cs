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
    /// <summary>
    /// T-106：村（練習の広場）を、練習の順番どおりに最後まで進められるか。
    /// 自動の遊び手（下の Bot）が、画面の情報の代わりに主人公の場所を見て操作する。その入力を記録し、
    /// 新しい村で再生しても同じ所まで進むか（再現性）も確かめる。
    /// </summary>
    public class VillagePlayTests
    {
        static int runId;

        class Run
        {
            public Scene scene;
            public SimLoop loop;
            public PlayerMotor player;
            public VillageTutorial tutorial;
            public Village.Layout layout;
        }

        static IEnumerator Make(Run r, IInputSource source)
        {
            r.scene = SceneManager.CreateScene("Village" + (++runId), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var root = new GameObject("Root").transform;
            SceneManager.MoveGameObjectToScene(root.gameObject, r.scene);
            r.loop = new GameObject("SimLoop").AddComponent<SimLoop>();
            r.loop.transform.SetParent(root);
            r.loop.PhysicsWorld = r.scene.GetPhysicsScene();
            r.loop.Paused = true;               // テストから 1ステップずつ進める
            r.loop.Source = source;
            r.layout = Village.Build(root, ArtSet.Load());
            r.player = Greybox.SpawnPlayer(root, r.layout.PlayerStart);
            foreach (var p in r.layout.Puddles) p.Player = r.player.GetComponent<PlayerClay>();
            r.tutorial = new GameObject("Tutorial").AddComponent<VillageTutorial>();
            r.tutorial.transform.SetParent(root);
            r.tutorial.Layout = r.layout;
            r.tutorial.Player = r.player;
            r.tutorial.ShowText = false;
            yield return null;   // Start（SimLoop への登録）
        }

        /// <summary>自動の遊び手。カメラは北（+z）向きのまま。今の練習の段に合わせて動く。</summary>
        class Bot : IInputSource
        {
            public Run R;
            int t, kneadT = -1, wait, thrownAt;
            public bool TryNext(out InputFrame f)
            {
                t++;
                f = new InputFrame { camYaw = 0, camPitch = 12f };
                var p = R.player.transform.position;
                var knead = R.player.GetComponent<PlayerKnead>();
                switch (R.tutorial.Logic.Step)
                {
                    case TutorialStep.Move:
                    case TutorialStep.Scoop:
                        Go(ref f, p, Village.PuddlePos[0]);
                        break;
                    case TutorialStep.Smash:
                        if (!Go(ref f, p, new Vector3(0, 0, Village.FenceZ - 1.3f)) && t % 25 == 0) f.buttons = (int)Buttons.Use;
                        break;
                    case TutorialStep.Throw:
                        // 粘土だまりの上でボールを作り、的へ投げる（自動で狙う）
                        if (Go(ref f, p, new Vector3(-2f, 0, -5.3f))) break;
                        if (knead.Held != null && knead.Held.type == "ball") { if (t % 20 == 0) { f.buttons = (int)Buttons.Use; thrownAt = t; } break; }
                        if (thrownAt > 0 && t - thrownAt < 80) break;   // 投げたボールが届くまで待つ（次のボールを作って粘土を使い切らない）
                        Knead(ref f, knead, 0f);
                        break;
                    case TutorialStep.Jump:
                        if (Go(ref f, p, new Vector3(0, 0, Village.TerraceZ - 1.2f), 0.5f) && p.z < Village.TerraceZ - 2f) break;
                        f.moveY = 1f;
                        if (t % 30 == 0) f.buttons = (int)Buttons.Jump;
                        break;
                    case TutorialStep.Fight:
                        // ハンマーを作って、にごり兵を叩く
                        if (knead.Held == null || knead.Held.type != "hammer") { Knead(ref f, knead, 40f); break; }
                        var e = R.layout.PracticeEnemy.transform.position;
                        if (Go(ref f, p, e, 1.6f)) break;
                        if (t % 20 == 0) f.buttons = (int)Buttons.Use;
                        break;
                    case TutorialStep.Exit:
                        Go(ref f, p, new Vector3(0, 0, Village.ExitZ + 2f));
                        break;
                }
                return t < 9000;
            }

            /// <summary>まだ遠ければ近づく入力を入れて true。</summary>
            static bool Go(ref InputFrame f, Vector3 p, Vector3 to, float near = 0.35f)
            {
                var d = to - p;
                d.y = 0;
                if (d.magnitude < near) return false;
                d.Normalize();
                f.moveX = d.x; f.moveY = d.z;
                return true;
            }

            /// <summary>こねる：押したまま型の向き（上が 0°、時計回り）へ動かし、少し待って離す。</summary>
            void Knead(ref InputFrame f, PlayerKnead knead, float angleDeg)
            {
                if (wait > 0) { wait--; return; }
                if (kneadT < 0) kneadT = 0;
                if (kneadT < 10)
                {
                    f.buttons = (int)Buttons.Knead;
                    if (kneadT == 0)
                    {
                        f.selX = Mathf.Sin(angleDeg * Mathf.Deg2Rad) * 60f;
                        f.selY = Mathf.Cos(angleDeg * Mathf.Deg2Rad) * 60f;
                    }
                    kneadT++;
                    return;
                }
                kneadT = -1;
                wait = 30;   // 離して、できあがるのを待つ
            }
        }

        [UnityTest]
        public IEnumerator Village_TutorialInOrder_AndReplaySame()
        {
            var a = new Run();
            var bot = new Bot { R = a };
            yield return Make(a, bot);
            a.loop.Recording = new InputRecording();
            var order = new List<TutorialStep> { a.tutorial.Logic.Step };
            int steps = 0;
            while (a.tutorial.Logic.Step != TutorialStep.Done && a.loop.StepOnce())
            {
                steps++;
                if (order[order.Count - 1] != a.tutorial.Logic.Step) order.Add(a.tutorial.Logic.Step);
                if (steps % 500 == 0) yield return null;
            }
            var pa = a.player.transform.position;
            Debug.Log($"[Village] steps {steps} order {string.Join(">", order)} end {pa} fences broken {a.layout.Fences.FindAll(x => x.Broken).Count} hits {a.layout.Targets[0].Hits + a.layout.Targets[1].Hits} respawns {a.player.GetComponent<PlayerHealth>().Respawns} clay {a.player.GetComponent<PlayerClay>().Gauge.Amount} throws {a.player.GetComponent<PlayerToolUse>().Throws} held {a.player.GetComponent<PlayerKnead>().Held?.type}");
            Assert.AreEqual(TutorialStep.Done, a.tutorial.Logic.Step, $"止まった段 {a.tutorial.Logic.Step}（{pa}）");
            CollectionAssert.AreEqual(new[] { TutorialStep.Move, TutorialStep.Scoop, TutorialStep.Smash, TutorialStep.Throw, TutorialStep.Jump, TutorialStep.Fight, TutorialStep.Exit, TutorialStep.Done }, order);
            var frames = a.loop.Recording.frames;
            SceneManager.UnloadSceneAsync(a.scene);
            yield return null;

            // 記録した入力を、新しい村で再生する
            var b = new Run();
            yield return Make(b, new ReplayInput(frames));
            int n = 0;
            while (b.loop.StepOnce()) { if (++n % 500 == 0) yield return null; }
            Assert.AreEqual(TutorialStep.Done, b.tutorial.Logic.Step);
            Assert.That(Vector3.Distance(pa, b.player.transform.position), Is.LessThan(1e-4f), "同じ入力なら同じ所");
            SceneManager.UnloadSceneAsync(b.scene);
            yield return null;
        }

        [UnityTest] // 柵は道をふさぎ、ハンマーで壊すと通れる
        public IEnumerator Fence_BlocksUntilBroken()
        {
            var r = new Run();
            var frames = new List<InputFrame>();
            yield return Make(r, new ReplayInput(frames));
            var body = r.player.GetComponent<Rigidbody>();
            body.position = new Vector3(0, Village.Height(0, Village.FenceZ - 2f) + 0.05f, Village.FenceZ - 2f);
            r.player.transform.position = body.position;
            for (int i = 0; i < 150; i++) frames.Add(new InputFrame { moveY = 1f, buttons = i % 40 == 20 ? (int)Buttons.Jump : 0 });
            while (r.loop.StepOnce()) { }
            Assert.Less(r.player.transform.position.z, Village.FenceZ, "柵は歩いてもジャンプしても越えられない");
            foreach (var f in r.layout.Fences) Assert.IsFalse(f.Broken);
            r.layout.Fences[3].TakeHit(2, r.player.transform.position);
            for (int i = 0; i < 150; i++) frames.Add(new InputFrame { moveY = 1f });
            while (r.loop.StepOnce()) { }
            Assert.Greater(r.player.transform.position.z, Village.FenceZ + 1f, "壊したら通れる");
            SceneManager.UnloadSceneAsync(r.scene);
            yield return null;
        }
    }
}
