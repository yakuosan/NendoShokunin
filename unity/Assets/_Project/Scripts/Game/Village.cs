using System.Collections.Generic;
using UnityEngine;

namespace Nendo.Game
{
    /// <summary>
    /// 地方0：村（練習の広場、T-106、設計 7.1, 7.2）。60×60m。
    /// 南の出発点から北の門まで、1本の道で練習の順番どおりに進む：
    /// 出発と粘土の泉 → 粘土だまりと親方（ハンマー）→ 壊す柵 → 的あて → 高台（ジャンプ）→ にごり兵 → 門。
    /// 置く物はすべて決まった場所（乱数は使わない）。
    /// </summary>
    public static class Village
    {
        public const float Half = 30f;          // 60×60m
        /// <summary>読み込みの範囲（T-111）。</summary>
        public static readonly Nendo.Core.RegionRules.Area Area = new Nendo.Core.RegionRules.Area("0", -Half, Half, -Half, Half);
        public const float PathHalf = 11f;      // 歩ける道の幅の半分
        public const float FenceZ = -12f;       // 壊す柵
        public const float TerraceZ = 6f;       // 高台の手前の石垣
        public const float TerraceHeight = 0.8f; // ジャンプ（1.1m）で上れ、歩いては上れない
        public const float ExitZ = 26f;         // 門を出たと数える所

        public static readonly Vector3 Start = new Vector3(0, 0, -24f);
        public static readonly Vector3 SpringPos = new Vector3(-4f, 0, -25f);
        public static readonly Vector3 MasterPos = new Vector3(-3.5f, 0, -17f);
        public static readonly Vector3[] PuddlePos = { new Vector3(3f, 0, -19f), new Vector3(-2f, 0, -5f) };
        public static readonly Vector3[] TargetPos = { new Vector3(-4f, 0, 0f), new Vector3(4.5f, 0, 2f) };
        public static readonly Vector3 EnemyPos = new Vector3(1f, 0, 16f);

        public class Layout
        {
            public Vector3 PlayerStart;
            public readonly List<ClayPuddle> Puddles = new List<ClayPuddle>();
            public readonly List<BreakableFence> Fences = new List<BreakableFence>();
            public readonly List<PracticeTarget> Targets = new List<PracticeTarget>();
            public Enemy PracticeEnemy;
            public Transform Master;
            public GameObject Terrain;
            public GrassField Grass;
            public int PropTriangles;
        }

        /// <summary>地面の高さ。少しのうねりと、北の高台。</summary>
        public static float Height(float x, float z)
        {
            float h = 0.12f * (Mathf.PerlinNoise(x * 0.11f + 7.3f, z * 0.11f + 1.7f) - 0.5f);
            // 道の外は、ゆるく盛り上がる（村を囲む丘）
            float side = Mathf.Max(0, Mathf.Abs(x) - (PathHalf + 4f));
            h += side * side * 0.03f;
            float back = Mathf.Max(0, -z - 28f);
            h += back * back * 0.2f;
            if (z >= TerraceZ + 0.25f) h += TerraceHeight;
            return h;
        }

        /// <summary>村を作る。player は粘土だまりがすくう相手（あとで入れてもよい）。</summary>
        public static Layout Build(Transform root, ArtSet art, PlayerClay player = null)
        {
            var L = new Layout { PlayerStart = At(Start) + Vector3.up * 0.05f };
            L.Terrain = TerrainPatch.Build(root, new Vector2(-Half, -Half), new Vector2(Half, Half), 0.5f, Height, art != null ? art.terrain : Greybox.Grey(0.55f));

            // 道の両側の見えない壁と、南の端（村の外へは出られない。北は門）
            Wall(root, "EdgeW", new Vector3(-PathHalf - 0.5f, 2f, 0), new Vector3(1, 6, 60));
            Wall(root, "EdgeE", new Vector3(PathHalf + 0.5f, 2f, 0), new Vector3(1, 6, 60));
            Wall(root, "EdgeS", new Vector3(0, 2f, -29.5f), new Vector3(24, 6, 1));
            // 南の門（+z）だけ開ける。門の先は地方1（村のまわり）へ続く
            Wall(root, "EdgeN_W", new Vector3(7f, 3f, 29.5f), new Vector3(10, 6, 1));
            Wall(root, "EdgeN_E", new Vector3(-7f, 3f, 29.5f), new Vector3(10, 6, 1));

            // 1. 出発と粘土の泉（復活の場所）
            ClaySpring.Spawn(root, At(SpringPos), art);

            // 2. 粘土だまりと親方（ハンマーをくれる。見た目は仮に主人公の型を大きくした物。村人は T-113）
            foreach (var p in PuddlePos) L.Puddles.Add(ClayPuddle.Spawn(root, At(p) + Vector3.up * 0.02f, player));
            var heroPrefab = Resources.Load<GameObject>("Hero/Hero_A");
            if (heroPrefab != null)
            {
                var m = Object.Instantiate(heroPrefab, root, false);
                m.name = "Master";
                m.transform.position = At(MasterPos);
                m.transform.rotation = Quaternion.Euler(0, 150, 0);
                m.transform.localScale = Vector3.one * 1.15f;
                L.Master = m.transform;
            }
            Well(root, art, new Vector3(6.5f, 0, -21f));

            // 3. 壊す柵：道をふさぐ（3m × 7）
            for (int i = -3; i <= 3; i++)
                L.Fences.Add(BreakableFence.Spawn(root, At(new Vector3(i * 3.1f, 0, FenceZ)), 0, art?.Model("Fence")));

            // 4. 的あて
            foreach (var p in TargetPos) L.Targets.Add(PracticeTarget.Spawn(root, At(p)));

            // 5. 高台の石垣（ジャンプで上る）
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "TerraceWall";
            wall.transform.SetParent(root, false);
            wall.transform.position = new Vector3(0, TerraceHeight * 0.5f - 0.1f, TerraceZ);
            wall.transform.localScale = new Vector3(PathHalf * 2 + 6f, TerraceHeight + 0.2f, 0.7f);
            wall.GetComponent<Renderer>().sharedMaterial = art != null && art.stone != null ? art.stone : Greybox.Grey(0.5f);

            // 6. 練習用の弱いにごり兵
            L.PracticeEnemy = Enemy.Spawn(root, At(EnemyPos) + Vector3.up * 0.05f, "practice");

            // 7. 北の門
            Prop(L, root, art, "Fence", new Vector3(-5.5f, 0, 27.5f), 0, 1);
            Prop(L, root, art, "Fence", new Vector3(5.5f, 0, 27.5f), 0, 1);
            Post(root, art, new Vector3(-2.2f, 0, 27.5f));
            Post(root, art, new Vector3(2.2f, 0, 27.5f));

            // 村のにぎやかさ（道の外の家・木・物）
            Prop(L, root, art, "House", new Vector3(-17f, 0, -20f), 80);
            Prop(L, root, art, "House", new Vector3(17.5f, 0, -14f), 260, 1.1f);
            Prop(L, root, art, "House", new Vector3(-17.5f, 0, -2f), 95, 0.95f);
            Prop(L, root, art, "House", new Vector3(17f, 0, 10f), 275);
            Prop(L, root, art, "House", new Vector3(-16.5f, 0, 18f), 85, 1.05f);
            Prop(L, root, art, "Tree_Cards", new Vector3(-13.5f, 0, -27f), 0, 1.1f);
            Prop(L, root, art, "Tree_Cards_B", new Vector3(14f, 0, -25f), 40);
            Prop(L, root, art, "Tree_Cards", new Vector3(13.5f, 0, -3f), 80);
            Prop(L, root, art, "Tree_Cards_B", new Vector3(-13.5f, 0, 9f), 200, 1.1f);
            Prop(L, root, art, "Tree_Cards", new Vector3(14f, 0, 22f), 120, 0.95f);
            Prop(L, root, art, "Tree_Cards_B", new Vector3(-9f, 0, 24f), 10, 0.9f);
            Prop(L, root, art, "Crate", new Vector3(8.5f, 0, -16f), 10);
            Prop(L, root, art, "Crate", new Vector3(9.2f, 0, -15.2f), 40);
            Prop(L, root, art, "Barrel", new Vector3(-8.8f, 0, -9.5f));
            Prop(L, root, art, "Barrel", new Vector3(-9.4f, 0, -8.6f));
            Prop(L, root, art, "Rock", new Vector3(9f, 0, 3f), 0, 0.7f);
            Prop(L, root, art, "Rock", new Vector3(-8.5f, 0, 13f), 90, 0.8f);
            Prop(L, root, art, "Crate", new Vector3(7.5f, 0, 19f), 25);

            if (art != null && art.grass != null)
                L.Grass = new GrassField(art.grass, new Vector2(-Half + 1, -Half + 1), new Vector2(Half - 1, Half - 1), 3.5f, Height,
                    (x, z) => Mathf.Abs(x) > 1.6f && Mathf.Abs(z - TerraceZ) > 0.8f, 61);
            return L;
        }

        static Vector3 At(Vector3 p) => new Vector3(p.x, Height(p.x, p.z), p.z);

        static void Wall(Transform root, string name, Vector3 pos, Vector3 size)
        {
            var g = new GameObject(name);
            g.transform.SetParent(root, false);
            g.transform.position = pos;
            g.AddComponent<BoxCollider>().size = size;
        }

        static GameObject Prop(Layout L, Transform root, ArtSet art, string model, Vector3 p, float rot = 0, float s = 1, bool solid = true)
        {
            var prefab = art?.Model(model);
            if (prefab == null) return null;
            var go = Object.Instantiate(prefab, root, false);
            go.name = model;
            go.transform.position = At(p) - Vector3.up * 0.05f;
            go.transform.rotation = Quaternion.Euler(0, rot, 0);
            go.transform.localScale = Vector3.one * s;
            // 三角形の数（読み取りできない形でも数えられる GetIndexCount を使う）
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                for (int i = 0; i < mf.sharedMesh.subMeshCount; i++) L.PropTriangles += (int)mf.sharedMesh.GetIndexCount(i) / 3;
            if (solid) AddSolid(go, model.StartsWith("Tree"));
            return go;
        }

        /// <summary>モデルに当たりの箱を付ける。木は幹だけ。ほかは見た目の箱（少し小さく）。</summary>
        public static void AddSolid(GameObject go, bool tree)
        {
            var b = new Bounds();
            bool any = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>()) { if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds); }
            if (!any) return;
            var box = go.AddComponent<BoxCollider>();
            var size = go.transform.InverseTransformVector(b.size);
            size = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z));
            if (tree) { box.size = new Vector3(0.6f, size.y, 0.6f); box.center = new Vector3(0, size.y * 0.5f, 0); }
            else { box.size = size * 0.9f; box.center = go.transform.InverseTransformPoint(b.center); }
        }

        static void Post(Transform root, ArtSet art, Vector3 p)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = "GatePost";
            g.transform.SetParent(root, false);
            g.transform.position = At(p) + Vector3.up * 1.2f;
            g.transform.localScale = new Vector3(0.4f, 2.4f, 0.4f);
            if (art != null && art.wood != null) g.GetComponent<Renderer>().sharedMaterial = art.wood;
        }

        /// <summary>井戸（石の輪と、木の柱と屋根）。</summary>
        static void Well(Transform root, ArtSet art, Vector3 p)
        {
            var w = new GameObject("Well").transform;
            w.SetParent(root, false);
            w.position = At(p);
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.transform.SetParent(w, false);
            ring.transform.localPosition = new Vector3(0, 0.45f, 0);
            ring.transform.localScale = new Vector3(1.6f, 0.45f, 1.6f);
            if (art != null && art.stone != null) ring.GetComponent<Renderer>().sharedMaterial = art.stone;
            var water = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(water.GetComponent<Collider>());
            water.transform.SetParent(w, false);
            water.transform.localPosition = new Vector3(0, 0.88f, 0);
            water.transform.localScale = new Vector3(1.3f, 0.02f, 1.3f);
            if (art != null && art.water != null) water.GetComponent<Renderer>().sharedMaterial = art.water;
            for (int i = -1; i <= 1; i += 2)
            {
                var post = GameObject.CreatePrimitive(PrimitiveType.Cube);
                post.transform.SetParent(w, false);
                post.transform.localPosition = new Vector3(i * 0.75f, 1.3f, 0);
                post.transform.localScale = new Vector3(0.14f, 1.7f, 0.14f);
                if (art != null && art.wood != null) post.GetComponent<Renderer>().sharedMaterial = art.wood;
            }
            var roof = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(roof.GetComponent<Collider>());
            roof.transform.SetParent(w, false);
            roof.transform.localPosition = new Vector3(0, 2.2f, 0);
            roof.transform.localRotation = Quaternion.Euler(0, 0, 0);
            roof.transform.localScale = new Vector3(2.0f, 0.12f, 1.4f);
            if (art != null && art.wood != null) roof.GetComponent<Renderer>().sharedMaterial = art.wood;
            // 本物のモデル（積んだ石の輪、柱と屋根、巻き上げ、大きすぎる桶）があれば、箱は当たりだけにする
            if (art?.Place("Well", w, w.position) != null)
                foreach (var r in w.GetComponentsInChildren<Renderer>())
                    if (r.transform.parent == w && r.gameObject.name != "Well") r.enabled = false;
        }
    }
}
