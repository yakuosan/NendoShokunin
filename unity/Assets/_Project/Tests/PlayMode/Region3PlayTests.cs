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
    /// <summary>T-202：地方3 おもちゃの町。記録した入力で最後まで（動く積み木で溝、はしご2回で時計台、積み木の段、囲いの庭）。番人の戦い。</summary>
    public class Region3PlayTests
    {
        static int runId;

        class Run
        {
            public Scene scene;
            public SimLoop loop;
            public PlayerMotor player;
            public GameState state;
            public Region3.Layout r3;
        }

        static Vector3 W(float lx, float lz) => new Vector3(Region3.CenterX + lx, 0, Region3.CenterZ + lz);

        static IEnumerator Make(Run r, IInputSource source)
        {
            r.scene = SceneManager.CreateScene("Region3_" + (++runId), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var root = new GameObject("Root").transform;
            SceneManager.MoveGameObjectToScene(root.gameObject, r.scene);
            r.loop = new GameObject("SimLoop").AddComponent<SimLoop>();
            r.loop.transform.SetParent(root);
            r.loop.PhysicsWorld = r.scene.GetPhysicsScene();
            r.loop.Paused = true;
            r.loop.Source = source;
            r.state = new GameObject("GameState").AddComponent<GameState>();
            r.state.transform.SetParent(root);
            r.r3 = Region3.Build(root, ArtSet.Load(), enemies: false);
            var start = W(52f, Region3.EntranceLZ);
            start.y = Region3.Height(start.x, start.z) + 0.05f;
            r.player = Greybox.SpawnPlayer(root, start);
            r.state.Progress.UnlockMold("ladder");   // 地方1 で取ってある
            var clay = r.player.GetComponent<PlayerClay>();
            foreach (var p in root.GetComponentsInChildren<ClayPuddle>()) p.Player = clay;
            yield return null;
        }

        class Bot : IInputSource
        {
            public enum K { Go, JumpGo, Wait, WaitFor, Knead, Use }
            public struct A { public K k; public Vector3 to; public int n; public string mold; public int size; public float yaw; public System.Func<bool> until; }
            public Run R;
            public readonly List<A> Acts = new List<A>();
            public int Index;
            int t, sub;
            public Bot Go(float lx, float lz) { Acts.Add(new A { k = K.Go, to = W(lx, lz) }); return this; }
            public Bot JumpGo(float lx, float lz) { Acts.Add(new A { k = K.JumpGo, to = W(lx, lz) }); return this; }
            public Bot Wait(int n) { Acts.Add(new A { k = K.Wait, n = n }); return this; }
            public Bot WaitFor(System.Func<bool> until) { Acts.Add(new A { k = K.WaitFor, until = until }); return this; }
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
                            if (!p.Grounded) return true;
                            f.buttons = (int)Buttons.Jump;
                        }
                        sub++;
                        if (d.magnitude > 0.2f) { d.Normalize(); f.moveX = d.x; f.moveY = d.z; }
                        return true;
                    }
                    case K.Wait:
                        if (++sub >= a.n) Next();
                        return true;
                    case K.WaitFor:
                        if (a.until()) Next();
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

        static Bot Route(Run r)
        {
            var b = new Bot();
            float aX = Region3.CenterX + Region3.TrenchX + Region3.BlockReach, bX = Region3.CenterX + Region3.TrenchX - Region3.BlockReach;
            MovingBlock Lane0() => r.r3.Blocks[0];
            b.Go(40f, 7f).Go(34f, 12f)                         // 粘土の泉1
             .Go(36.5f, 13.5f).Wait(130)                       // 粘土をすくう（60）
             .Go(28f, -2f)                                     // 盾の型
             .Go(30f, -14f)                                    // しずく1
             .Go(24f, 6f)                                      // 溝の手前（積み木を待つ所）
             .WaitFor(() => Mathf.Abs(Lane0().transform.position.x - aX) < 0.05f && Lane0().Velocity.sqrMagnitude < 1e-6f)
             .Go(Region3.TrenchX + Region3.BlockReach, 6f)     // 積み木に乗る
             .WaitFor(() => Mathf.Abs(Lane0().transform.position.x - bX) < 0.05f && Lane0().Velocity.sqrMagnitude < 1e-6f)   // 向こう岸まで運ばれる（しずく2）
             .Go(9.2f, 6f)                                     // 降りる
             .Go(0f, 2f)                                       // 粘土の泉2
             .Go(2.5f, 3.5f).Wait(150)                         // 粘土を 100 まで
             .Go(-6f, -20f).Go(-14.6f, -20f).Wait(10)          // 時計台の東の面の前
             .Knead("ladder", 1).Use(-90f)                     // 中のはしご（3m）
             .Go(-17.4f, -20f)                                 // 登って、下の段の屋根へ
             .Go(-17f, -23f)                                   // しずく3
             .Go(-16.7f, -20f).Wait(10)
             .Knead("ladder", 1).Use(-90f)                     // 上の段にも、はしご
             .Go(-19.4f, -20f)                                 // 登る
             .Go(-20f, -20f).Wait(5)                           // いちばん上：ブーメランの型
             .Go(-16.9f, -20f).Wait(30)                        // 下の段へ下りる
             .Go(-12f, -20f).Wait(30)                          // 地面へ
             .Go(-32f, 6f)
             .JumpGo(-32f, 10f).JumpGo(-32f, 11.4f)            // 積み木の段（しずく4）
             .Go(-32f, 15f)
             .Go(-6f, 12f)                                     // 粘土の泉3
             .Go(-18f, 14f).Go(-18f, 22f)                      // 囲いの庭へ
             .Go(-27f, 37f)                                    // しずく5
             .Go(-18f, 36f).Wait(10);                          // 色の泉
            return b;
        }

        [UnityTest] // 記録した入力で、地方3 を最後まで（番人の前まで）。再生しても同じ
        public IEnumerator Region3_FullClear_AndReplaySame()
        {
            var a = new Run();
            var bot = Route(a);
            bot.R = a;
            yield return Make(a, bot);
            a.loop.Recording = new InputRecording();
            int n = 0;
            while (a.loop.StepOnce()) { if (++n % 500 == 0) yield return null; }
            var g = a.state.Progress;
            var use = a.player.GetComponent<PlayerToolUse>();
            var pa = a.player.transform.position;
            Debug.Log($"[Region3Full] steps {n} act {bot.Index}/{bot.Acts.Count} end {pa} drops {g.DropCount} molds {string.Join(",", g.OwnedMolds)} last {g.LastSpring} places {use.Places} fails {use.PlaceFails} respawns {a.player.GetComponent<PlayerHealth>().Respawns} clay {a.player.GetComponent<PlayerClay>().Gauge.Amount}");
            Assert.AreEqual(bot.Acts.Count, bot.Index, "道順をすべて進めた");
            Assert.AreEqual(2, use.Places, "はしごを2回立てかけた");
            Assert.AreEqual(0, a.player.GetComponent<PlayerHealth>().Respawns, "溝に落ちなかった");
            Assert.IsTrue(g.HasMold("shield"));
            Assert.IsTrue(g.HasMold("boomerang"), "隠れた型（ブーメラン）");
            Assert.AreEqual(5, g.DropCount, "しずく5つ");
            Assert.IsTrue(a.r3.Fountain.Restored, "黄の色の泉を取り戻した");
            Assert.AreEqual("r3.spring3", g.LastSpring);
            var frames = a.loop.Recording.frames;
            SceneManager.UnloadSceneAsync(a.scene);
            yield return null;

            var b = new Run();
            yield return Make(b, new ReplayInput(frames));
            n = 0;
            while (b.loop.StepOnce()) { if (++n % 500 == 0) yield return null; }
            Assert.That(Vector3.Distance(pa, b.player.transform.position), Is.LessThan(1e-4f), "同じ入力なら同じ所");
            Assert.IsTrue(b.r3.Fountain.Restored);
            SceneManager.UnloadSceneAsync(b.scene);
            yield return null;
        }

        [UnityTest] // おもちゃ箱の溝に落ちると、最後に触った粘土の泉で復活する
        public IEnumerator Trench_RespawnsAtSpring()
        {
            var a = new Run();
            var bot = new Bot();
            bot.Go(40f, 7f).Go(34f, 12f).Go(24f, 0f).Go(16f, 0f).Wait(150);
            bot.R = a;
            yield return Make(a, bot);
            int n = 0;
            while (a.loop.StepOnce()) { if (++n % 500 == 0) yield return null; }
            Assert.GreaterOrEqual(a.player.GetComponent<PlayerHealth>().Respawns, 1);
            Assert.AreEqual("r3.spring1", a.state.Progress.LastSpring);
            SceneManager.UnloadSceneAsync(a.scene);
            yield return null;
        }

        [UnityTest] // ブリキ将軍：よけて壁にぶつけ、目を回している間に背中のゼンマイをハンマーで3回 → 倒れて、色の泉が開く
        public IEnumerator Buriki_CrashIntoWall_ThenHammerKey()
        {
            var r = new Run();
            r.scene = SceneManager.CreateScene("Buriki_" + (++runId), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var root = new GameObject("Root").transform;
            SceneManager.MoveGameObjectToScene(root.gameObject, r.scene);
            r.loop = new GameObject("SimLoop").AddComponent<SimLoop>();
            r.loop.transform.SetParent(root);
            r.loop.PhysicsWorld = r.scene.GetPhysicsScene();
            r.loop.Paused = true;
            var frames = new List<InputFrame>();
            r.loop.Source = new ReplayInput(frames);
            r.state = new GameObject("GameState").AddComponent<GameState>();
            r.state.transform.SetParent(root);
            var o = new Vector3(3000, 0, 0);
            Greybox.Box("Floor", o + new Vector3(0, -0.5f, 0), new Vector3(40, 1, 40), 0.55f, root);
            Greybox.Box("Wall", o + new Vector3(0, 1.3f, 9f), new Vector3(14, 2.6f, 1), 0.4f, root);
            var fountain = ColorFountain.Spawn(root, o + new Vector3(12, 0, 0), "yellow", null, null);
            var boss = BossBuriki.Spawn(root, o + new Vector3(0, 0, -5f), fountain);
            r.player = Greybox.SpawnPlayer(root, o + new Vector3(0, 0.05f, 6f));
            yield return null;
            yield return null;
            var knead = r.player.GetComponent<PlayerKnead>();
            knead.Equip(new ToolInstance("hammer", 1, 9));
            int dodge = 0, swing = 0;
            for (int i = 0; i < 4000 && !boss.Defeated; i++)
            {
                var f = new InputFrame { camYaw = 0, camPitch = 12f };
                var pp = r.player.transform.position;
                if (boss.Brain.ChargeStartNow || (boss.Brain.Charging && dodge > 0)) { if (dodge == 0) dodge = 40; }
                if (dodge > 0) { f.moveX = 1f; dodge--; }                                     // 突進が始まったら横へよける
                else if (boss.Brain.Vulnerable)
                {
                    var spot = boss.transform.position - boss.transform.forward * 2.3f;        // 背中の後ろ
                    var d = spot - pp; d.y = 0;
                    if (d.magnitude > 0.3f) { d.Normalize(); f.moveX = d.x; f.moveY = d.z; f.camYaw = Mathf.Atan2(boss.transform.forward.x, boss.transform.forward.z) * Mathf.Rad2Deg; }
                    else
                    {
                        f.camYaw = Mathf.Atan2(boss.transform.forward.x, boss.transform.forward.z) * Mathf.Rad2Deg;
                        if (++swing % 30 == 1) f.buttons = (int)Buttons.Use;
                    }
                }
                else if (!boss.Brain.Charging)
                {
                    // 壁の前（ボスと壁のあいだ）へもどって、ねらわせる
                    var spot = o + new Vector3(0, 0, 6f);
                    var d = spot - pp; d.y = 0;
                    if (d.magnitude > 0.3f) { d.Normalize(); f.moveX = d.x; f.moveY = d.z; }
                }
                frames.Add(f);
                r.loop.StepOnce();
                if (i % 500 == 0) yield return null;
            }
            Debug.Log($"[Buriki] charges {boss.Brain.Charges} crashes {boss.Brain.Crashes} keyhits {boss.Brain.KeyHits} hearts {r.player.GetComponent<PlayerHealth>().Logic.Hearts}");
            Assert.IsTrue(boss.Defeated, "壁にぶつけて、ゼンマイを3回");
            Assert.GreaterOrEqual(boss.Brain.Crashes, 1);
            Assert.IsFalse(fountain.Locked, "色の泉が開いた");
            SceneManager.UnloadSceneAsync(r.scene);
            yield return null;
        }

        [UnityTest] // 突進に当たると、ハートが1つ減る
        public IEnumerator Buriki_ChargeHurts()
        {
            var r = new Run();
            r.scene = SceneManager.CreateScene("Buriki_" + (++runId), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            var root = new GameObject("Root").transform;
            SceneManager.MoveGameObjectToScene(root.gameObject, r.scene);
            r.loop = new GameObject("SimLoop").AddComponent<SimLoop>();
            r.loop.transform.SetParent(root);
            r.loop.PhysicsWorld = r.scene.GetPhysicsScene();
            r.loop.Paused = true;
            var frames = new List<InputFrame>();
            for (int i = 0; i < 400; i++) frames.Add(new InputFrame());
            r.loop.Source = new ReplayInput(frames);
            var o = new Vector3(3200, 0, 0);
            Greybox.Box("Floor", o + new Vector3(0, -0.5f, 0), new Vector3(40, 1, 40), 0.55f, root);
            var boss = BossBuriki.Spawn(root, o + new Vector3(0, 0, -5f));
            r.player = Greybox.SpawnPlayer(root, o + new Vector3(0, 0.05f, 5f));
            yield return null;
            yield return null;
            for (int i = 0; i < 200; i++) r.loop.StepOnce();
            Assert.AreEqual(2, r.player.GetComponent<PlayerHealth>().Logic.Hearts, "立ったままだと突進に当たる");
            Assert.AreEqual(0, boss.Brain.Crashes);
            SceneManager.UnloadSceneAsync(r.scene);
            yield return null;
        }
    }
}
