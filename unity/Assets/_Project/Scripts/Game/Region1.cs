using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Nendo.Game
{
    /// <summary>
    /// 地方1：村のまわり（T-107、設計 7.1、島の平面図）。90×90m、村の南。
    /// 島の向き：+z が南、+x が西（村の出発点が北、門が南）。平面図の 1px = 0.25m。
    /// 北の入口 → 粘土の泉1 → 川（橋を渡る。川に落ちると泉で復活）→ 粘土の泉2・はしごの型 → 滝の池（裏に隠れた型「ばね」）
    /// → 崖（3m。はしごで登る：T-108）→ 高台の色の泉（番人でか兵：T-110）と粘土の泉3。
    /// </summary>
    public static class Region1
    {
        public const float CenterZ = 79f;          // 村の中心から南へ 79m（平面図）
        public const float Half = 45f;
        /// <summary>読み込みの範囲（T-111）。北は村の門からの道（地方の中心から 49m）まで。</summary>
        public static readonly Nendo.Core.RegionRules.Area Area = new Nendo.Core.RegionRules.Area("1", -Half, Half, CenterZ - 49f, CenterZ + Half);
        public const float WallHalf = 43f;          // 歩ける範囲
        public const float Base = 0.8f;             // 村の高台と同じ高さから始まる
        public const float CliffLZ = 14f;           // 崖の位置（地方の中心からの南北）
        public const float CliffHeight = 3f;        // はしご（中 3m）で登る
        public const float RiverSurface = Base - 0.9f;
        public static readonly Vector2 NotchX = new Vector2(25.5f, 29f);   // 滝の裏のくぼみ（東西）
        public const float NotchDepth = 17.5f;
        public static readonly Vector2 Pool = new Vector2(27.25f, 10.5f);
        public const float BridgeLX = -8f;

        // 平面図から読んだ場所（地方の中心からの x, 南北 lz）
        public static readonly Vector2[] Springs = { new Vector2(20f, -15.5f), new Vector2(-22f, 8f), new Vector2(6f, 34.5f) };
        public static readonly Vector2 Fountain = new Vector2(0f, 22.5f);
        public static readonly Vector2 SpringMold = new Vector2(27.25f, 16.2f);   // 平面図の ★ ばね（滝の裏）
        public static readonly Vector2 LadderMold = new Vector2(-12f, 9f);
        public static readonly Vector2[] Drops =
        {
            new Vector2(8f, -28f),             // 1 入口の草むら
            new Vector2(BridgeLX, 0f),         // 2 橋の上（川の真ん中。下で直す）
            new Vector2(-32f, -14f),           // 3 石の台の上（ジャンプ）
            new Vector2(27.25f, 14.9f),        // 4 滝の裏
            new Vector2(-25f, 30f),            // 5 高台の上
        };
        public static readonly Vector2[] EnemySpots = { new Vector2(-16f, 4f), new Vector2(-6f, 11f), new Vector2(10f, 6f) };
        /// <summary>どろっこの群れ（4体）：入口の西の草原。石の台（しずく3）へ向かう道のそば。</summary>
        public static readonly Vector2 SwarmSpot = new Vector2(-20f, -17f);
        public const int SwarmCount = 4;
        /// <summary>泉の番人でか兵：高台の色の泉の南（奥）。北を向いて、崖を登ってくる主人公を待つ。</summary>
        public static readonly Vector2 BossSpot = new Vector2(0f, 31f);
        /// <summary>村人（橋のたもとの西、柵のそと）。</summary>
        public static readonly Vector2 RiverVillager = new Vector2(BridgeLX - 6f, -14f);

        public class Layout
        {
            public readonly List<ClaySpring> Springs = new List<ClaySpring>();
            public readonly List<Pickup> Drops = new List<Pickup>();
            public Pickup Ladder, Spring;
            public ColorFountain Fountain;
            public BossDekahei Boss;
            public readonly List<Enemy> Enemies = new List<Enemy>();
            public readonly List<Villager> Villagers = new List<Villager>();
            public GameObject Terrain;
            public GrassField Grass;
            public int PropTriangles;
        }

        public static float RiverLZ(float x) => -4f + 3f * Mathf.Sin(x * 0.08f);
        public static Vector3 World(Vector2 l) => new Vector3(l.x, Height(l.x, l.y + CenterZ), l.y + CenterZ);

        static float SmoothStep01(float a, float b, float v) { float k = Mathf.Clamp01((v - a) / (b - a)); return k * k * (3 - 2 * k); }

        public static bool OnPlateau(float lx, float lz) =>
            lz >= CliffLZ + 0.25f && !(lx > NotchX.x && lx < NotchX.y && lz < NotchDepth);

        /// <summary>地面の高さ（世界の座標）。</summary>
        public static float Height(float x, float z)
        {
            float lx = x, lz = z - CenterZ;
            float h = Base + 0.3f * (Mathf.PerlinNoise(lx * 0.05f + 3f, lz * 0.05f + 9f) - 0.5f);
            // 歩ける範囲の外の丘
            float side = Mathf.Max(0, Mathf.Abs(lx) - WallHalf), back = Mathf.Max(0, lz - WallHalf);
            h += (side * side + back * back) * 0.15f;
            // 村から続く入口の細い道（lz < -45）
            if (lz < -Half) { float w = Mathf.Max(0, Mathf.Abs(lx) - 4f); h += w * w * 0.15f; }
            // 川
            float d = Mathf.Abs(lz - RiverLZ(lx));
            if (d < 4.5f) h = Mathf.Lerp(h, Base - 2.2f, SmoothStep01(4.5f, 2.5f, d));
            // 滝の池（浅い）
            float dp = Vector2.Distance(new Vector2(lx, lz), Pool);
            if (dp < 4f) h = Mathf.Lerp(h, Base - 0.5f, SmoothStep01(4f, 2.5f, dp));
            if (OnPlateau(lx, lz)) h += CliffHeight;
            return h;
        }

        /// <summary>川の深い所に沈んだか。</summary>
        public static bool IsDeepWater(Vector3 p)
        {
            float lz = p.z - CenterZ;
            if (lz < -Half || lz > CliffLZ) return false;
            return Mathf.Abs(lz - RiverLZ(p.x)) < 3.5f && p.y < RiverSurface - 0.2f;
        }

        public static Layout Build(Transform root, ArtSet art, bool enemies = true)
        {
            var L = new Layout();
            var it = BuildSteps(root, art, enemies, L);
            while (it.MoveNext()) { }
            return L;
        }

        /// <summary>
        /// 少しずつ作る（T-111）。1回進めるごとに、地形・壁・川・橋・崖…と1つずつ作る。
        /// RegionStreamer がシミュレーションの1ステップに1つずつ進めるので、境目で止まらない（同じ入力なら同じ順番）。
        /// </summary>
        public static IEnumerator BuildSteps(Transform root, ArtSet art, bool enemies, Layout L)
        {
            L.Terrain = TerrainPatch.Build(root, new Vector2(-Half, CenterZ - 49f), new Vector2(Half, CenterZ + Half), 0.75f, Height,
                art != null ? art.terrain : Greybox.Grey(0.55f));
            L.Terrain.name = "Terrain_R1";
            Material stone = art?.stone, wood = art?.wood, glow = art?.glow, water = art?.water;

            yield return null;
            // 歩ける範囲の見えない壁（北は入口の道だけ開ける）
            Wall(root, "R1_W", new Vector3(WallHalf + 0.5f, 3f, CenterZ), new Vector3(1, 10, 2 * Half));
            Wall(root, "R1_E", new Vector3(-WallHalf - 0.5f, 3f, CenterZ), new Vector3(1, 10, 2 * Half));
            Wall(root, "R1_S", new Vector3(0, 6f, CenterZ + WallHalf + 0.5f), new Vector3(2 * Half, 14, 1));
            Wall(root, "R1_N_W", new Vector3(23.5f, 3f, CenterZ - Half), new Vector3(39f, 10, 1));
            Wall(root, "R1_N_E", new Vector3(-23.5f, 3f, CenterZ - Half), new Vector3(39f, 10, 1));
            Wall(root, "R1_Path_W", new Vector3(4.5f, 3f, CenterZ - Half - 2.5f), new Vector3(1, 10, 6));
            Wall(root, "R1_Path_E", new Vector3(-4.5f, 3f, CenterZ - Half - 2.5f), new Vector3(1, 10, 6));

            yield return null;
            // 川の水（地面より下の所だけ見える平らな水）と、深い水の決まり
            Plane(root, "River", new Vector3(0, RiverSurface, CenterZ - 4f), new Vector3(2 * Half, 1, 16f), water);
            Plane(root, "Pool", new Vector3(Pool.x, Base - 0.2f, Pool.y + CenterZ), new Vector3(9f, 1, 9f), water);
            var hz = new GameObject("RiverHazard").AddComponent<WaterHazard>();
            hz.transform.SetParent(root, false);
            hz.IsDeepWater = IsDeepWater;

            yield return null;
            // 橋（木の板と手すり）
            float rz = RiverLZ(BridgeLX) + CenterZ;
            // 当たりは今までどおりの箱3つ（床の上面 Base+0.1、手すり ±1.3m）。モデルがあれば、箱は見せずにモデルを置く
            var bridgeBoxes = new[]
            {
                Box(root, "Bridge", new Vector3(BridgeLX, Base - 0.05f, rz), new Vector3(2.6f, 0.3f, 13f), wood, true),
                Box(root, "BridgeRailW", new Vector3(BridgeLX + 1.3f, Base + 0.45f, rz), new Vector3(0.15f, 0.7f, 12f), wood, true),
                Box(root, "BridgeRailE", new Vector3(BridgeLX - 1.3f, Base + 0.45f, rz), new Vector3(0.15f, 0.7f, 12f), wood, true),
            };
            var bridgeModel = art?.Model("Bridge");
            if (bridgeModel != null)
            {
                foreach (var b in bridgeBoxes) b.GetComponent<Renderer>().enabled = false;
                var look = Object.Instantiate(bridgeModel, root, false);
                look.name = "BridgeLook";
                look.transform.position = new Vector3(BridgeLX, Base, rz);   // 原点は、橋のまん中の両岸の地面の高さ
                foreach (var col in look.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(col);
                foreach (var mf in look.GetComponentsInChildren<MeshFilter>())
                    for (int i = 0; i < mf.sharedMesh.subMeshCount; i++) L.PropTriangles += (int)mf.sharedMesh.GetIndexCount(i) / 3;
            }

            yield return null;
            // 崖（3m の石垣。滝の裏のくぼみだけ開いている）
            float cz = CliffLZ + CenterZ, top = Base + CliffHeight;
            float wW = WallHalf - NotchX.y, wE = NotchX.x + WallHalf;
            var cliffW = Box(root, "CliffW", new Vector3(NotchX.y + wW * 0.5f, top * 0.5f - 0.4f, cz), new Vector3(wW, top + 0.8f, 1f), stone, true);
            var cliffE = Box(root, "CliffE", new Vector3(NotchX.x - wE * 0.5f, top * 0.5f - 0.4f, cz), new Vector3(wE, top + 0.8f, 1f), stone, true);
            // 見た目：石垣の部品（幅 4m）を並べる。当たりは上の箱のまま（前の面 cz-0.5、上の面 Base+3）
            if (CliffWall(L, root, art, NotchX.y, WallHalf + 2f, cz - 0.5f) | CliffWall(L, root, art, -WallHalf - 2f, NotchX.x, cz - 0.5f))
            {
                cliffW.GetComponent<Renderer>().enabled = false;
                cliffE.GetComponent<Renderer>().enabled = false;
            }
            float nd = NotchDepth - CliffLZ;
            var notch = new[]
            {
                Box(root, "NotchW", new Vector3(NotchX.y + 0.5f, top * 0.5f - 0.4f, cz + nd * 0.5f), new Vector3(1f, top + 0.8f, nd + 1f), stone, true),
                Box(root, "NotchE", new Vector3(NotchX.x - 0.5f, top * 0.5f - 0.4f, cz + nd * 0.5f), new Vector3(1f, top + 0.8f, nd + 1f), stone, true),
                Box(root, "NotchBack", new Vector3((NotchX.x + NotchX.y) * 0.5f, top * 0.5f - 0.4f, NotchDepth + CenterZ + 0.5f), new Vector3(NotchX.y - NotchX.x + 2f, top + 0.8f, 1f), stone, true),
            };
            // くぼみの3つの壁も石垣の部品で（前の面を、くぼみの内側へ向ける）
            float nzc = CenterZ + (CliffLZ - 0.5f + NotchDepth) * 0.5f, nlen = NotchDepth - (CliffLZ - 0.5f);
            if (art?.Place("Cliff_A", root, new Vector3(NotchX.y, Base, nzc), -90f, new Vector3(nlen / 4f, 1, 1)) != null)
            {
                art.Place("Cliff_A", root, new Vector3(NotchX.x, Base, nzc), 90f, new Vector3(nlen / 4f, 1, 1));
                art.Place("Cliff_A", root, new Vector3((NotchX.x + NotchX.y) * 0.5f, Base, NotchDepth + CenterZ), 180f, new Vector3((NotchX.y - NotchX.x) / 4f, 1, 1));
                foreach (var b in notch) b.GetComponent<Renderer>().enabled = false;
            }
            yield return null;
            // 滝：くぼみの入口を水の幕がおおう（当たりはない。通り抜けられる）
            var fall = Plane(root, "Waterfall", new Vector3((NotchX.x + NotchX.y) * 0.5f, Base + CliffHeight * 0.5f + 0.2f, cz - 0.6f), new Vector3(NotchX.y - NotchX.x + 0.6f, 1, CliffHeight + 0.8f), water);
            fall.transform.rotation = Quaternion.Euler(-90, 0, 0);
            // 滝のモデル（縁の石、張り出して落ちる水、滝つぼの岩、空中に止まったしずく）。あれば平らな水の幕と入れかえる
            var fallLook = art?.Place("Waterfall", root, new Vector3((NotchX.x + NotchX.y) * 0.5f, Base, cz - 0.5f), 180f);
            if (fallLook != null) { fall.GetComponent<Renderer>().enabled = false; L.PropTriangles += ArtSet.Triangles(fallLook); }

            yield return null;
            // 粘土の泉3つ（そばに粘土だまり：R-CLAY-08）
            for (int i = 0; i < Springs.Length; i++)
            {
                var s = ClaySpring.Spawn(root, World(Springs[i]), art);
                s.Id = $"r1.spring{i + 1}";
                L.Springs.Add(s);
                ClayPuddle.Spawn(root, World(Springs[i] + new Vector2(2.5f, 1.5f)) + Vector3.up * 0.02f, null);
            }

            yield return null;
            // 色の泉（高台、番人は T-110）
            L.Fountain = ColorFountain.Spawn(root, World(Fountain), "green", stone, glow, art);
            ClayPuddle.Spawn(root, World(Fountain + new Vector2(-4f, 2f)) + Vector3.up * 0.02f, null);

            // 型：はしご（川の南）、隠れた型：ばね（滝の裏）
            L.Ladder = Pickup.Spawn(root, World(LadderMold) + Vector3.up * 1.2f, Pickup.Kind.Mold, "ladder", wood, glow);
            L.Spring = Pickup.Spawn(root, World(SpringMold) + Vector3.up * 1.2f, Pickup.Kind.Mold, "spring", wood, glow);
            // 続きから遊ぶとき（T-114）：前に取った型と、取り戻した泉
            var progress = GameState.Instance != null ? GameState.Instance.Progress : null;
            if (progress != null)
            {
                if (progress.HasMold("ladder")) L.Ladder.SetTaken();
                if (progress.HasMold("spring")) L.Spring.SetTaken();
                if (progress.HasFountain("green")) L.Fountain.SetRestored();
            }

            yield return null;
            // 色のしずく5つ
            for (int i = 0; i < Drops.Length; i++)
            {
                var p = World(Drops[i]) + Vector3.up * 0.9f;
                if (i == 1) p = new Vector3(BridgeLX, Base + 1.0f, rz);
                if (i == 2)
                {
                    var ped = Box(root, "DropPedestal", World(Drops[i]) + Vector3.up * 0.3f, new Vector3(2f, 1.0f, 2f), stone, true);
                    if (art?.Place("StonePedestal", root, World(Drops[i])) != null) ped.GetComponent<Renderer>().enabled = false;
                    p = World(Drops[i]) + Vector3.up * 1.7f;    // 台（0.8m。ジャンプで上る）の上
                }
                var drop = Pickup.Spawn(root, p, Pickup.Kind.Drop, $"r1.drop{i + 1}", null, glow);
                if (progress != null && progress.HasDrop(drop.Id)) drop.SetTaken();
                L.Drops.Add(drop);
            }

            if (enemies)
            {
                foreach (var e in EnemySpots) L.Enemies.Add(Enemy.Spawn(root, World(e) + Vector3.up * 0.05f, "nigori"));
                L.Enemies.AddRange(Enemy.SpawnSwarm(root, World(SwarmSpot) + Vector3.up * 0.05f, SwarmCount));
                if (progress == null || !progress.HasFountain("green"))   // 泉を取り戻したあとは、番人はもういない
                    L.Boss = BossDekahei.Spawn(root, World(BossSpot), L.Fountain);   // 倒すまで色の泉は開かない
            }

            yield return null;
            // にぎやかさ：木・岩・柵・木箱（歩く道からはずす）
            Prop(L, root, art, "Tree_Cards", new Vector2(-30f, -32f), 0, 1.1f);
            Prop(L, root, art, "Tree_Cards_B", new Vector2(30f, -30f), 50, 1.2f);
            Prop(L, root, art, "Tree_Cards", new Vector2(35f, -8f), 120);
            Prop(L, root, art, "Tree_Cards_B", new Vector2(-36f, 6f), 200, 1.1f);
            Prop(L, root, art, "Tree_Cards", new Vector2(-14f, 30f), 30, 1.2f);
            Prop(L, root, art, "Tree_Cards_B", new Vector2(20f, 36f), 90);
            yield return null;
            Prop(L, root, art, "Tree_Cards", new Vector2(36f, 28f), 300, 0.9f);
            Prop(L, root, art, "Tree_Cards", new Vector2(-22f, -30f), 160, 1.0f);
            Prop(L, root, art, "Tree_Cards_B", new Vector2(16f, -36f), 250, 0.9f);
            Prop(L, root, art, "Tree_Cards", new Vector2(38f, -22f), 10, 1.15f);
            Prop(L, root, art, "Tree_Cards_B", new Vector2(-38f, -36f), 80, 1.0f);
            yield return null;
            Prop(L, root, art, "Tree_Cards", new Vector2(-30f, 10f), 140, 0.95f);
            Prop(L, root, art, "Tree_Cards_B", new Vector2(18f, 9f), 220, 1.1f);
            Prop(L, root, art, "Tree_Cards", new Vector2(-34f, 38f), 60, 1.2f);
            Prop(L, root, art, "Tree_Cards_B", new Vector2(30f, 40f), 330, 1.0f);
            yield return null;
            Prop(L, root, art, "Rock", new Vector2(-20f, 13f), 0, 0.9f);
            Prop(L, root, art, "Rock", new Vector2(12f, 12.8f), 70, 1.1f);
            Prop(L, root, art, "Rock", new Vector2(32f, 12f), 140, 0.8f);
            Prop(L, root, art, "Rock", new Vector2(-38f, -20f), 20, 1.2f);
            Prop(L, root, art, "Fence", new Vector2(BridgeLX + 3.5f, -11.5f), 0);
            Prop(L, root, art, "Fence", new Vector2(BridgeLX - 3.5f, -11.5f), 0);
            Prop(L, root, art, "Crate", new Vector2(BridgeLX + 3f, -14f), 20);
            Prop(L, root, art, "Barrel", new Vector2(BridgeLX + 4f, -13f));
            // 村人（T-113）：橋のたもとの西。川の渡り方と、でか兵の倒し方を教える
            L.Villagers.Add(Villager.Spawn(root, World(RiverVillager), 160f, "river", "NPC_Villager_C", art));

            yield return null;
            if (art != null && art.grass != null)
                L.Grass = new GrassField(art.grass, new Vector2(-WallHalf, CenterZ - 47f), new Vector2(WallHalf, CenterZ + WallHalf), 3.5f, Height,
                    (x, z) =>
                    {
                        float lz = z - CenterZ;
                        if (Mathf.Abs(lz - RiverLZ(x)) < 4.8f) return false;
                        if (Vector2.Distance(new Vector2(x, lz), Pool) < 4.5f) return false;
                        return Mathf.Abs(lz - CliffLZ) > 1f;
                    }, 79);
            yield return null;
            NavBake.Bake(root);   // 敵が歩ける所（T-120）。いちばん最後に、地方の当たりから焼く
            yield break;
        }

        /// <summary>崖の石垣の部品を x0〜x1 に並べる（幅をそろえて、少しだけ伸び縮みさせる）。A と B を混ぜる。</summary>
        static bool CliffWall(Layout L, Transform root, ArtSet art, float x0, float x1, float frontZ)
        {
            var a = art?.Model("Cliff_A");
            var b = art?.Model("Cliff_B");
            if (a == null || b == null) return false;
            int n = Mathf.Max(1, Mathf.RoundToInt((x1 - x0) / 4f));
            float w = (x1 - x0) / n;
            for (int i = 0; i < n; i++)
            {
                var prefab = (i * 7 + Mathf.RoundToInt(x0)) % 5 == 2 ? b : a;   // 5つに1つくらい B（丸い石）
                var go = Object.Instantiate(prefab, root, false);
                go.name = "CliffWall";
                go.transform.position = new Vector3(x0 + w * (i + 0.5f), Base, frontZ);
                go.transform.rotation = Quaternion.Euler(0, 180f, 0);   // 書き出したモデルの前の面は +z を向くので、北（-z）へ向ける
                go.transform.localScale = new Vector3(w / 4f, 1f, 1f);
                foreach (var col in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(col);
                foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                    for (int k = 0; k < mf.sharedMesh.subMeshCount; k++) L.PropTriangles += (int)mf.sharedMesh.GetIndexCount(k) / 3;
            }
            return true;
        }

        static void Wall(Transform root, string name, Vector3 pos, Vector3 size)
        {
            var g = new GameObject(name);
            g.transform.SetParent(root, false);
            g.transform.position = pos;
            g.AddComponent<BoxCollider>().size = size;
        }

        static GameObject Box(Transform root, string name, Vector3 pos, Vector3 size, Material mat, bool solid)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = name;
            g.transform.SetParent(root, false);
            g.transform.position = pos;
            g.transform.localScale = size;
            if (!solid) Object.Destroy(g.GetComponent<Collider>());
            if (mat != null) g.GetComponent<Renderer>().sharedMaterial = mat;
            return g;
        }

        static GameObject Plane(Transform root, string name, Vector3 pos, Vector3 size, Material mat)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Plane);
            g.name = name;
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(root, false);
            g.transform.position = pos;
            g.transform.localScale = new Vector3(size.x / 10f, 1, size.z / 10f);
            if (mat != null) g.GetComponent<Renderer>().sharedMaterial = mat;
            return g;
        }

        static void Prop(Layout L, Transform root, ArtSet art, string model, Vector2 at, float rot = 0, float s = 1)
        {
            var prefab = art?.Model(model);
            if (prefab == null) return;
            var go = Object.Instantiate(prefab, root, false);
            go.name = model;
            go.transform.position = World(at) - Vector3.up * 0.05f;
            go.transform.rotation = Quaternion.Euler(0, rot, 0);
            go.transform.localScale = Vector3.one * s;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                for (int i = 0; i < mf.sharedMesh.subMeshCount; i++) L.PropTriangles += (int)mf.sharedMesh.GetIndexCount(i) / 3;
            Village.AddSolid(go, model.StartsWith("Tree"));
        }
    }
}
