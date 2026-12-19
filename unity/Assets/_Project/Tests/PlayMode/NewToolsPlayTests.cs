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
    /// <summary>T-205：盾・かさ・ブーメラン・おとり人形（設計 5.2、5.3）。</summary>
    public class NewToolsPlayTests
    {
        static int runId;
        Scene scene;
        Transform root;
        SimLoop loop;
        PlayerMotor player;
        PlayerKnead knead;
        List<InputFrame> frames;
        int cursor;

        IEnumerator Make(Vector3 o, Vector3 playerAt)
        {
            scene = SceneManager.CreateScene("Tools" + (++runId), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            SceneManager.SetActiveScene(scene);
            root = new GameObject("Root").transform;
            loop = new GameObject("SimLoop").AddComponent<SimLoop>();
            loop.transform.SetParent(root);
            loop.PhysicsWorld = scene.GetPhysicsScene();
            loop.Paused = true;
            frames = new List<InputFrame>();
            cursor = 0;
            loop.Source = new ReplayInput(frames);
            Greybox.Box("Floor", o + new Vector3(0, -0.5f, 0), new Vector3(60, 1, 60), 0.55f, root);
            player = Greybox.SpawnPlayer(root, o + playerAt);
            knead = player.GetComponent<PlayerKnead>();
            yield return null;
            yield return null;
        }

        /// <summary>n ステップ進める（use：最初のステップで「使う」を押す）。</summary>
        void Steps(int n, bool use = false)
        {
            for (int i = 0; i < n; i++) frames.Add(new InputFrame { buttons = use && i == 0 ? (int)Buttons.Use : 0 });
            for (int i = 0; i < n; i++) loop.StepOnce();
        }

        IEnumerator Done()
        {
            Object.Destroy(root.gameObject);
            yield return null;
            yield return SceneManager.UnloadSceneAsync(scene);
        }

        [UnityTest] // 盾：前から来た攻撃は防ぐ（回数を使う）。後ろからは防げない。回数がなくなると崩れる
        public IEnumerator Shield_BlocksFront()
        {
            var o = new Vector3(1200, 0, 0);
            yield return Make(o, new Vector3(0, 0.05f, 0));
            var hp = player.GetComponent<PlayerHealth>();
            var use = player.GetComponent<PlayerToolUse>();
            knead.Equip(new ToolInstance("shield", 0, 3));   // 小：90°、3回
            Steps(2);
            var front = player.transform.position + player.Facing * 1.2f;
            hp.Hurt(1, front);
            Assert.AreEqual(3, hp.Logic.Hearts, "前からは防ぐ");
            Assert.AreEqual(1, use.Blocks);
            Assert.AreEqual(2, knead.Held.usesLeft);
            var side = player.transform.position + Quaternion.Euler(0, 60, 0) * player.Facing * 1.2f;
            hp.Hurt(1, side);
            Assert.AreEqual(2, hp.Logic.Hearts, "小の盾（90°）は、60° 横からは防げない");
            Steps(80);   // 無敵が切れるまで
            hp.Hurt(1, front);
            hp.Hurt(1, front);
            Assert.IsNull(knead.Held, "3回防ぐと崩れる");
            Assert.AreEqual(2, hp.Logic.Hearts);
            yield return Done();
        }

        [UnityTest] // 盾の「使う」：前の敵を押し返す（ダメージは 0）
        public IEnumerator Shield_Shove()
        {
            var o = new Vector3(1300, 0, 0);
            yield return Make(o, new Vector3(0, 0.05f, 0));
            var e = Enemy.Spawn(root, o + new Vector3(0, 0.05f, 1.6f), "nigori");
            yield return null;   // 敵の Start（シミュレーションに入る）を待つ
            knead.Equip(new ToolInstance("shield", 1, 5));
            Steps(2);
            int hp0 = e.Brain.Hp;
            Steps(20, use: true);
            var d = e.transform.position - player.transform.position; d.y = 0;
            Assert.Greater(d.magnitude, 2.2f, "押し返された");
            Assert.AreEqual(hp0, e.Brain.Hp, "ダメージは 0");
            Assert.AreEqual(1, player.GetComponent<PlayerToolUse>().Shoves);
            yield return Done();
        }

        [UnityTest] // かさ：空中で開くと、落ちる速さが 2.0 m/秒（中）まで。着地で閉じる。開いた時間を数える
        public IEnumerator Umbrella_SlowsFall()
        {
            var o = new Vector3(1400, 0, 0);
            yield return Make(o, new Vector3(0, 10f, 0));
            var use = player.GetComponent<PlayerToolUse>();
            var body = player.GetComponent<Rigidbody>();
            knead.Equip(new ToolInstance("umbrella", 1, -1));
            Steps(15);
            Assert.Less(body.velocity.y, -2.5f, "開く前は、ふつうに落ちる");
            Steps(1, use: true);
            Assert.IsTrue(use.UmbrellaOpen);
            Steps(30);
            Assert.GreaterOrEqual(body.velocity.y, -2.05f, "中のかさは 2.0 m/秒");
            for (int i = 0; i < 400 && !player.Grounded; i++) Steps(1);
            Steps(3);
            Assert.IsTrue(player.Grounded);
            Assert.IsFalse(use.UmbrellaOpen, "着地で閉じる");
            Assert.AreEqual(3, player.GetComponent<PlayerHealth>().Logic.Hearts, "ゆっくり降りたので転ばない");
            Assert.Greater(knead.Held.worn, 1f, "開いた時間を数える（30秒で崩れる）");
            yield return Done();
        }

        [UnityTest] // ブーメラン：通り道の敵みんなに、行きと帰りで当たる。戻ってきたら、また手に持つ
        public IEnumerator Boomerang_HitsAllAndReturns()
        {
            var o = new Vector3(1500, 0, 0);
            yield return Make(o, new Vector3(0, 0.05f, 0));
            var a = Enemy.Spawn(root, o + new Vector3(0, 0.05f, 4f), "dorokko");   // 体力 1
            var b = Enemy.Spawn(root, o + new Vector3(0.2f, 0.05f, 8f), "dorokko");
            yield return null;
            knead.Equip(new ToolInstance("boomerang", 1, 4));   // 中：12m、4回
            Steps(2);
            Steps(1, use: true);
            var use = player.GetComponent<PlayerToolUse>();
            Assert.IsNull(knead.Held, "飛んでいる間は持っていない");
            Assert.IsNotNull(use.Flying);
            for (int i = 0; i < 300 && knead.Held == null; i++) Steps(1);
            Assert.IsFalse(a.Alive, "手前の敵に当たった");
            Assert.IsFalse(b.Alive, "奥の敵にも当たった（通り道の敵みんな）");
            Assert.IsNotNull(knead.Held, "戻ってきた");
            Assert.AreEqual("boomerang", knead.Held.type);
            Assert.AreEqual(3, knead.Held.usesLeft, "投げるたびに1回使う");
            yield return Done();
        }

        [UnityTest] // おとり人形：置くと、近くの敵がそちらへ寄っていく。8秒で消えると、もう寄らない
        public IEnumerator Decoy_LuresEnemies()
        {
            var o = new Vector3(1600, 0, 0);
            yield return Make(o, new Vector3(0, 0.05f, 0));
            knead.Equip(new ToolInstance("decoy", 1, -1));
            Steps(2);
            Steps(3, use: true);
            var use = player.GetComponent<PlayerToolUse>();
            var decoy = use.LastPlaced;
            Assert.IsNotNull(decoy, "置けた");
            Assert.AreEqual("decoy", decoy.Type);
            // 主人公は遠くへ。敵は、おとり人形から 6m（主人公からは見えない遠さ）
            var far = o + new Vector3(-20, 0.05f, -20);
            player.transform.position = far;
            player.GetComponent<Rigidbody>().position = far;
            var e = Enemy.Spawn(root, decoy.transform.position + new Vector3(6f, 0.05f, 0), "nigori");
            yield return null;
            Steps(150);
            Assert.AreSame(decoy, e.LuredBy, "おとり人形に寄っていく");
            var d = e.transform.position - decoy.transform.position; d.y = 0;
            Assert.Less(d.magnitude, 2.5f, "そばまで来た");
            Assert.AreEqual(3, player.GetComponent<PlayerHealth>().Logic.Hearts);
            Steps(320);   // 8秒たつ
            Assert.IsTrue(decoy == null || !decoy.gameObject.activeInHierarchy, "8秒で消える");
            Assert.IsNull(e.LuredBy);
            yield return Done();
        }
    }
}
