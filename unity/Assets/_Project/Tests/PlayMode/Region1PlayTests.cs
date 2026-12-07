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
    /// T-107：地方1（村のまわり）。村の門から入り、今の道具（ボール・ハンマー・ジャンプ）で行ける所を回る。
    /// 崖の上（色の泉・粘土の泉3・しずく5）は、はしご（T-108）がないと行けないことも確かめる。
    /// </summary>
    public class Region1PlayTests
    {
        static int runId;

        class Run
        {
            public Scene scene;
            public SimLoop loop;
            public PlayerMotor player;
            public GameState state;
            public Region1.Layout r1;
        }

        static IEnumerator Make(Run r, IInputSource source, Vector3 start)
        {
            r.scene = SceneManager.CreateScene("Region1_" + (++runId), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var root = new GameObject("Root").transform;
            SceneManager.MoveGameObjectToScene(root.gameObject, r.scene);
            r.loop = new GameObject("SimLoop").AddComponent<SimLoop>();
            r.loop.transform.SetParent(root);
            r.loop.PhysicsWorld = r.scene.GetPhysicsScene();
            r.loop.Paused = true;
            r.loop.Source = source;
            r.state = new GameObject("GameState").AddComponent<GameState>();
            r.state.transform.SetParent(root);
            var art = ArtSet.Load();
            var village = Village.Build(root, art);
            r.r1 = Region1.Build(root, art, enemies: false);
            r.player = Greybox.SpawnPlayer(root, start);
            var clay = r.player.GetComponent<PlayerClay>();
            foreach (var p in village.Puddles) p.Player = clay;
            foreach (var p in root.GetComponentsInChildren<ClayPuddle>()) p.Player = clay;
            yield return null;
        }

        static Vector3 W(float x, float z) => new Vector3(x, 0, z);

        /// <summary>道順をたどる遊び手。jump の印の所では、進みながら跳ぶ。</summary>
        class Bot : IInputSource
        {
            public Run R;
            public readonly List<(Vector3 to, bool jump)> Route = new List<(Vector3, bool)>();
            public int Index;
            int t;
            public bool TryNext(out InputFrame f)
            {
                t++;
                f = new InputFrame { camYaw = 0, camPitch = 12f };
                if (Index >= Route.Count || t > 8000) return false;
                var p = R.player.transform.position;
                var (to, jump) = Route[Index];
                var d = to - p;
                d.y = 0;
                if (d.magnitude < 0.5f) { Index++; return true; }
                d.Normalize();
                f.moveX = d.x; f.moveY = d.z;
                if (jump && t % 25 == 0) f.buttons = (int)Buttons.Jump;
                return true;
            }
        }

        static Bot MakeRoute()
        {
            var b = new Bot();
            float rz = Region1.RiverLZ(Region1.BridgeLX) + Region1.CenterZ;
            float cz = Region1.CenterZ;
            b.Route.Add((W(0, 31f), false));                       // 村の門を出る
            b.Route.Add((W(0, 40f), false));
            b.Route.Add((W(8f, cz - 28f), false));                 // しずく1
            b.Route.Add((W(20f, cz - 15.5f), false));              // 粘土の泉1
            b.Route.Add((W(-32f, cz - 16.6f), false));             // 石の台の前
            b.Route.Add((W(-32f, cz - 14f), true));                // 跳んで台の上へ（しずく3）
            b.Route.Add((W(-32f, cz - 18f), false));               // 降りる
            b.Route.Add((W(Region1.BridgeLX, rz - 7.5f), false));  // 橋の北のたもと
            b.Route.Add((W(Region1.BridgeLX, rz + 7.8f), false));  // 橋を渡る（しずく2）
            b.Route.Add((W(-12f, cz + 9f), false));                // はしごの型
            b.Route.Add((W(-22f, cz + 8f), false));                // 粘土の泉2
            b.Route.Add((W(10f, cz + 8f), false));
            b.Route.Add((W(Region1.Pool.x, cz + 7f), false));      // 滝の池の手前
            b.Route.Add((W(Region1.Pool.x, cz + 15f), false));     // 滝をくぐって、裏のくぼみへ（しずく4）
            b.Route.Add((W(Region1.Pool.x, cz + 16.4f), false));   // ばねの型
            b.Route.Add((W(Region1.Pool.x, cz + 9f), false));      // 戻る
            b.Route.Add((W(0f, cz + 12f), false));                 // 崖の下
            b.Route.Add((W(0f, cz + 20f), true));                  // 崖へ進みながら跳ぶ（登れないはず）
            return b;
        }

        static Vector3 Start => new Vector3(0, Village.Height(0, 25f) + 0.05f, 25f);

        [UnityTest]
        public IEnumerator Region1_ReachableWithoutLadder_AndReplaySame()
        {
            var a = new Run();
            var bot = MakeRoute();
            bot.R = a;
            yield return Make(a, bot, Start);
            a.loop.Recording = new InputRecording();
            int n = 0;
            float maxYNearCliff = -10;
            while (a.loop.StepOnce())
            {
                var p = a.player.transform.position;
                if (bot.Index == bot.Route.Count - 1) maxYNearCliff = Mathf.Max(maxYNearCliff, p.y);
                if (++n % 500 == 0) yield return null;
            }
            var g = a.state.Progress;
            var pa = a.player.transform.position;
            Debug.Log($"[Region1] steps {n} route {bot.Index}/{bot.Route.Count} end {pa} drops {g.DropCount} molds {string.Join(",", g.OwnedMolds)} last {g.LastSpring} respawns {a.player.GetComponent<PlayerHealth>().Respawns} cliffMaxY {maxYNearCliff:F2}");
            Assert.AreEqual(bot.Route.Count - 1, bot.Index, "崖の手前まで道順どおりに進めた");
            Assert.AreEqual(0, a.player.GetComponent<PlayerHealth>().Respawns, "川に落ちていない");
            for (int i = 0; i < 4; i++) Assert.IsTrue(g.HasDrop($"r1.drop{i + 1}"), $"しずく{i + 1}");
            Assert.IsFalse(g.HasDrop("r1.drop5"), "高台のしずくは、はしごがないと取れない");
            Assert.IsTrue(g.HasMold("ladder"));
            Assert.IsTrue(g.HasMold("spring"), "滝の裏の隠れた型");
            Assert.IsTrue(a.player.GetComponent<PlayerKnead>().Logic.Owns(Molds.IndexOf("ladder")), "取った型でこねられる");
            Assert.AreEqual("r1.spring2", g.LastSpring);
            Assert.AreEqual(4, g.ColorPercent);
            Assert.Less(maxYNearCliff, Region1.Base + Region1.CliffHeight - 0.5f, "崖はジャンプでは登れない");
            Assert.Less(pa.z, Region1.CenterZ + Region1.CliffLZ, "崖の下にいる");
            Assert.IsFalse(a.r1.Fountain.Restored);
            var frames = a.loop.Recording.frames;
            SceneManager.UnloadSceneAsync(a.scene);
            yield return null;

            var b = new Run();
            yield return Make(b, new ReplayInput(frames), Start);
            n = 0;
            while (b.loop.StepOnce()) { if (++n % 500 == 0) yield return null; }
            Assert.That(Vector3.Distance(pa, b.player.transform.position), Is.LessThan(1e-4f), "同じ入力なら同じ所");
            Assert.AreEqual(4, b.state.Progress.DropCount);
            SceneManager.UnloadSceneAsync(b.scene);
            yield return null;
        }

        /// <summary>動きの並び（歩く・待つ・こねる・使う）で進む遊び手（T-108：はしごで崖を登って最後まで）。</summary>
        class ActBot : IInputSource
        {
            public enum K { Go, Wait, Knead, Use }
            public struct A { public K k; public Vector3 to; public bool jump; public int n; public string mold; public int size; }
            public Run R;
            public readonly List<A> Acts = new List<A>();
            public int Index;
            int t, sub;
            public ActBot Go(float x, float z, bool jump = false) { Acts.Add(new A { k = K.Go, to = W(x, z), jump = jump }); return this; }
            public ActBot Wait(int n) { Acts.Add(new A { k = K.Wait, n = n }); return this; }
            public ActBot Knead(string mold, int size) { Acts.Add(new A { k = K.Knead, mold = mold, size = size }); return this; }
            public ActBot Use() { Acts.Add(new A { k = K.Use }); return this; }
            void Next() { Index++; sub = 0; }

            public bool TryNext(out InputFrame f)
            {
                t++;
                f = new InputFrame { camYaw = 0, camPitch = 12f };
                if (Index >= Acts.Count || t > 12000) return false;
                var a = Acts[Index];
                switch (a.k)
                {
                    case K.Go:
                    {
                        var d = a.to - R.player.transform.position;
                        d.y = 0;
                        if (d.magnitude < 0.5f) { Next(); return true; }
                        d.Normalize();
                        f.moveX = d.x; f.moveY = d.z;
                        if (a.jump && t % 25 == 0) f.buttons = (int)Buttons.Jump;
                        return true;
                    }
                    case K.Wait:
                        if (++sub >= a.n) Next();
                        return true;
                    case K.Knead:
                    {
                        // 押して、型の方向へ動かし、大きさの分だけ押し続けて離す。できあがるまで待つ
                        var kt = Tune.Data.knead;
                        int hold = a.size == 0 ? 3 : a.size == 1 ? (int)(kt.secondsToMedium * kt.timeScale / 0.02f) + 3 : (int)(kt.secondsToLarge * kt.timeScale / 0.02f) + 3;
                        if (sub < hold)
                        {
                            f.buttons = (int)Buttons.Knead;
                            if (sub == 0)
                            {
                                float ang = Molds.IndexOf(a.mold) * Molds.StepDeg * Mathf.Deg2Rad;
                                f.selX = Mathf.Sin(ang) * 80f; f.selY = Mathf.Cos(ang) * 80f;
                            }
                        }
                        if (++sub >= hold + 25) Next();
                        return true;
                    }
                    case K.Use:
                        if (sub == 0) f.buttons = (int)Buttons.Use;
                        if (++sub >= 20) Next();
                        return true;
                }
                return true;
            }
        }

        static ActBot FullClearRoute()
        {
            var b = new ActBot();
            float rz = Region1.RiverLZ(Region1.BridgeLX) + Region1.CenterZ;
            float cz = Region1.CenterZ;
            var p2 = Region1.Springs[1] + new Vector2(2.5f, 1.5f);   // 粘土の泉2のそばの粘土だまり
            b.Go(0, 31f).Go(0, 40f)
             .Go(8f, cz - 28f)                                 // しずく1
             .Go(20f, cz - 15.5f)                              // 粘土の泉1
             .Go(-32f, cz - 16.6f).Go(-32f, cz - 14f, true)    // 石の台に跳び乗る（しずく3）
             .Go(-32f, cz - 18f)
             .Go(Region1.BridgeLX, rz - 7.5f).Go(Region1.BridgeLX, rz + 7.8f)   // 橋（しずく2）
             .Go(-12f, cz + 9f)                                // はしごの型
             .Go(-22f, cz + 8f)                                // 粘土の泉2
             .Go(p2.x, cz + p2.y).Wait(120)                    // 粘土をすくう（60）
             .Go(10f, cz + 8f)
             .Go(Region1.Pool.x, cz + 7f).Go(Region1.Pool.x, cz + 15f).Go(Region1.Pool.x, cz + 16.4f)  // 滝の裏（しずく4・ばねの型）
             .Go(Region1.Pool.x, cz + 9f)
             .Go(0f, cz + 12.6f).Wait(10)                      // 崖の下
             .Knead("ladder", 1).Use()                         // 中のはしご（3m）を立てかける
             .Go(0f, cz + 16f)                                 // 登る
             .Go(-25f, cz + 30f)                               // しずく5
             .Go(6f, cz + 34.5f)                               // 粘土の泉3
             .Go(0f, cz + 22.5f).Wait(10);                     // 色の泉
            return b;
        }

        [UnityTest] // T-108：記録した入力で、地方1を最後まで（番人 T-110 の前まで）。再生しても同じ
        public IEnumerator Region1_FullClear_WithLadder_AndReplaySame()
        {
            var a = new Run();
            var bot = FullClearRoute();
            bot.R = a;
            yield return Make(a, bot, Start);
            a.loop.Recording = new InputRecording();
            int n = 0;
            while (a.loop.StepOnce()) { if (++n % 500 == 0) yield return null; }
            var g = a.state.Progress;
            var pa = a.player.transform.position;
            var use = a.player.GetComponent<PlayerToolUse>();
            Debug.Log($"[Region1Full] steps {n} act {bot.Index}/{bot.Acts.Count} end {pa} drops {g.DropCount} molds {string.Join(",", g.OwnedMolds)} last {g.LastSpring} color {g.ColorPercent} places {use.Places} fails {use.PlaceFails} clay {a.player.GetComponent<PlayerClay>().Gauge.Amount}");
            Assert.AreEqual(bot.Acts.Count, bot.Index, "道順をすべて進めた");
            Assert.AreEqual(1, use.Places, "はしごを立てかけた");
            Assert.AreEqual(0, a.player.GetComponent<PlayerHealth>().Respawns);
            Assert.AreEqual(5, g.DropCount, "しずく5つ");
            Assert.IsTrue(a.r1.Fountain.Restored, "色の泉を取り戻した");
            Assert.AreEqual("r1.spring3", g.LastSpring);
            Assert.AreEqual(25, g.ColorPercent, "泉 20% ＋ しずく 5%");
            var frames = a.loop.Recording.frames;
            SceneManager.UnloadSceneAsync(a.scene);
            yield return null;

            var b = new Run();
            yield return Make(b, new ReplayInput(frames), Start);
            n = 0;
            while (b.loop.StepOnce()) { if (++n % 500 == 0) yield return null; }
            Assert.That(Vector3.Distance(pa, b.player.transform.position), Is.LessThan(1e-4f), "同じ入力なら同じ所");
            Assert.IsTrue(b.r1.Fountain.Restored);
            SceneManager.UnloadSceneAsync(b.scene);
            yield return null;
        }

        [UnityTest] // 川に落ちると、最後に触った粘土の泉で復活する（設計 4.3）
        public IEnumerator River_RespawnsAtLastSpring()
        {
            var r = new Run();
            var frames = new List<InputFrame>();
            var spring1 = Region1.World(Region1.Springs[0]);
            yield return Make(r, new ReplayInput(frames), spring1 + Vector3.up * 0.1f);
            for (int i = 0; i < 10; i++) frames.Add(new InputFrame());
            while (r.loop.StepOnce()) { }
            Assert.AreEqual("r1.spring1", r.state.Progress.LastSpring);
            var body = r.player.GetComponent<Rigidbody>();
            float rz = Region1.RiverLZ(10f) + Region1.CenterZ;
            var bank = new Vector3(10f, Region1.Height(10f, rz - 7f) + 0.05f, rz - 7f);
            body.position = bank; r.player.transform.position = bank;
            for (int i = 0; i < 250; i++) frames.Add(new InputFrame { moveY = i < 120 ? 1f : 0f });
            while (r.loop.StepOnce()) { }
            var h = r.player.GetComponent<PlayerHealth>();
            Assert.AreEqual(1, h.Respawns, "川に沈んで復活した");
            Assert.Less(Vector3.Distance(r.player.transform.position, spring1), 1.5f, "粘土の泉1に戻った");
            SceneManager.UnloadSceneAsync(r.scene);
            yield return null;
        }
    }
}
