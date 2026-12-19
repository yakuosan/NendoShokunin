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
    /// <summary>T-206：かたぶつ・どろなげ・いろすいが、灰色の部屋で設計 6.2 どおりに動くか。</summary>
    public class NewEnemiesPlayTests
    {
        static int runId;
        Scene scene;
        SimLoop loop;
        PlayerMotor player;
        Transform root;
        List<InputFrame> frames;

        void Make()
        {
            frames = new List<InputFrame>();
            scene = SceneManager.CreateScene("NewEnemy" + (++runId), new CreateSceneParameters(LocalPhysicsMode.Physics3D));
            root = new GameObject("Root").transform;
            SceneManager.MoveGameObjectToScene(root.gameObject, scene);
            loop = new GameObject("SimLoop").AddComponent<SimLoop>();
            loop.transform.SetParent(root);
            loop.PhysicsWorld = scene.GetPhysicsScene();
            loop.Paused = true;
            loop.Source = new ReplayInput(frames);
            Greybox.BuildRoom(root);
            player = Greybox.SpawnPlayer(root, new Vector3(0, 0.05f, -10));
        }

        void Step(InputFrame f) { frames.Add(f); loop.StepOnce(); }

        [UnityTest] // かたぶつ：正面からのハンマー（中）は盾で防ぐ。大のハンマーで正面から叩くと盾が割れて効く
        public IEnumerator Katabutsu_BlocksFront_BigHammerBreaks()
        {
            Make();
            var e = Enemy.Spawn(root, new Vector3(0, 0.05f, -8.3f), "katabutsu");
            yield return null;
            var knead = player.GetComponent<PlayerKnead>();
            knead.Equip(new ToolInstance("hammer", 1, 7));
            int hp0 = e.Brain.Hp;
            for (int i = 0; i < 90; i++) Step(new InputFrame { buttons = i % 30 == 5 ? (int)Buttons.Use : 0 });
            Assert.GreaterOrEqual(e.Blocks, 1, "正面は防ぐ");
            Assert.AreEqual(hp0, e.Brain.Hp, "体力は減らない");
            Assert.IsFalse(e.ShieldBroken);
            knead.Equip(new ToolInstance("hammer", 2, 9));
            for (int i = 0; i < 60 && !e.ShieldBroken; i++) Step(new InputFrame { buttons = i % 30 == 5 ? (int)Buttons.Use : 0 });
            Assert.IsTrue(e.ShieldBroken, "大のハンマーで盾が割れる");
            Assert.Less(e.Brain.Hp, hp0, "割れた一撃は効く");
            SceneManager.UnloadSceneAsync(scene);
            yield return null;
        }

        [UnityTest] // どろなげ：離れた所から泥の玉を投げ、当たるとハートが減る。近づくと下がって距離をとる
        public IEnumerator Doronage_ThrowsMud_AndKeepsAway()
        {
            Make();
            var e = Enemy.Spawn(root, new Vector3(0, 0.05f, 2f), "doronage");
            yield return null;
            var hp = player.GetComponent<PlayerHealth>();
            for (int i = 0; i < 300 && e.MudThrown < 1; i++) Step(new InputFrame());
            for (int i = 0; i < 80; i++) Step(new InputFrame());
            Assert.GreaterOrEqual(e.MudThrown, 1, "泥の玉を投げた");
            Assert.Less(hp.Logic.Hearts, 3, "立ったままだと当たる");
            // 近づく
            float minDist = 99f, endDist = 0;
            for (int i = 0; i < 250; i++)
            {
                var d = e.transform.position - player.transform.position; d.y = 0;
                var f = new InputFrame();
                if (d.magnitude > 4f) { var n = d.normalized; f.moveX = n.x; f.moveY = n.z; }
                Step(f);
                minDist = Mathf.Min(minDist, d.magnitude);
                endDist = d.magnitude;
            }
            for (int i = 0; i < 100; i++) Step(new InputFrame());
            var dd = e.transform.position - player.transform.position; dd.y = 0;
            Debug.Log($"[Doronage] thrown {e.MudThrown} hearts {hp.Logic.Hearts} min {minDist:F1} end {dd.magnitude:F1}");
            Assert.Greater(dd.magnitude, EnemyKinds.RetreatRange - 1f, "下がって距離をとる");
            SceneManager.UnloadSceneAsync(scene);
            yield return null;
        }

        [UnityTest] // いろすい：飛んでいる（ハンマーは届かない）。真上で吸われると粘土が 20 減る。ボールなら落とせる
        public IEnumerator Irosui_Flies_Drains_BallKills()
        {
            Make();
            var e = Enemy.Spawn(root, new Vector3(0, 0.05f, -7f), "irosui");
            yield return null;
            var clay = player.GetComponent<PlayerClay>();
            clay.Gauge.Add(100);
            var knead = player.GetComponent<PlayerKnead>();
            knead.Equip(new ToolInstance("hammer", 2, 9));
            int hp0 = e.Brain.Hp;
            float minY = 99f;
            for (int i = 0; i < 400 && e.Drains < 1; i++)
            {
                Step(new InputFrame { buttons = i % 30 == 5 ? (int)Buttons.Use : 0 });
                if (i > 50) minY = Mathf.Min(minY, e.transform.position.y);
            }
            Assert.Greater(minY, EnemyKinds.FlyHeight - 0.6f, "空にいる");
            Assert.AreEqual(hp0, e.Brain.Hp, "ハンマーは届かない");
            Assert.AreEqual(1, e.Drains);
            Assert.AreEqual(80, clay.Gauge.Amount, "粘土が 20 減った");
            Assert.IsNotNull(Object.FindObjectOfType<GreySpot>(), "足もとが灰色に");
            // ボールで落とす（ボールの小はダメージ 1、体力 2）
            for (int k = 0; k < 6 && e != null && e.Alive; k++)
            {
                // 真下からは投げにくいので、少し離れてから
                for (int i = 0; i < 60; i++)
                {
                    var d = player.transform.position - e.transform.position; d.y = 0;
                    var f = new InputFrame();
                    if (d.magnitude < 4.5f) { var n = d.sqrMagnitude > 0.01f ? d.normalized : Vector3.back; f.moveX = n.x; f.moveY = n.z; }
                    Step(f);
                    if (d.magnitude >= 4.5f) break;
                }
                knead.Equip(new ToolInstance("ball", 0, 1));
                var to = e.transform.position - player.transform.position;
                float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                for (int i = 0; i < 60; i++) Step(new InputFrame { camYaw = yaw, buttons = i == 2 ? (int)Buttons.Use : 0 });
            }
            Assert.IsTrue(e == null || !e.Alive, "ボールで落とせる");
            SceneManager.UnloadSceneAsync(scene);
            yield return null;
        }
    }
}
