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
    /// <summary>T-201：地方2 お菓子の丘。記録した入力で最後まで（板でチョコの川、クッキーの段、ゼリーの穴、高台）。番人の戦い。</summary>
    public class Region2PlayTests
    {
        static int runId;

        class Run
        {
            public Scene scene;
            public SimLoop loop;
            public PlayerMotor player;
            public GameState state;
            public Region2.Layout r2;
        }

        static Vector3 W(float lx, float lz) => new Vector3(Region2.CenterX + lx, 0, Region2.CenterZ + lz);

        static IEnumerator Make(Run r, IInputSource source)
        {
            r.scene = SceneManager.CreateScene("Region2_" + (++runId), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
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
            r.r2 = Region2.Build(root, art, enemies: false);
            var start = W(-52f, Region2.EntranceLZ);
            start.y = Region2.Height(start.x, start.z) + 0.05f;
            r.player = Greybox.SpawnPlayer(root, start);
            var clay = r.player.GetComponent<PlayerClay>();
            foreach (var p in root.GetComponentsInChildren<ClayPuddle>()) p.Player = clay;
            yield return null;
        }

        /// <summary>動きの並びで進む遊び手（歩く・跳んで進む・待つ・こねる・使う）。</summary>
        class Bot : IInputSource
        {
            public enum K { Go, JumpGo, Wait, Knead, Use }
            public struct A { public K k; public Vector3 to; public int n; public string mold; public int size; public float yaw; }
            public Run R;
            public readonly List<A> Acts = new List<A>();
            public int Index;
            int t, sub;
            public Bot Go(float lx, float lz) { Acts.Add(new A { k = K.Go, to = W(lx, lz) }); return this; }
            public Bot JumpGo(float lx, float lz) { Acts.Add(new A { k = K.JumpGo, to = W(lx, lz) }); return this; }
            public Bot Wait(int n) { Acts.Add(new A { k = K.Wait, n = n }); return this; }
            public Bot Knead(string mold, int size) { Acts.Add(new A { k = K.Knead, mold = mold, size = size }); return this; }
            public Bot Use(float yaw) { Acts.Add(new A { k = K.Use, yaw = yaw }); return this; }
            void Next() { Index++; sub = 0; }

            public bool TryNext(out InputFrame f)
            {
                t++;
                f = new InputFrame { camYaw = 0, camPitch = 12f };
                if (Index >= Acts.Count || t > 20000) return false;
                var a = Acts[Index];
                var p = R.player;
                switch (a.k)
                {
                    case K.Go:
                    case K.JumpGo:
                    {
                        var d = a.to - p.transform.position;
                        d.y = 0;
                        bool landed = a.k == K.Go || (p.Grounded && sub > 10);
                        if (d.magnitude < 0.45f && landed) { Next(); return true; }
                        if (a.k == K.JumpGo && sub == 0)
                        {
                            if (!p.Grounded) return true;          // 着地してから跳ぶ
                            f.buttons = (int)Buttons.Jump;
                        }
                        sub++;
                        if (d.magnitude > 0.2f) { d.Normalize(); f.moveX = d.x; f.moveY = d.z; }
                        return true;
                    }
                    case K.Wait:
                        if (++sub >= a.n) Next();
                        return true;
                    case K.Knead:
                    {
                        // 数字キーで「すぐ作る」（はしご・板の大きさは、はじめから中）
                        if (sub == 0) f.pick = Molds.IndexOf(a.mold) + 1;
                        if (++sub >= 30) Next();
                        return true;
                    }
                    case K.Use:
                        f.camYaw = a.yaw;
                        if (sub == 0) f.buttons = (int)Buttons.Use;
                        if (++sub >= 20) Next();
                        return true;
                }
                return true;
            }
        }

        static Bot Route()
        {
            var b = new Bot();
            var pit = Region2.Pit;
            b.Go(-40f, 7f).Go(-34f, 12f)                       // 粘土の泉1
             .Go(-31.5f, 13.5f).Wait(130)                      // 粘土をすくう
             .Go(-28f, -2f)                                    // 板の型
             .Go(-30f, -14f)                                   // しずく1
             .Go(-24f, 6f).Go(-19.6f, 6f).Wait(10)             // チョコの川の岸
             .Knead("board", 1).Use(90f)                       // 中の板（3m）を西へ置く
             .Go(-16.5f, 6f)                                   // 板の上（しずく2）
             .JumpGo(-11.5f, 6f)                               // 板の先から跳んで、向こう岸へ
             .Go(-4f, 2f)                                      // 粘土の泉2
             .Go(-1.5f, 3.5f).Wait(130)
             .Go(-9f, -24f).Go(-9f, -33f).Go(-4f, -33f)        // クッキーの段の後ろ（高い面）を回って、低い方へ
             .JumpGo(-4f, -29.8f).JumpGo(-4f, -28.6f).JumpGo(-4f, -27.2f)   // クッキーの段（しずく3）
             .Go(-4f, -22f)
             .Go(pit.x - 7f, pit.y + 0.6f)                     // ゼリーの穴の西
             .Go(pit.x - 1.4f, pit.y + 0.6f)                   // 穴に下りて、底のおとり人形の型
             .Go(pit.x, pit.y - 1.5f)                          // しずく4
             .Go(pit.x + 1.6f, pit.y)                          // 東の跳ねるゼリーで跳ね上がる
             .Go(pit.x + 10f, pit.y)                           // 跳ねている間に穴の外へ
             .Go(10f, 9f).Go(10f, 12f)                         // 高台の前の跳ねるゼリー
             .Go(10f, 17f)                                     // 高台に乗る
             .Go(36f, 20f)                                     // しずく5
             .Go(30f, 34f)                                     // 粘土の泉3
             .Go(16f, 24f).Wait(10);                           // 色の泉
            return b;
        }

        [UnityTest] // 記録した入力で、地方2 を最後まで（番人の前まで）。再生しても同じ
        public IEnumerator Region2_FullClear_AndReplaySame()
        {
            var a = new Run();
            var bot = Route();
            bot.R = a;
            yield return Make(a, bot);
            a.loop.Recording = new InputRecording();
            int n = 0;
            while (a.loop.StepOnce()) { if (++n % 500 == 0) yield return null; }
            var g = a.state.Progress;
            var use = a.player.GetComponent<PlayerToolUse>();
            var pa = a.player.transform.position;
            Debug.Log($"[Region2Full] steps {n} act {bot.Index}/{bot.Acts.Count} end {pa} drops {g.DropCount} molds {string.Join(",", g.OwnedMolds)} last {g.LastSpring} places {use.Places} respawns {a.player.GetComponent<PlayerHealth>().Respawns} jelly {string.Join(",", a.r2.Jellies.ConvertAll(j => j.Bounces))}");
            Assert.AreEqual(bot.Acts.Count, bot.Index, "道順をすべて進めた");
            Assert.AreEqual(1, use.Places, "板を置いた");
            Assert.AreEqual(0, a.player.GetComponent<PlayerHealth>().Respawns, "チョコに落ちなかった");
            Assert.IsTrue(g.HasMold("board"));
            Assert.IsTrue(g.HasMold("decoy"), "隠れた型（おとり人形）");
            Assert.AreEqual(5, g.DropCount, "しずく5つ");
            Assert.IsTrue(a.r2.Fountain.Restored, "桃の色の泉を取り戻した");
            Assert.AreEqual("r2.spring3", g.LastSpring);
            var frames = a.loop.Recording.frames;
            SceneManager.UnloadSceneAsync(a.scene);
            yield return null;

            var b = new Run();
            yield return Make(b, new ReplayInput(frames));
            n = 0;
            while (b.loop.StepOnce()) { if (++n % 500 == 0) yield return null; }
            Assert.That(Vector3.Distance(pa, b.player.transform.position), Is.LessThan(1e-4f), "同じ入力なら同じ所");
            Assert.IsTrue(b.r2.Fountain.Restored);
            SceneManager.UnloadSceneAsync(b.scene);
            yield return null;
        }

        [UnityTest] // チョコの川に落ちると、最後に触った粘土の泉で復活する
        public IEnumerator Chocolate_RespawnsAtSpring()
        {
            var a = new Run();
            var bot = new Bot();
            bot.Go(-40f, 7f).Go(-34f, 12f).Go(-24f, 6f).Go(-14f, 6f).Wait(150);
            bot.R = a;
            yield return Make(a, bot);
            int n = 0;
            while (a.loop.StepOnce()) { if (++n % 500 == 0) yield return null; }
            var hp = a.player.GetComponent<PlayerHealth>();
            Assert.GreaterOrEqual(hp.Respawns, 1, "チョコに沈んだ");
            Assert.AreEqual("r2.spring1", a.state.Progress.LastSpring);
            SceneManager.UnloadSceneAsync(a.scene);
            yield return null;
        }

        // ---------------------------------------------------------------- 番人
        static IEnumerator Arena(Run r, List<InputFrame> frames, out BossWataame boss, out ColorFountain fountain)
        {
            r.scene = SceneManager.CreateScene("Wataame_" + (++runId), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var root = new GameObject("Root").transform;
            SceneManager.MoveGameObjectToScene(root.gameObject, r.scene);
            r.loop = new GameObject("SimLoop").AddComponent<SimLoop>();
            r.loop.transform.SetParent(root);
            r.loop.PhysicsWorld = r.scene.GetPhysicsScene();
            r.loop.Paused = true;
            r.loop.Source = new ReplayInput(frames);
            r.state = new GameObject("GameState").AddComponent<GameState>();
            r.state.transform.SetParent(root);
            var o = new Vector3(0, 0, 3000);
            Greybox.Box("Floor", o + new Vector3(0, -0.5f, 0), new Vector3(40, 1, 40), 0.55f, root);
            fountain = ColorFountain.Spawn(root, o + new Vector3(0, 0, 14), "pink", null, null);
            boss = BossWataame.Spawn(root, o + new Vector3(0, 0, 9), fountain);
            r.player = Greybox.SpawnPlayer(root, o + new Vector3(0, 0.05f, -1));
            return Wait();
        }

        static IEnumerator Wait() { yield return null; yield return null; }

        [UnityTest] // 綿あめが当たると遅くなる（ハートは減らない）。口が開いた間にボールを口に3回で倒れ、色の泉が開く
        public IEnumerator Wataame_BallToMouthThreeTimes()
        {
            var r = new Run();
            var frames = new List<InputFrame>();
            yield return Arena(r, frames, out var boss, out var fountain);
            Assert.IsTrue(fountain.Locked, "倒すまで泉は開かない");
            var knead = r.player.GetComponent<PlayerKnead>();
            var use = r.player.GetComponent<PlayerToolUse>();
            int slowedBefore = CottonCandy.Slowed;
            bool wasOpen = false;
            for (int i = 0; i < 6000 && !boss.Defeated; i++)
            {
                if (knead.Held == null && !boss.Brain.MouthOpen) knead.Equip(new ToolInstance("ball", 1, 1));
                bool open = boss.Brain.MouthOpen;
                var f = new InputFrame { camYaw = 0, camPitch = 12f };
                if (open && !wasOpen) f.buttons = (int)Buttons.Use;   // 口が開いたら、すぐ投げる（狙いは自動で口へ）
                wasOpen = open;
                frames.Add(f);
                r.loop.StepOnce();
                if (i % 500 == 0) yield return null;
            }
            Debug.Log($"[Wataame] hits {boss.Brain.MouthHits} throws {boss.Brain.Throws} candies {boss.CandiesThrown} slowed {CottonCandy.Slowed - slowedBefore} balls {use.Throws}");
            Assert.IsTrue(boss.Defeated, "口にボールを3回で倒れた");
            Assert.AreEqual(WataameBrain.MouthHitsToWin, boss.Brain.MouthHits);
            Assert.IsFalse(fountain.Locked, "色の泉が開いた");
            Assert.Greater(CottonCandy.Slowed - slowedBefore, 0, "立ったままだと綿あめが当たって遅くなる");
            Assert.AreEqual(3, r.player.GetComponent<PlayerHealth>().Logic.Hearts, "綿あめではハートは減らない");
            SceneManager.UnloadSceneAsync(r.scene);
            yield return null;
        }

        [UnityTest] // 盾を構えていると、綿あめを防げる（遅くならない）
        public IEnumerator Wataame_ShieldBlocksCandy()
        {
            var r = new Run();
            var frames = new List<InputFrame>();
            yield return Arena(r, frames, out var boss, out _);
            r.player.GetComponent<PlayerKnead>().Equip(new ToolInstance("shield", 2, 8));
            int blocked = CottonCandy.Blocked, slowed = CottonCandy.Slowed;
            for (int i = 0; i < 400; i++) { frames.Add(new InputFrame { camYaw = 0, camPitch = 12f }); r.loop.StepOnce(); }
            Assert.Greater(boss.CandiesThrown, 1);
            Assert.Greater(CottonCandy.Blocked - blocked, 0, "盾で防いだ");
            Assert.AreEqual(slowed, CottonCandy.Slowed, "遅くならなかった");
            Assert.IsFalse(r.player.Slowed);
            SceneManager.UnloadSceneAsync(r.scene);
            yield return null;
        }
    }
}
