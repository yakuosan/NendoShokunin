using System.Collections;
using System.Collections.Generic;
using Nendo.Core;
using Nendo.Game;
using Nendo.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Nendo.Tests
{
    /// <summary>T-204：地方5 火山。記録した入力で火口の庭まで（板で溶岩の川、はしごで崖）。にごり王の3段階。村の道の霧。エンディング。</summary>
    public class Region5PlayTests
    {
        static int runId;

        class Run
        {
            public Scene scene;
            public SimLoop loop;
            public PlayerMotor player;
            public GameState state;
            public Region5.Layout r5;
            public Transform root;
        }

        static Vector3 W(float lx, float lz) => new Vector3(Region5.CenterX + lx, 0, Region5.CenterZ + lz);
        static Vector3 W(Vector2 l) => W(l.x, l.y);
        static readonly string[] AllMolds = { "ball", "hammer", "ladder", "board", "shield", "umbrella" };

        static IEnumerator Make(Run r, IInputSource source, Vector3? at = null, bool boss = false)
        {
            r.scene = SceneManager.CreateScene("Region5_" + (++runId), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            r.root = new GameObject("Root").transform;
            SceneManager.MoveGameObjectToScene(r.root.gameObject, r.scene);
            r.loop = new GameObject("SimLoop").AddComponent<SimLoop>();
            r.loop.transform.SetParent(r.root);
            r.loop.PhysicsWorld = r.scene.GetPhysicsScene();
            r.loop.Paused = true;
            r.loop.Source = source;
            r.state = new GameObject("GameState").AddComponent<GameState>();
            r.state.transform.SetParent(r.root);
            var art = ArtSet.Load();
            r.r5 = Region5.Build(r.root, art, enemies: false);
            var start = at ?? W(Region5.EntranceLX, 50f);
            start.y = Region5.Height(start.x, start.z) + 0.05f;
            r.player = Greybox.SpawnPlayer(r.root, start);
            foreach (var m in AllMolds) r.state.Progress.UnlockMold(m);
            if (boss) r.r5.Boss = BossNigoriOu.Spawn(r.root, Region5.World(Region5.Front), Region5.World(Region5.Arena), art);
            var clay = r.player.GetComponent<PlayerClay>();
            foreach (var p in r.root.GetComponentsInChildren<ClayPuddle>()) p.Player = clay;
            yield return null;
        }

        class Bot : IInputSource
        {
            public enum K { Go, JumpGo, Wait, Knead, Use }
            public struct A { public K k; public Vector3 to; public int n; public string mold; public float yaw; }
            public Run R;
            public readonly List<A> Acts = new List<A>();
            public int Index;
            int t, sub;
            public Bot Go(float lx, float lz) { Acts.Add(new A { k = K.Go, to = W(lx, lz) }); return this; }
            public Bot JumpGo(float lx, float lz) { Acts.Add(new A { k = K.JumpGo, to = W(lx, lz) }); return this; }
            public Bot Wait(int n) { Acts.Add(new A { k = K.Wait, n = n }); return this; }
            public Bot Knead(string mold) { Acts.Add(new A { k = K.Knead, mold = mold }); return this; }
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
                    case K.Knead:
                        if (sub == 0) f.pick = Molds.IndexOf(a.mold) + 1;
                        if (++sub >= 30) Next();
                        return true;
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
            float x = -20f;
            b.Go(Region5.EntranceLX, 34f).Go(-22f, 26f)              // 粘土の泉1
             .Go(-19.5f, 27.5f).Wait(130)                           // 粘土をすくう
             .Go(x, Region5.RiverZ + 3.6f).Wait(10)                 // 溶岩の川の岸
             .Knead("board").Use(180f)                              // 中の板（3m）を北へ置く
             .Go(x, Region5.RiverZ + 0.5f)                          // 板の上
             .JumpGo(x, Region5.RiverZ - 4.5f)                      // 板の先から跳んで、向こう岸へ
             .Go(Region5.MidPuddle.x, Region5.MidPuddle.y).Wait(130) // 粘土だまり（板で減った分）
             .Go(x, Region5.CliffZ + 1.4f).Wait(10)                 // 崖の下
             .Knead("ladder").Use(180f)                             // 中のはしご（3m）を立てかける
             .Go(x, Region5.CliffZ - 1.6f)                          // 登る
             .Go(-12f, -8f)                                         // 粘土の泉2
             .Go(-9.5f, -6.5f).Wait(130);
            return b;
        }

        [UnityTest] // 記録した入力で、入口から火口の台地まで（板で溶岩の川、はしごで崖）。再生しても同じ
        public IEnumerator Region5_ToCrater_AndReplaySame()
        {
            var a = new Run();
            var bot = Route();
            bot.R = a;
            yield return Make(a, bot);
            a.loop.Recording = new InputRecording();
            int n = 0;
            while (a.loop.StepOnce()) { if (++n % 500 == 0) yield return null; }
            var g = a.state.Progress;
            var pa = a.player.transform.position;
            var use = a.player.GetComponent<PlayerToolUse>();
            var hp = a.player.GetComponent<PlayerHealth>();
            Debug.Log($"[Region5] steps {n} act {bot.Index}/{bot.Acts.Count} end {pa} last {g.LastSpring} places {use.Places} fails {use.PlaceFails} respawns {hp.Respawns}");
            Assert.AreEqual(bot.Acts.Count, bot.Index, "道順をすべて進めた");
            Assert.AreEqual(2, use.Places, "板とはしご");
            Assert.AreEqual(0, hp.Respawns, "溶岩に落ちなかった");
            Assert.AreEqual("r5.spring2", g.LastSpring);
            Assert.Greater(pa.y, Region5.Top - 0.3f, "台地の上");
            var frames = a.loop.Recording.frames;
            SceneManager.UnloadSceneAsync(a.scene);
            yield return null;

            var b = new Run();
            yield return Make(b, new ReplayInput(frames));
            n = 0;
            while (b.loop.StepOnce()) { if (++n % 500 == 0) yield return null; }
            Assert.That(Vector3.Distance(pa, b.player.transform.position), Is.LessThan(1e-4f), "同じ入力なら同じ所");
            SceneManager.UnloadSceneAsync(b.scene);
            yield return null;
        }

        [UnityTest] // 溶岩の川に入ると、最後に触った粘土の泉で復活する
        public IEnumerator Lava_RespawnsAtSpring()
        {
            var a = new Run();
            var bot = new Bot();
            bot.Go(Region5.EntranceLX, 34f).Go(-22f, 26f).Go(-22f, 19f).Go(-22f, 15f).Wait(150);
            bot.R = a;
            yield return Make(a, bot);
            int n = 0;
            while (a.loop.StepOnce()) { if (++n % 500 == 0) yield return null; }
            Assert.GreaterOrEqual(a.player.GetComponent<PlayerHealth>().Respawns, 1);
            Assert.AreEqual("r5.spring1", a.state.Progress.LastSpring);
            SceneManager.UnloadSceneAsync(a.scene);
            yield return null;
        }

        /// <summary>
        /// にごり王と戦う自動の遊び手。① ハンマーで兵を倒し、倒れこんだ王を叩く。② 板で堀を渡り、波を跳んで、息切れした王を叩く。
        /// ③ 板で戻って、上昇気流とかさで塔に上がり、泥の印をよけて、下りた王の中心へボール。
        /// 粘土の量はこの遊び手では見ない（足りなくなったら足す。粘土だまりの置き方は別に確かめる）。
        /// </summary>
        class KingFighter : IInputSource
        {
            public Run R;
            public BossNigoriOu King;
            int step, pickedAt = -1000, usedAt = -1000, jumpedAt = -1000, home;
            int mode;          // ②：0 岸へ 1 板を置く 2 板の上へ 3 跳ぶ 4 島 5 戻る 6 外の輪
            bool opened;
            public int Refills, BoardsPlaced;

            Vector3 Island => Region5.World(Region5.Arena);
            Vector3 Polar(float deg, float r) => W(Region5.Arena + new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad)) * r);
            static float Flat(Vector3 d) => new Vector2(d.x, d.z).magnitude;

            static void Toward(ref InputFrame f, Vector3 d, float camYaw)
            {
                d.y = 0;
                if (d.magnitude < 0.15f) return;
                d = Quaternion.Euler(0, -camYaw, 0) * d.normalized;
                f.moveX = d.x; f.moveY = d.z;
            }

            static float YawTo(Vector3 from, Vector3 to) => Mathf.Atan2(to.x - from.x, to.z - from.z) * Mathf.Rad2Deg;

            void Hold(ref InputFrame f, ToolInstance held, string mold)
            {
                if ((held == null || held.type != mold) && step - pickedAt > 25) { f.pick = Molds.IndexOf(mold) + 1; pickedAt = step; }
            }

            public bool TryNext(out InputFrame f)
            {
                step++;
                f = new InputFrame { camYaw = 0, camPitch = 12f };
                if (step > 16000 || King.Defeated) return false;
                var p = R.player;
                var pos = p.transform.position;
                var knead = p.GetComponent<PlayerKnead>();
                var gauge = p.GetComponent<PlayerClay>().Gauge;
                if (gauge.Amount < 40 && King.Brain.Phase < 3) { gauge.Add(100); Refills++; }
                var held = knead.Held;
                var brain = King.Brain;
                switch (brain.Phase)
                {
                    case 1: Phase1(ref f, pos, held); break;
                    case 2: Phase2(ref f, p, pos, held); break;
                    default: Phase3(ref f, p, pos, held, gauge); break;
                }
                return true;
            }

            void Phase1(ref InputFrame f, Vector3 pos, ToolInstance held)
            {
                Hold(ref f, held, "hammer");
                Vector3? target = null;
                foreach (var m in King.Minions) if (m != null && m.Alive && (target == null || Flat(m.transform.position - pos) < Flat(target.Value - pos))) target = m.transform.position;
                if (target == null && King.Brain.State == NigoriOuState.Stunned) target = King.transform.position;
                if (target == null) { Toward(ref f, W(Region5.Front) + new Vector3(0, 0, 3f) - pos, 0); return; }
                float yaw = YawTo(pos, target.Value);
                f.camYaw = yaw;
                float d = Flat(target.Value - pos);
                if (d > 1.9f) Toward(ref f, target.Value - pos, yaw);
                else if (held != null && held.type == "hammer" && step - usedAt > 25) { f.buttons = (int)Buttons.Use; usedAt = step; }
            }

            void Phase2(ref InputFrame f, PlayerMotor p, Vector3 pos, ToolInstance held)
            {
                var brain = King.Brain;
                float r = Flat(pos - Island);
                // 波が近づいたら跳ぶ
                if (brain.WaveRadius >= 0 && brain.WaveRadius < r && r - brain.WaveRadius < 1.3f && p.Grounded && step - jumpedAt > 20 && mode != 3)
                { f.buttons = (int)Buttons.Jump; jumpedAt = step; }
                const float side = 180f;
                var bank = Polar(side, Region5.MoatMid + 3.6f);
                switch (mode)
                {
                    case 0:
                        Toward(ref f, bank - pos, 0);
                        if (Flat(bank - pos) < 0.4f) mode = 1;
                        break;
                    case 1:
                    {
                        f.camYaw = YawTo(pos, Island);
                        if (held == null || held.type != "board") { Hold(ref f, held, "board"); break; }
                        if (step - usedAt > 30 && p.Grounded) { f.buttons = (int)Buttons.Use; usedAt = step; BoardsPlaced++; mode = 2; }
                        break;
                    }
                    case 2:
                    {
                        var onBoard = Polar(side, Region5.MoatMid + 0.5f);
                        bool waveSafe = brain.WaveRadius < 0 || brain.WaveRadius > r + 1f;
                        if (Flat(onBoard - pos) > 0.4f) Toward(ref f, onBoard - pos, 0);
                        else if (waveSafe && p.Grounded && (brain.State == NigoriOuState.Rest || brain.State == NigoriOuState.Pant)) { f.buttons = (int)Buttons.Jump; jumpedAt = step; mode = 3; }
                        break;
                    }
                    case 3:
                    {
                        var land = Polar(side, 2.6f);
                        Toward(ref f, land - pos, 0);
                        if (p.Grounded && step - jumpedAt > 15) mode = r < Region5.MoatMid - Region5.MoatHalf ? 4 : 0;
                        break;
                    }
                    case 4:
                    {
                        Hold(ref f, held, "hammer");
                        var k = King.transform.position;
                        float yaw = YawTo(pos, k);
                        f.camYaw = yaw;
                        var spot = Polar(side, 2.0f);
                        if (Flat(spot - pos) > 0.3f) Toward(ref f, spot - pos, yaw);
                        if (brain.HammerOpen && held != null && held.type == "hammer" && step - usedAt > 25) { f.buttons = (int)Buttons.Use; usedAt = step; }
                        break;
                    }
                }
            }

            void Phase3(ref InputFrame f, PlayerMotor p, Vector3 pos, ToolInstance held, ClayGauge gauge)
            {
                float r = Flat(pos - Island);
                var tower = W(Region5.Tower(0));
                var wind = W(Region5.TowerWind(0));
                float topY = Region5.Top + Region5.TowerHeight;
                if (mode == 4) mode = 5;
                if (mode == 5)
                {
                    // 島から、固まった泥の道を歩いて外の輪へ
                    var mid = Polar(180f, 2.5f);
                    if (r < 2.4f) { Toward(ref f, mid - pos, 0); return; }
                    Toward(ref f, Polar(180f, 12.6f) - pos, 0);
                    if (r > 12f) mode = 6;
                    return;
                }
                bool onTop = p.Grounded && pos.y > topY - 0.3f;
                if (!onTop && p.Grounded && pos.y < topY - 1f)
                {
                    // 外の輪 → 上昇気流
                    opened = false;
                    if (King.Aiming && Flat(King.DropSpot - pos) < BossNigoriOu.DropRadius + 0.8f)
                    {
                        var away = pos - King.DropSpot; away.y = 0;
                        if (away.sqrMagnitude < 0.01f) away = Vector3.right;
                        Toward(ref f, away, 0);
                        return;
                    }
                    if (gauge.Amount < 60) { gauge.Add(100); Refills++; }
                    if (held == null || held.type != "umbrella") { Hold(ref f, held, "umbrella"); return; }
                    Toward(ref f, wind - pos, 0);
                    if (Flat(wind - pos) < 0.5f && step - jumpedAt > 60) { f.buttons = (int)Buttons.Jump; jumpedAt = step; }
                    return;
                }
                if (!p.Grounded && pos.y > Region5.Top + 0.5f && !onTop && mode != 7)
                {
                    if (step - jumpedAt == 9) f.buttons = (int)Buttons.Use;
                    if (pos.y >= topY + 1.5f - 0.4f) opened = true;
                    Toward(ref f, (opened ? tower : wind) - pos, 0);
                    return;
                }
                if (!onTop) return;
                mode = 8;
                // 塔の上：印をよけ、下りたら投げる
                var homeAt = tower + new Vector3(home == 0 ? -1.15f : 1.15f, 0, 0);
                if (King.Aiming && Flat(King.DropSpot - homeAt) < BossNigoriOu.DropRadius + 0.5f) home = 1 - home;
                homeAt = tower + new Vector3(home == 0 ? -1.15f : 1.15f, 0, 0);
                var core = King.Core.position;
                float yaw = YawTo(pos, core);
                f.camYaw = yaw;
                Toward(ref f, homeAt - pos, yaw);
                bool settled = core.y < Island.y + BossNigoriOu.LowHeight + BossNigoriOu.BodyHeight * 0.55f + 0.4f;
                if (King.Brain.BallOpen && !King.Aiming && settled)
                {
                    if (held != null && held.type == "ball") { if (step - usedAt > 75) { f.buttons = (int)Buttons.Use; usedAt = step; } }
                    else if (step - pickedAt > 20 && gauge.Amount >= 20) { f.pick = Molds.IndexOf("ball") + 1; pickedAt = step; }
                }
                if (gauge.Amount < 20 && (held == null || held.type != "ball")) { gauge.Add(60); Refills++; }
            }
        }

        [UnityTest] // にごり王：① 兵を倒して倒れこんだ王をハンマー2回 ② 板で堀を渡り、息切れした王をハンマー2回 ③ 塔に上がって中心へボール3回 → 倒れる → エンディング
        public IEnumerator King_ThreePhases_ThenEnding()
        {
            var r = new Run();
            var fighter = new KingFighter { R = r };
            yield return Make(r, fighter, W(Region5.Front + new Vector2(-6f, 0f)), boss: true);
            fighter.King = r.r5.Boss;
            var screens = new GameObject("Screens").AddComponent<GameScreens>();
            screens.transform.SetParent(r.root);
            GameScreens.EndingDelay = 0f;
            GameFlow.Set(FlowState.Playing);
            r.player.GetComponent<PlayerClay>().Gauge.Add(100);
            yield return null;
            yield return null;
            int n = 0;
            while (r.loop.StepOnce()) { if (++n % 500 == 0) yield return null; }
            var king = fighter.King;
            var hp = r.player.GetComponent<PlayerHealth>();
            Debug.Log($"[King] steps {n} phase {king.Brain.Phase} state {king.Brain.State} summons {king.Brain.Summons} hammer {king.Brain.HammerHits} waves {king.Brain.Waves} waveHits {king.WaveHitsOnPlayer} drops {king.Brain.Drops} dropHits {king.DropHitsOnPlayer} balls {king.Brain.BallHits} boards {fighter.BoardsPlaced} refills {fighter.Refills} hearts {hp.Logic.Hearts} respawns {hp.Respawns} pos {r.player.transform.position}");
            Assert.IsTrue(king.Defeated, "3段階を越えて倒れる");
            Assert.AreEqual(4, king.Brain.HammerHits);
            Assert.AreEqual(NigoriOuBrain.BallHitsToWin, king.Brain.BallHits);
            Assert.GreaterOrEqual(fighter.BoardsPlaced, 1, "板で堀を渡った");
            for (int i = 0; i < 5; i++) yield return null;
            Assert.AreEqual(GameScreens.Panel.Ending, screens.Current, "エンディングが出る");
            Assert.AreEqual(FlowState.Paused, GameFlow.State, "ゲームは止まる");
            Assert.IsTrue(r.state.Progress.Cleared, "クリアを記録");
            Assert.AreEqual($"{r.state.Progress.ColorPercent}%", screens.EndingColorText);
            Assert.IsFalse(screens.EndingPerfectShown, "100% ではない");
            GameScreens.EndingDelay = 3f;
            GameFlow.Set(FlowState.Playing);
            SceneManager.UnloadSceneAsync(r.scene);
            yield return null;
        }

        [UnityTest] // 村の北の端から火山への道は、色の泉が3つでは霧でふさがり、4つで歩いて入れる
        public IEnumerator VillageRoad_NeedsAllFountains()
        {
            for (int pass = 0; pass < 2; pass++)
            {
                bool all = pass == 1;
                var r = new Run();
                var bot = new Bot();
                bot.Acts.Add(new Bot.A { k = Bot.K.Go, to = new Vector3(Village.Region5Road, 0, -26f) });
                bot.Go(Region5.EntranceLX, 30f);
                bot.R = r;
                r.scene = SceneManager.CreateScene("Road5_" + (++runId), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
                r.root = new GameObject("Root").transform;
                SceneManager.MoveGameObjectToScene(r.root.gameObject, r.scene);
                r.loop = new GameObject("SimLoop").AddComponent<SimLoop>();
                r.loop.transform.SetParent(r.root);
                r.loop.PhysicsWorld = r.scene.GetPhysicsScene();
                r.loop.Paused = true;
                r.loop.Source = bot;
                r.state = new GameObject("GameState").AddComponent<GameState>();
                r.state.transform.SetParent(r.root);
                foreach (var fnt in new[] { "green", "pink", "yellow" }) r.state.Progress.RestoreFountain(fnt);
                if (all) r.state.Progress.RestoreFountain("blue");
                var art = ArtSet.Load();
                Village.Build(r.root, art);
                r.r5 = Region5.Build(r.root, art, enemies: false);
                r.player = Greybox.SpawnPlayer(r.root, new Vector3(Village.Region5Road, Village.Height(Village.Region5Road, -22f) + 0.05f, -22f));
                yield return null;
                int n = 0;
                while (r.loop.StepOnce() && n < 3000) { if (++n % 500 == 0) yield return null; }
                var lz = r.player.transform.position.z - Region5.CenterZ;
                Debug.Log($"[Road5] all {all} end {r.player.transform.position} lz {lz}");
                if (all) Assert.Less(lz, 31f, "火山の入口まで歩けた");
                else Assert.Greater(lz, Region5.RoadEndLZ - 1f, "霧でふさがっている");
                SceneManager.UnloadSceneAsync(r.scene);
                yield return null;
            }
        }
    }
}
