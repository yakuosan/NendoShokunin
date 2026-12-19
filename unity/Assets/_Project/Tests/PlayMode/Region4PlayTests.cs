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
    /// <summary>T-203：地方4 雲の上。記録した入力で最後まで（浮かぶ足場で切れ間、上昇気流とかさで雲の壁と塔）。番人 雷雲との戦い。</summary>
    public class Region4PlayTests
    {
        static int runId;

        class Run
        {
            public Scene scene;
            public SimLoop loop;
            public PlayerMotor player;
            public GameState state;
            public Region4.Layout r4;
            public Transform root;
        }

        static Vector3 W(float lx, float lz) => new Vector3(Region4.CenterX + lx, 0, Region4.CenterZ + lz);
        static Vector3 W(Vector2 l) => W(l.x, l.y);

        static IEnumerator Make(Run r, IInputSource source, Vector3? at = null, string[] molds = null)
        {
            r.scene = SceneManager.CreateScene("Region4_" + (++runId), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            r.root = new GameObject("Root").transform;
            SceneManager.MoveGameObjectToScene(r.root.gameObject, r.scene);
            r.loop = new GameObject("SimLoop").AddComponent<SimLoop>();
            r.loop.transform.SetParent(r.root);
            r.loop.PhysicsWorld = r.scene.GetPhysicsScene();
            r.loop.Paused = true;
            r.loop.Source = source;
            r.state = new GameObject("GameState").AddComponent<GameState>();
            r.state.transform.SetParent(r.root);
            r.r4 = Region4.Build(r.root, ArtSet.Load(), enemies: false);
            var start = at ?? W(Region4.EntranceLX, 60f);
            start.y = Region4.Height(start.x, start.z) + 0.05f;
            r.player = Greybox.SpawnPlayer(r.root, start);
            foreach (var m in molds ?? new[] { "ladder", "board" }) r.state.Progress.UnlockMold(m);   // 地方1・2 で取ってある
            var clay = r.player.GetComponent<PlayerClay>();
            foreach (var p in r.root.GetComponentsInChildren<ClayPuddle>()) p.Player = clay;
            yield return null;
        }

        class Bot : IInputSource
        {
            public enum K { Go, JumpGo, Wait, Knead, Ride, DropOff }
            public struct A { public K k; public Vector3 to, wind; public float top; public int n; public string mold; }
            public Run R;
            public readonly List<A> Acts = new List<A>();
            public int Index;
            int t, sub;
            bool opened;
            public Bot Go(float lx, float lz) { Acts.Add(new A { k = K.Go, to = W(lx, lz) }); return this; }
            public Bot JumpGo(float lx, float lz) { Acts.Add(new A { k = K.JumpGo, to = W(lx, lz) }); return this; }
            public Bot Wait(int n) { Acts.Add(new A { k = K.Wait, n = n }); return this; }
            public Bot Knead(string mold) { Acts.Add(new A { k = K.Knead, mold = mold }); return this; }
            /// <summary>上昇気流の中で跳んでかさを開き、上の端まで上がって、to に降りる。</summary>
            public Bot Ride(Vector2 wind, Vector2 to, float top) { Acts.Add(new A { k = K.Ride, wind = W(wind), to = W(to), top = top }); return this; }
            /// <summary>高い所から歩いて降りる。空中でかさを開いて、ゆっくり降りる。</summary>
            public Bot DropOff(float lx, float lz) { Acts.Add(new A { k = K.DropOff, to = W(lx, lz) }); return this; }
            void Next() { Index++; sub = 0; opened = false; }

            static void Toward(ref InputFrame f, Vector3 d)
            {
                d.y = 0;
                if (d.magnitude > 0.15f) { d.Normalize(); f.moveX = d.x; f.moveY = d.z; }
            }

            public bool TryNext(out InputFrame f)
            {
                t++;
                f = new InputFrame { camYaw = 0, camPitch = 12f };
                if (Index >= Acts.Count || t > 30000) return false;
                var a = Acts[Index];
                var p = R.player;
                var pos = p.transform.position;
                switch (a.k)
                {
                    case K.Go:
                    case K.JumpGo:
                    {
                        var d = a.to - pos;
                        d.y = 0;
                        bool landed = a.k == K.Go || (p.Grounded && sub > 10);
                        if (d.magnitude < 0.45f && landed) { Next(); return true; }
                        if (a.k == K.JumpGo && sub == 0)
                        {
                            if (!p.Grounded) return true;
                            f.buttons = (int)Buttons.Jump;
                        }
                        sub++;
                        Toward(ref f, d);
                        return true;
                    }
                    case K.Wait:
                        if (++sub >= a.n) Next();
                        return true;
                    case K.Knead:
                        if (sub == 0) f.pick = Molds.IndexOf(a.mold) + 1;
                        if (++sub >= 30) Next();
                        return true;
                    case K.Ride:
                    {
                        sub++;
                        if (sub == 1) { f.buttons = (int)Buttons.Jump; return true; }
                        if (sub == 10) f.buttons = (int)Buttons.Use;   // 空中でかさを開く
                        if (pos.y >= a.top - 0.4f) opened = true;
                        if (!opened) { Toward(ref f, a.wind - pos); return true; }
                        var d = a.to - pos;
                        Toward(ref f, d);
                        d.y = 0;
                        if (p.Grounded && d.magnitude < 0.5f) Next();
                        return true;
                    }
                    case K.DropOff:
                    {
                        sub++;
                        var d = a.to - pos;
                        Toward(ref f, d);
                        if (!p.Grounded && !opened && sub > 3) { f.buttons = (int)Buttons.Use; opened = true; }
                        d.y = 0;
                        if (p.Grounded && opened && d.magnitude < 0.5f) Next();
                        return true;
                    }
                }
                return true;
            }
        }

        static float Top(float over) => Region4.Base + over + Region4.WindOver;

        static Bot Route()
        {
            var b = new Bot();
            b.Go(40f, 44f).Go(36f, 36f)                        // 粘土の泉1
             .Go(38.5f, 37.5f).Wait(130)                       // 粘土をすくう
             .Go(28f, 36f)                                     // かさの型
             .Go(38f, 28f)                                     // しずく1
             .Go(30f, 24.8f)                                   // 切れ間の手前
             .JumpGo(30f, 21.2f)                               // 浮かぶ足場1
             .Go(30f, 20.3f).JumpGo(30f, 16.8f)                // 浮かぶ足場2（しずく2）
             .Go(30f, 15.9f).JumpGo(30f, 12.4f)                // 向こう岸
             .Go(24f, 9f)                                      // 粘土の泉2
             .Go(26.5f, 10.5f).Wait(150)                       // 粘土を 100 まで
             .Go(Region4.WindUp.x, Region4.WindUp.y)
             .Knead("umbrella")                                // かさ（中）
             .Ride(Region4.WindUp, new Vector2(18f, 0.5f), Top(Region4.CloudWallHeight))   // 上昇気流で雲の壁の上へ（しずく3）
             .Go(18f, -1.5f)
             .DropOff(18f, -6f)                                // かさで北へ降りる
             .Go(8f, -10f)                                     // 粘土の泉3
             .Go(10.5f, -8.5f).Wait(150)
             .Go(8f, -36f).Go(-38f, -38f)                      // しずく5
             .Go(-2f, -34f);
            var w0 = Region4.TowerWind(0);
            var t0 = Region4.Tower(0);
            b.Go(w0.x, w0.y)
             .Ride(w0, t0, Top(Region4.TowerHeight))           // 雲の塔の上（しずく4）
             .Wait(10)
             .DropOff(Region4.Arena.x + 2.2f, Region4.Arena.y) // 庭へ降りる
             .Go(Region4.Arena.x + 0.6f, Region4.Arena.y).Wait(10);   // 青の色の泉
            return b;
        }

        [UnityTest] // 記録した入力で、地方4 を最後まで（番人なし）。再生しても同じ
        public IEnumerator Region4_FullClear_AndReplaySame()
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
            var hp = a.player.GetComponent<PlayerHealth>();
            Debug.Log($"[Region4Full] steps {n} act {bot.Index}/{bot.Acts.Count} end {pa} drops {g.DropCount} molds {string.Join(",", g.OwnedMolds)} last {g.LastSpring} respawns {hp.Respawns} clay {a.player.GetComponent<PlayerClay>().Gauge.Amount} held {a.player.GetComponent<PlayerKnead>().Held?.type}");
            Assert.AreEqual(bot.Acts.Count, bot.Index, "道順をすべて進めた");
            Assert.AreEqual(0, hp.Respawns, "切れ間に落ちなかった");
            Assert.IsTrue(g.HasMold("umbrella"));
            Assert.AreEqual(5, g.DropCount, "しずく5つ");
            Assert.IsTrue(a.r4.Fountain.Restored, "青の色の泉を取り戻した");
            Assert.AreEqual("r4.spring3", g.LastSpring);
            var frames = a.loop.Recording.frames;
            SceneManager.UnloadSceneAsync(a.scene);
            yield return null;

            var b = new Run();
            yield return Make(b, new ReplayInput(frames));
            n = 0;
            while (b.loop.StepOnce()) { if (++n % 500 == 0) yield return null; }
            Assert.That(Vector3.Distance(pa, b.player.transform.position), Is.LessThan(1e-4f), "同じ入力なら同じ所");
            Assert.IsTrue(b.r4.Fountain.Restored);
            SceneManager.UnloadSceneAsync(b.scene);
            yield return null;
        }

        [UnityTest] // 雲の切れ間に落ちると、最後に触った粘土の泉で復活する
        public IEnumerator Gap_RespawnsAtSpring()
        {
            var a = new Run();
            var bot = new Bot();
            bot.Go(40f, 44f).Go(36f, 36f).Go(10f, 26f).Go(10f, 18f).Wait(200);
            bot.R = a;
            yield return Make(a, bot);
            int n = 0;
            while (a.loop.StepOnce()) { if (++n % 500 == 0) yield return null; }
            Assert.GreaterOrEqual(a.player.GetComponent<PlayerHealth>().Respawns, 1);
            Assert.AreEqual("r4.spring1", a.state.Progress.LastSpring);
            SceneManager.UnloadSceneAsync(a.scene);
            yield return null;
        }

        [UnityTest] // かさがなければ、上昇気流で跳んでも雲の壁に上がれない
        public IEnumerator Wind_NeedsUmbrella()
        {
            var a = new Run();
            var bot = new Bot();
            bot.Ride(Region4.WindUp, new Vector2(18f, 0.5f), Top(Region4.CloudWallHeight));
            bot.R = a;
            yield return Make(a, bot, W(Region4.WindUp));
            float maxY = 0;
            for (int i = 0; i < 300; i++) { a.loop.StepOnce(); maxY = Mathf.Max(maxY, a.player.transform.position.y); }
            Assert.Less(maxY, Region4.Base + 2.5f, "跳んだ高さまで");
            SceneManager.UnloadSceneAsync(a.scene);
            yield return null;
        }

        /// <summary>雷雲と戦う自動の遊び手。塔の上に陣取り、雷の印が出たら塔の反対へよけ、下りてきたらボールを投げる。粘土がなくなったら下りてすくう。</summary>
        class Fighter : IInputSource
        {
            public Run R;
            public BossRaiun Boss;
            int step, sub, home = -1, throwWait, phase, jumpedAt = -1000, pickedAt = -1000;   // phase 0：上がる 1：塔の上 2：下りてすくう
            public int Throws, Climbs;
            bool opened;

            public bool TryNext(out InputFrame f)
            {
                step++;
                f = new InputFrame { camYaw = 0, camPitch = 12f };
                if (step > 9000 || Boss.Defeated) return false;
                var p = R.player;
                var pos = p.transform.position;
                var knead = p.GetComponent<PlayerKnead>();
                var clay = p.GetComponent<PlayerClay>().Gauge.Amount;
                var held = knead.Held;
                var tower = W(Region4.Tower(0));
                var wind = W(Region4.TowerWind(0));
                float topY = Region4.Base + Region4.TowerHeight;
                bool onTop = p.Grounded && pos.y > topY - 0.3f;
                if (phase == 0)
                {
                    float top = topY + Region4.WindOver;
                    if (p.Grounded && pos.y < topY - 1f)
                    {
                        opened = false;
                        if (Boss.Aiming && Flat(Boss.StrikeSpot - pos) < BossRaiun.StrikeRadius + 0.8f)
                        {
                            var away = pos - Boss.StrikeSpot; away.y = 0;
                            if (away.sqrMagnitude < 0.01f) away = Vector3.right;
                            Toward(ref f, away, 0);   // 印からよける
                            return true;
                        }
                        if ((held == null || held.type != "umbrella") && clay < 40) { phase = 2; sub = 0; return true; }   // 粘土が足りない
                        if (held == null || held.type != "umbrella")
                        {
                            if (step - pickedAt > 40) { f.pick = Molds.IndexOf("umbrella") + 1; pickedAt = step; }
                            return true;
                        }
                        Toward(ref f, wind - pos, 0);
                        if (Flat(wind - pos) < 0.5f && step - jumpedAt > 60) { f.buttons = (int)Buttons.Jump; jumpedAt = step; }
                        return true;
                    }
                    if (step - jumpedAt == 9) f.buttons = (int)Buttons.Use;   // 空中でかさを開く
                    if (pos.y >= top - 0.4f) opened = true;
                    Toward(ref f, (opened ? tower : wind) - pos, 0);
                    if (onTop) { phase = 1; opened = false; Climbs++; }
                    return true;
                }
                if (phase == 2)
                {
                    sub++;
                    // いちばん近い、粘土の残っている粘土だまりへ
                    ClayPuddle best = null; float bd = float.MaxValue;
                    foreach (var pd in R.r4.ArenaPuddles)
                    {
                        if (pd.Logic.Amount < 20) continue;
                        float dd = Flat(pd.transform.position - pos);
                        if (dd < bd) { bd = dd; best = pd; }
                    }
                    if (Boss.Aiming && Flat(Boss.StrikeSpot - pos) < BossRaiun.StrikeRadius + 0.8f)
                    {
                        var away = pos - Boss.StrikeSpot; away.y = 0;
                        if (away.sqrMagnitude < 0.01f) away = Vector3.right;
                        Toward(ref f, away, 0);   // 印からよける
                    }
                    else if (best != null) Toward(ref f, best.transform.position - pos, 0);
                    if (clay >= 100 || (clay >= 60 && (best == null || bd > 1.5f) && sub > 60)) { phase = 0; sub = 0; }
                    return true;
                }
                // 塔の上
                if (!p.Grounded && pos.y < topY - 1f) { phase = 2; sub = 0; return true; }   // 落ちた
                if (home < 0) home = 0;
                if (Boss.Aiming)
                {
                    var spot = Boss.StrikeSpot;
                    var h = Home(tower, home);
                    if (new Vector2(spot.x - h.x, spot.z - h.z).magnitude < BossRaiun.StrikeRadius + 0.5f) home = 1 - home;   // よける
                }
                var core = Boss.Core.position;
                float yaw = Mathf.Atan2(core.x - pos.x, core.z - pos.z) * Mathf.Rad2Deg;
                f.camYaw = yaw;
                Toward(ref f, Home(tower, home) - pos, yaw);   // 移動はカメラの向きから見た向き
                if (throwWait > 0) throwWait--;
                bool settled = core.y < Boss.Center.y + BossRaiun.LowHeight + 0.4f;   // 下りきってから投げる
                if (Boss.Brain.Vulnerable && !Boss.Aiming && settled)
                {
                    if (held != null && held.type == "ball")
                    {
                        if (throwWait == 0) { f.buttons = (int)Buttons.Use; Throws++; throwWait = 75; }
                    }
                    else if (clay >= 20 && throwWait == 0) { f.pick = Molds.IndexOf("ball") + 1; throwWait = 20; }
                }
                if (clay < 20 && (held == null || held.type != "ball") && !Boss.Brain.Low)
                {
                    phase = 2; sub = 0;   // 休みが終わったら、下りてすくう
                }
                return true;
            }

            static Vector3 Home(Vector3 tower, int i) => tower + new Vector3(0, 0, i == 0 ? -1.15f : 1.15f);
            static float Flat(Vector3 d) => new Vector2(d.x, d.z).magnitude;

            static void Toward(ref InputFrame f, Vector3 d, float camYaw)
            {
                d.y = 0;
                if (d.magnitude < 0.15f) return;
                d = Quaternion.Euler(0, -camYaw, 0) * d.normalized;
                f.moveX = d.x; f.moveY = d.z;
            }
        }

        [UnityTest] // 雷雲：上昇気流とかさで塔に上がり、下りてきた雲の中心にボールを5回 → 倒れて、色の泉が開く
        public IEnumerator Raiun_TowerAndBall()
        {
            var r = new Run();
            var fighter = new Fighter { R = r };
            yield return Make(r, fighter, W(Region4.TowerWind(0)), new[] { "ball", "umbrella" });
            fighter.Boss = BossRaiun.Spawn(r.root, Region4.World(Region4.Arena), r.r4.Fountain, ArtSet.Load());
            r.player.GetComponent<PlayerClay>().Gauge.Add(100);
            yield return null;
            yield return null;
            int n = 0;
            while (r.loop.StepOnce()) { if (++n % 500 == 0) yield return null; }
            var boss = fighter.Boss;
            var hp = r.player.GetComponent<PlayerHealth>();
            Debug.Log($"[Raiun] steps {n} strikes {boss.Brain.Strikes} strikeHits {boss.StrikeHits} rests {boss.Brain.Rests} corehits {boss.Brain.CoreHits} throws {fighter.Throws} climbs {fighter.Climbs} hearts {hp.Logic.Hearts} respawns {hp.Respawns}");
            Assert.IsTrue(boss.Defeated, "中心にボール5回で倒れる");
            Assert.AreEqual(RaiunBrain.CoreHitsToWin, boss.Brain.CoreHits);
            Assert.IsFalse(r.r4.Fountain.Locked, "色の泉が開いた");
            Assert.AreEqual(0, hp.Respawns);
            SceneManager.UnloadSceneAsync(r.scene);
            yield return null;
        }

        [UnityTest] // 雷：印の中に立ったままだと、ハートが1つ減る。地面からボールを投げても、下りてきた雲には届かない
        public IEnumerator Raiun_StrikeHurts_GroundThrowMisses()
        {
            var r = new Run();
            var frames = new List<InputFrame>();
            var src = new ReplayInput(frames);
            var spot = Region4.Arena + new Vector2(-3f, 3f);
            yield return Make(r, src, W(spot), new[] { "ball" });
            var boss = BossRaiun.Spawn(r.root, Region4.World(Region4.Arena), r.r4.Fountain, ArtSet.Load());
            r.player.GetComponent<PlayerClay>().Gauge.Add(100);
            yield return null;
            yield return null;
            var hp = r.player.GetComponent<PlayerHealth>();
            for (int i = 0; i < 1000 && boss.Brain.Strikes < 1; i++) { frames.Add(new InputFrame()); r.loop.StepOnce(); }
            for (int i = 0; i < 5; i++) { frames.Add(new InputFrame()); r.loop.StepOnce(); }
            Assert.AreEqual(2, hp.Logic.Hearts, "立ったままだと雷に当たる");
            // 疲れて下りるまで待ち（その間は印からよける）、地面のまん中の近くから投げる
            int throws = 0;
            for (int i = 0; i < 3000 && boss.Brain.Rests < 1; i++)
            {
                var f = new InputFrame();
                var pos = r.player.transform.position;
                if (boss.Aiming && new Vector2(boss.StrikeSpot.x - pos.x, boss.StrikeSpot.z - pos.z).magnitude < 2.5f)
                {
                    var away = pos - boss.StrikeSpot; away.y = 0;
                    if (away.sqrMagnitude < 0.01f) away = Vector3.right;
                    away.Normalize(); f.moveX = away.x; f.moveY = away.z;
                }
                frames.Add(f); r.loop.StepOnce();
            }
            Assert.IsTrue(boss.Brain.Vulnerable);
            var center = Region4.World(Region4.Arena + new Vector2(-2.5f, 0f));
            for (int i = 0; i < 300 && boss.Brain.Vulnerable; i++)
            {
                var f = new InputFrame();
                var pos = r.player.transform.position;
                var d = center - pos; d.y = 0;
                if (d.magnitude > 0.4f) { d.Normalize(); f.moveX = d.x; f.moveY = d.z; }
                var core = boss.Core.position;
                f.camYaw = Mathf.Atan2(core.x - pos.x, core.z - pos.z) * Mathf.Rad2Deg;
                if (i % 40 == 5) f.pick = Molds.IndexOf("ball") + 1;
                if (i % 40 == 30) { f.buttons = (int)Buttons.Use; throws++; }
                frames.Add(f); r.loop.StepOnce();
            }
            Debug.Log($"[RaiunGround] throws {throws} corehits {boss.Brain.CoreHits} hearts {hp.Logic.Hearts} toolthrows {r.player.GetComponent<PlayerToolUse>().Throws}");
            Assert.Greater(r.player.GetComponent<PlayerToolUse>().Throws, 0, "投げた");
            Assert.AreEqual(0, boss.Brain.CoreHits, "地面からは届かない");
            SceneManager.UnloadSceneAsync(r.scene);
            yield return null;
        }

        [UnityTest] // 村の北の端から道を歩いて、地方4 の入口まで行ける（地方1 の色の泉のあと。前は霧でふさがる）
        public IEnumerator VillageRoad_ReachesRegion4()
        {
            for (int pass = 0; pass < 2; pass++)
            {
                bool green = pass == 1;
                var r = new Run();
                var bot = new Bot();
                bot.Acts.Add(new Bot.A { k = Bot.K.Go, to = new Vector3(Village.Region4Road, 0, -26f) });
                bot.Go(Region4.EntranceLX, 40f);
                bot.R = r;
                r.scene = SceneManager.CreateScene("Road4_" + (++runId), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
                r.root = new GameObject("Root").transform;
                SceneManager.MoveGameObjectToScene(r.root.gameObject, r.scene);
                r.loop = new GameObject("SimLoop").AddComponent<SimLoop>();
                r.loop.transform.SetParent(r.root);
                r.loop.PhysicsWorld = r.scene.GetPhysicsScene();
                r.loop.Paused = true;
                r.loop.Source = bot;
                r.state = new GameObject("GameState").AddComponent<GameState>();
                r.state.transform.SetParent(r.root);
                if (green) r.state.Progress.RestoreFountain("green");
                var art = ArtSet.Load();
                Village.Build(r.root, art);
                r.r4 = Region4.Build(r.root, art, enemies: false);
                r.player = Greybox.SpawnPlayer(r.root, new Vector3(Village.Region4Road, Village.Height(Village.Region4Road, -22f) + 0.05f, -22f));
                yield return null;
                int n = 0;
                while (r.loop.StepOnce() && n < 3000) { if (++n % 500 == 0) yield return null; }
                var pz = r.player.transform.position.z - Region4.CenterZ;
                Debug.Log($"[Road4] green {green} end {r.player.transform.position} lz {pz}");
                if (green) Assert.Less(pz, 41f, "地方4 の入口まで歩けた");
                else Assert.Greater(pz, Region4.RoadEndLZ - 1f, "霧でふさがっている");
                SceneManager.UnloadSceneAsync(r.scene);
                yield return null;
            }
        }
    }
}
