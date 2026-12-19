using System.Collections.Generic;
using Nendo.Core;
using UnityEngine;

namespace Nendo.Game
{
    /// <summary>
    /// 村人（T-113、R-WORLD-04）。近づくと頭の上に吹き出し（UI は Nendo.UI.SpeechBubbles）。
    /// 何を話すかはゲームの進み具合で変わる（TalkRules）。会話は見た目だけで、シミュレーションの結果は変えない。
    /// 体の当たりは動かない円柱（主人公が通り抜けない）。見た目は、息をするように少し弾み、話している間は主人公の方を向く。
    /// </summary>
    public class Villager : MonoBehaviour
    {
        public static readonly List<Villager> All = new List<Villager>();

        public string Id;
        public Transform Player;
        public VillageTutorial Tutorial;
        public float HeadHeight = 1.35f;
        public TalkLogic Logic { get; } = new TalkLogic();
        public string Topic { get; private set; }
        public string NameText => TalkRules.Villagers.TryGetValue(Id, out var v) ? Tune.T(v.nameKey) : "";
        public string PageText => Logic.Showing && Logic.Page < pages.Count ? TalkRules.Display(pages[Logic.Page]) : null;
        public bool HasMore => Logic.Showing && Logic.Page + 1 < pages.Count;
        public int PageCount => pages.Count;
        public Vector3 HeadPosition => transform.position + Vector3.up * HeadHeight;

        readonly List<string> pages = new List<string>();
        readonly List<float> seconds = new List<float>();
        TextTable.Lang lang;
        Transform model;
        float baseYaw, yaw, bob, hop;

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); Logic.Reset(); }

        void Update() => Tick(Time.deltaTime);

        /// <summary>1コマぶん進める（テストからも呼ぶ）。</summary>
        public void Tick(float dt)
        {
            if (Player == null) { var p = FindObjectOfType<PlayerMotor>(); if (p != null) Player = p.transform; }
            if (Tutorial == null) Tutorial = FindObjectOfType<VillageTutorial>();
            var step = Tutorial != null ? Tutorial.Logic.Step : TutorialStep.Done;
            var ctx = new TalkContext(GameState.Instance != null ? GameState.Instance.Progress : null, step);
            string topic = TalkRules.TopicFor(Id, ctx);
            // 話題が変わったら（読んでいる途中でなければ）ページを読み直す。言語が変わったときも
            if ((topic != Topic || lang != Tune.Text.Current) && !Logic.Showing)
            {
                Topic = topic;
                lang = Tune.Text.Current;
                pages.Clear();
                seconds.Clear();
                if (topic != null)
                    foreach (var s in TalkRules.Pages(Tune.Text, Id, topic, lang)) { pages.Add(s); seconds.Add(TalkRules.PageSeconds(s, lang)); }
                Logic.Reset();
            }
            float dist = float.MaxValue;
            if (Player != null)
            {
                var d = Player.position - transform.position;
                d.y = 0;
                dist = d.magnitude;
            }
            Logic.Tick(dist, dt, seconds);
            Animate(dt, dist);
        }

        void Animate(float dt, float dist)
        {
            if (model == null) return;
            // 話しかけられる距離では、主人公の方を向く。離れたら元の向きへ
            float want = baseYaw;
            if (Player != null && dist < TalkRules.LeaveRadius)
            {
                var d = Player.position - transform.position;
                want = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            }
            yaw = Mathf.MoveTowardsAngle(yaw, want, 240f * dt);
            if (Logic.JustOpened) hop = 1f;
            hop = Mathf.Max(0, hop - dt * 3.5f);
            bob += dt * (Logic.Showing ? 5f : 2.2f);
            float s = Mathf.Sin(bob) * (Logic.Showing ? 0.035f : 0.02f) + Mathf.Sin(hop * Mathf.PI) * 0.08f;
            model.localRotation = Quaternion.Euler(0, yaw - transform.eulerAngles.y, 0);
            model.localScale = new Vector3(1f - s * 0.5f, 1f + s, 1f - s * 0.5f) * modelScale;
        }

        float modelScale = 1f;

        /// <summary>村人を置く。modelName は ArtSet のモデル（NPC_Villager など）。yaw は最初に向く方角（度、+z が 0）。</summary>
        public static Villager Spawn(Transform parent, Vector3 pos, float yaw, string id, string modelName, ArtSet art, float scale = 1f)
        {
            var go = new GameObject("Villager_" + id);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var col = go.AddComponent<CapsuleCollider>();
            col.radius = 0.38f * scale;
            col.height = 1.3f * scale;
            col.center = new Vector3(0, 0.65f * scale, 0);
            var v = go.AddComponent<Villager>();
            v.Id = id;
            v.baseYaw = v.yaw = yaw;
            v.modelScale = scale;
            var prefab = art != null ? (art.Model(modelName) ?? art.Model("NPC_Villager")) : null;   // 見た目の種類がまだなければ、ふつうの村人
            GameObject m;
            if (prefab != null)
            {
                m = Object.Instantiate(prefab, go.transform, false);
                foreach (var c in m.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
                v.HeadHeight = (ArtBounds(m) + 0.15f) * scale;
            }
            else
            {
                m = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                Object.DestroyImmediate(m.GetComponent<Collider>());
                m.transform.SetParent(go.transform, false);
                m.transform.localPosition = Vector3.up * 0.65f;
                m.transform.localScale = new Vector3(0.7f, 0.65f, 0.7f);
                m.GetComponent<Renderer>().sharedMaterial = Greybox.Grey(0.7f);
                var holder = new GameObject("Model").transform;
                holder.SetParent(go.transform, false);
                m.transform.SetParent(holder, true);
                m = holder.gameObject;
                v.HeadHeight = 1.45f * scale;
            }
            m.name = "Model";
            v.model = m.transform;
            v.model.localRotation = Quaternion.Euler(0, yaw, 0);
            v.model.localScale = Vector3.one * scale;
            return v;
        }

        static float ArtBounds(GameObject m)
        {
            float top = 1.2f;
            bool any = false;
            foreach (var r in m.GetComponentsInChildren<Renderer>())
            {
                float h = r.bounds.max.y - m.transform.position.y;
                top = any ? Mathf.Max(top, h) : h;
                any = true;
            }
            return top;
        }
    }
}
