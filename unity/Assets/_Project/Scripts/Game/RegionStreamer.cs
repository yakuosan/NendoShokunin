using System.Collections;
using System.Collections.Generic;
using Nendo.Core;
using UnityEngine;

namespace Nendo.Game
{
    /// <summary>
    /// 地方の読み込み（T-111、R-TECH-05）。決まりは RegionRules。
    /// - まだ作っていない地方は、近づいたら作り始める。1ステップに1つずつ（地形、壁、川…）作るので、境目で止まらない。
    ///   主人公がその地方の中にいるとき（復活で飛んできたときなど）は、その場で全部作る。
    /// - 遠くなった地方は、しまう（SetActive(false)）。壊した柵・取ったしずく・倒した敵などは、しまっても残る。
    /// - 決めるのはシミュレーションの1ステップの中なので、同じ入力なら同じ順番で出し入れする。
    /// </summary>
    public class RegionStreamer : MonoBehaviour, ISimulated
    {
        public class Region
        {
            public RegionRules.Area Area;
            public Transform Root;
            public System.Func<Transform, IEnumerator> Build;   // null なら、はじめから作ってある
            public IEnumerator Building;
            public bool Built, Active;
            public int BuildSteps;                                // 作るのにかかったステップの数
            public System.Action OnBuilt;
        }

        public readonly List<Region> Regions = new List<Region>();
        public Transform Player;
        public int Loads { get; private set; }
        public int Unloads { get; private set; }

        public static RegionStreamer Create(Transform parent, Transform player)
        {
            var g = new GameObject("RegionStreamer");
            g.transform.SetParent(parent, false);
            var s = g.AddComponent<RegionStreamer>();
            s.Player = player;
            return s;
        }

        /// <summary>はじめから作ってある地方（出ている）。</summary>
        public Region AddBuilt(RegionRules.Area area, Transform root)
        {
            var r = new Region { Area = area, Root = root, Built = true, Active = true };
            Regions.Add(r);
            return r;
        }

        /// <summary>近づいたら作る地方。build は root の下に作る手順（1回進めるごとに少し作る）。</summary>
        public Region AddLazy(RegionRules.Area area, Transform parent, System.Func<Transform, IEnumerator> build, System.Action onBuilt = null)
        {
            var root = new GameObject("Region_" + area.id).transform;
            root.SetParent(parent, false);
            root.gameObject.SetActive(false);
            var r = new Region { Area = area, Root = root, Build = build, OnBuilt = onBuilt };
            Regions.Add(r);
            return r;
        }

        public Region Find(string id) => Regions.Find(r => r.Area.id == id);

        void OnEnable() => SimLoop.Instance?.Register(this);
        void Start() => SimLoop.Instance?.Register(this);
        void OnDisable() => SimLoop.Instance?.Unregister(this);

        public void SimStep(in InputFrame input, float dt) => Tick();

        /// <summary>1ステップぶん進める（テストからも呼ぶ）。</summary>
        public void Tick()
        {
            if (Player == null) return;
            var p = Player.position;
            foreach (var r in Regions)
            {
                float d = RegionRules.Distance(r.Area, p.x, p.z);
                if (!r.Built)
                {
                    if (r.Building == null)
                    {
                        if (!RegionRules.WantActive(false, d)) continue;
                        r.Root.gameObject.SetActive(true);
                        r.Building = r.Build(r.Root);
                    }
                    // 中にいるなら待たずに全部、そうでなければ1つずつ
                    bool rush = d <= 0f;
                    do { r.BuildSteps++; if (!r.Building.MoveNext()) { Finish(r); break; } } while (rush);
                    continue;
                }
                bool want = RegionRules.WantActive(r.Active, d);
                if (want == r.Active) continue;
                r.Active = want;
                r.Root.gameObject.SetActive(want);
                if (want) Loads++; else Unloads++;
            }
        }

        void Finish(Region r)
        {
            r.Built = true;
            r.Active = true;
            r.Building = null;
            Loads++;
            r.OnBuilt?.Invoke();
        }
    }
}
