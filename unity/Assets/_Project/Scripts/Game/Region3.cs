using System.Collections;
using System.Collections.Generic;
using Nendo.Core;
using UnityEngine;

namespace Nendo.Game
{
    /// <summary>
    /// 地方3「おもちゃの町」（T-202、設計 7.1）。村の東（−x）、平面図の (1112, 700) → 村の中心から東へ 88m・北へ 10m。90×90m。
    /// 座標は地方の中心からの lx（+ が西＝村の方）・lz（+ が南）。村からの道は西の端（lx = 45、lz = 7）から入る。
    /// 道順：入口（粘土の泉1・盾の型）→ おもちゃ箱の溝（幅 8m・深さ 4m。落ちたら復活）を、行き来する動く積み木に乗って渡る
    /// → 粘土の泉2 → 時計台（3m＋3m の2段。中のはしごで2回登る。上に隠れた型「ブーメラン」）→ 積み木の段 →
    /// 囲いの庭（黄の色の泉、番人：ブリキ将軍）・粘土の泉3。しずく5つ。
    /// </summary>
    public static class Region3
    {
        public const float CenterX = -88f, CenterZ = -10f;
        public const float Half = 45f;
        public const float WallHalf = 43f;
        public const float Base = 0.4f;
        public const float EntranceLZ = 7f;
        public const float RoadHalf = 3f;
        public static readonly RegionRules.Area Area = new RegionRules.Area("3", CenterX - Half, CenterX + Half, CenterZ - Half, CenterZ + Half);

        public const float TrenchX = 16f, TrenchHalf = 4f, TrenchDepth = 4f;   // おもちゃ箱の溝（南北に通る）
        public static readonly float[] BlockLanes = { 6f, -12f };              // 動く積み木の通る所（lz）
        public const float BlockReach = 5.2f;                                  // 溝のまん中から、積み木の止まる所まで
        public static readonly Vector2 Tower = new Vector2(-20f, -20f);        // 時計台（下 8×8m・上 4×4m、各 3m）
        public const float TowerLowHalf = 4f, TowerTopHalf = 2f, TowerStep = 3f;
        public static readonly Vector2 Stack = new Vector2(-32f, 10f);         // 積み木の段（0.7m・1.4m）
        public const float ArenaX0 = -30f, ArenaX1 = -6f, ArenaZ0 = 18f, ArenaZ1 = 40f, ArenaGateX = -18f, ArenaGateHalf = 2.2f;

        public static readonly Vector2[] Springs = { new Vector2(34f, 12f), new Vector2(0f, 2f), new Vector2(-6f, 12f) };
        public static readonly Vector2 Fountain = new Vector2(-18f, 36f);
        public static readonly Vector2 ShieldMold = new Vector2(28f, -2f);
        public static readonly Vector2 BoomerangMold = Tower;                  // 時計台のいちばん上
        public static readonly Vector2 BossSpot = new Vector2(-18f, 29f);
        public static readonly Vector2[] Drops =
        {
            new Vector2(30f, -14f),                     // 1 入口
            new Vector2(TrenchX, 6f),                   // 2 溝の上（積み木に乗って取る）
            Tower + new Vector2(3f, -3f),               // 3 時計台の下の段の屋根
            Stack + new Vector2(0f, 1.4f),              // 4 積み木の段の上
            new Vector2(-27f, 37f),                     // 5 囲いの庭のすみ
        };
        public static readonly Vector2[] EnemySpots = { new Vector2(4f, -14f), new Vector2(-6f, -32f), new Vector2(-36f, -4f) };
        /// <summary>置く敵の種類（設計 6.3、T-206）。EnemySpots と同じ並び。</summary>
        public static readonly string[] EnemyKindsAt = { "katabutsu", "nigori", "doronage" };
        public const string SwarmKind = "nigori";
        public static readonly Vector2 SwarmSpot = new Vector2(26f, -30f);
        public const int SwarmCount = 2;

        public class Layout
        {
            public readonly List<ClaySpring> Springs = new List<ClaySpring>();
            public readonly List<Pickup> Drops = new List<Pickup>();
            public readonly List<MovingBlock> Blocks = new List<MovingBlock>();
            public Pickup Shield, Boomerang;
            public ColorFountain Fountain;
            public BossBuriki Boss;
            public readonly List<Enemy> Enemies = new List<Enemy>();
            public GameObject Terrain;
            public int PropTriangles;
        }

        public static Vector3 World(Vector2 l) => new Vector3(CenterX + l.x, Height(CenterX + l.x, CenterZ + l.y), CenterZ + l.y);

        static float SmoothStep01(float a, float b, float v) { float k = Mathf.Clamp01((v - a) / (b - a)); return k * k * (3 - 2 * k); }

        /// <summary>地面の高さ（世界の座標）。時計台・積み木・囲いは箱なので、ここには入れない。</summary>
        public static float Height(float x, float z)
        {
            float lx = x - CenterX, lz = z - CenterZ;
            float h = Base + 0.3f * (Mathf.PerlinNoise(lx * 0.06f + 2f, lz * 0.06f + 17f) - 0.5f);
            if (lx > Half)
            {
                // 村から続く道
                float k = Mathf.Clamp01((58f - lx) / 13f);
                h = Mathf.Lerp(0f, Base, k);
                float w = Mathf.Max(0, Mathf.Abs(lz - EntranceLZ) - RoadHalf);
                return h + w * w * 0.35f;
            }
            float sx = Mathf.Max(0, -lx - WallHalf), sz = Mathf.Max(0, Mathf.Abs(lz) - WallHalf);
            h += (sx * sx + sz * sz) * 0.15f;
            float d = Mathf.Abs(lx - TrenchX);
            if (d < TrenchHalf + 0.6f) h = Mathf.Lerp(h, Base - TrenchDepth, SmoothStep01(TrenchHalf + 0.6f, TrenchHalf, d));
            return h;
        }

        /// <summary>おもちゃ箱の溝の底に落ちたか（落ちたのと同じく、最後の粘土の泉で復活）。</summary>
        public static bool InTrench(Vector3 p)
        {
            float lx = p.x - CenterX, lz = p.z - CenterZ;
            if (lx < -Half || lx > Half || Mathf.Abs(lz) > Half) return false;
            return Mathf.Abs(lx - TrenchX) < TrenchHalf + 0.5f && p.y < Base - 2.5f;
        }

        public static Layout Build(Transform root, ArtSet art, bool enemies = true)
        {
            var L = new Layout();
            var it = BuildSteps(root, art, enemies, L);
            while (it.MoveNext()) { }
            return L;
        }

        public static IEnumerator BuildSteps(Transform root, ArtSet art, bool enemies, Layout L)
        {
            L.Terrain = TerrainPatch.Build(root, new Vector2(CenterX - Half, CenterZ - Half), new Vector2(CenterX + 58f, CenterZ + Half), 0.75f, Height,
                art != null ? art.terrain : Greybox.Grey(0.55f));
            L.Terrain.name = "Terrain_R3";
            Material stone = art?.stone, glow = art?.glow, wood = art?.wood;
            var red = Tint(art?.wood, new Color(0.86f, 0.3f, 0.26f));
            var yellow = Tint(art?.wood, new Color(0.95f, 0.8f, 0.3f));
            var blue = Tint(art?.wood, new Color(0.35f, 0.55f, 0.88f));

            yield return null;
            float cx = CenterX, cz = CenterZ, ez = cz + EntranceLZ;
            Wall(root, "R3_E", new Vector3(cx - WallHalf - 0.5f, 4f, cz), new Vector3(1, 12, 2 * Half));
            Wall(root, "R3_N", new Vector3(cx, 4f, cz - WallHalf - 0.5f), new Vector3(2 * Half, 12, 1));
            Wall(root, "R3_S", new Vector3(cx, 6f, cz + WallHalf + 0.5f), new Vector3(2 * Half, 14, 1));
            float northLen = (EntranceLZ - RoadHalf) + Half, southLen = Half - (EntranceLZ + RoadHalf);
            Wall(root, "R3_W_N", new Vector3(cx + WallHalf + 0.5f, 4f, cz - Half + northLen * 0.5f), new Vector3(1, 12, northLen));
            Wall(root, "R3_W_S", new Vector3(cx + WallHalf + 0.5f, 4f, cz + Half - southLen * 0.5f), new Vector3(1, 12, southLen));
            Wall(root, "R3_Road_N", new Vector3(cx + 51f, 3f, ez - RoadHalf - 0.5f), new Vector3(16f, 8, 1));
            Wall(root, "R3_Road_S", new Vector3(cx + 51f, 3f, ez + RoadHalf + 0.5f), new Vector3(16f, 8, 1));

            yield return null;
            // おもちゃ箱の溝：落ちたら復活。動く積み木が2つ、溝を行き来する
            var hz = new GameObject("TrenchHazard").AddComponent<WaterHazard>();
            hz.transform.SetParent(root, false);
            hz.IsDeepWater = InTrench;
            for (int i = 0; i < BlockLanes.Length; i++)
            {
                float lz = BlockLanes[i];
                var a = new Vector3(cx + TrenchX + BlockReach, Base, cz + lz);
                var b = new Vector3(cx + TrenchX - BlockReach, Base, cz + lz);
                L.Blocks.Add(MovingBlock.Spawn(root, a, b, new Vector3(2.4f, 0.6f, 2.4f), i * 2.2f, i == 0 ? red : blue, art));
            }

            yield return null;
            // 時計台（2段の箱）。はしご（中 3m）で1段ずつ登る
            var tw = World(Tower);
            Box(root, "TowerLow", new Vector3(tw.x, Base + TowerStep * 0.5f - 0.3f, tw.z), new Vector3(TowerLowHalf * 2, TowerStep + 0.6f, TowerLowHalf * 2), yellow, true);
            Box(root, "TowerTop", new Vector3(tw.x, Base + TowerStep * 1.5f, tw.z), new Vector3(TowerTopHalf * 2, TowerStep, TowerTopHalf * 2), red, true);
            Box(root, "TowerRoof", new Vector3(tw.x, Base + TowerStep * 2f + 0.6f, tw.z), new Vector3(1.2f, 1.2f, 1.2f), blue, false);   // 見た目の時計（当たりなし）
            // 積み木の段
            var st = World(Stack);
            Box(root, "Stack0", new Vector3(st.x, Base + 0.35f - 0.2f, st.z), new Vector3(2.6f, 1.1f, 1.4f), blue, true);
            Box(root, "Stack1", new Vector3(st.x, Base + 0.7f - 0.2f, st.z + 1.4f), new Vector3(2.6f, 1.8f, 1.4f), red, true);

            yield return null;
            // 囲いの庭（高さ 2.2m の積み木の壁。北のまん中だけ開いている）。ブリキ将軍は、この壁にぶつけて止める
            float h = 2.2f, wx = ArenaX1 - ArenaX0, wz = ArenaZ1 - ArenaZ0;
            Box(root, "ArenaS", new Vector3(cx + (ArenaX0 + ArenaX1) * 0.5f, Base + h * 0.5f - 0.2f, cz + ArenaZ1), new Vector3(wx + 1f, h + 0.4f, 1f), red, true);
            Box(root, "ArenaW", new Vector3(cx + ArenaX1, Base + h * 0.5f - 0.2f, cz + (ArenaZ0 + ArenaZ1) * 0.5f), new Vector3(1f, h + 0.4f, wz + 1f), yellow, true);
            Box(root, "ArenaE", new Vector3(cx + ArenaX0, Base + h * 0.5f - 0.2f, cz + (ArenaZ0 + ArenaZ1) * 0.5f), new Vector3(1f, h + 0.4f, wz + 1f), yellow, true);
            float gw0 = ArenaGateX - ArenaGateHalf - ArenaX0, gw1 = ArenaX1 - (ArenaGateX + ArenaGateHalf);
            Box(root, "ArenaN0", new Vector3(cx + ArenaX0 + gw0 * 0.5f, Base + h * 0.5f - 0.2f, cz + ArenaZ0), new Vector3(gw0, h + 0.4f, 1f), blue, true);
            Box(root, "ArenaN1", new Vector3(cx + ArenaX1 - gw1 * 0.5f, Base + h * 0.5f - 0.2f, cz + ArenaZ0), new Vector3(gw1, h + 0.4f, 1f), blue, true);

            yield return null;
            for (int i = 0; i < Springs.Length; i++)
            {
                var s = ClaySpring.Spawn(root, World(Springs[i]), art);
                s.Id = $"r3.spring{i + 1}";
                L.Springs.Add(s);
                ClayPuddle.Spawn(root, World(Springs[i] + new Vector2(2.5f, 1.5f)) + Vector3.up * 0.02f, null);
            }

            yield return null;
            L.Fountain = ColorFountain.Spawn(root, World(Fountain), "yellow", stone, glow, art);
            ClayPuddle.Spawn(root, World(Fountain + new Vector2(-4f, 0f)) + Vector3.up * 0.02f, null);
            L.Shield = Pickup.Spawn(root, World(ShieldMold) + Vector3.up * 1.2f, Pickup.Kind.Mold, "shield", wood, glow);
            L.Boomerang = Pickup.Spawn(root, new Vector3(tw.x, Base + TowerStep * 2f + 1.0f, tw.z), Pickup.Kind.Mold, "boomerang", wood, glow);
            var progress = GameState.Instance != null ? GameState.Instance.Progress : null;
            if (progress != null)
            {
                if (progress.HasMold("shield")) L.Shield.SetTaken();
                if (progress.HasMold("boomerang")) L.Boomerang.SetTaken();
                if (progress.HasFountain("yellow")) L.Fountain.SetRestored();
            }

            yield return null;
            for (int i = 0; i < Drops.Length; i++)
            {
                var p = World(Drops[i]) + Vector3.up * 0.9f;
                if (i == 1) p = new Vector3(cx + TrenchX, Base + 0.9f, cz + Drops[i].y);
                if (i == 2) p = new Vector3(p.x, Base + TowerStep + 0.9f, p.z);
                if (i == 3) p = new Vector3(p.x, Base + 1.4f + 0.9f, p.z);
                var drop = Pickup.Spawn(root, p, Pickup.Kind.Drop, $"r3.drop{i + 1}", null, glow);
                if (progress != null && progress.HasDrop(drop.Id)) drop.SetTaken();
                L.Drops.Add(drop);
            }

            if (enemies)
            {
                for (int i = 0; i < EnemySpots.Length; i++) L.Enemies.Add(Enemy.Spawn(root, World(EnemySpots[i]) + Vector3.up * 0.05f, EnemyKindsAt[i]));
                L.Enemies.AddRange(Enemy.SpawnSwarm(root, World(SwarmSpot) + Vector3.up * 0.05f, SwarmCount, SwarmKind));
                if (progress == null || !progress.HasFountain("yellow"))
                    L.Boss = BossBuriki.Spawn(root, World(BossSpot), L.Fountain, art);
            }

            yield return null;
            Prop(L, root, art, "ToyBlocks", new Vector2(36f, -36f), 30);
            Prop(L, root, art, "ToyBlocks", new Vector2(-38f, -36f), 120, 1.2f);
            Prop(L, root, art, "ToyBlocks", new Vector2(36f, 34f), 210, 0.9f);
            Prop(L, root, art, "ClockTower", new Vector2(-38f, 30f), 90, 0.8f);

            yield return null;
            NavBake.Bake(root);
        }

        static Material Tint(Material baseMat, Color c)
        {
            var m = baseMat != null ? new Material(baseMat) : new Material(Greybox.Grey(0.5f));
            m.name = "R3_" + c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            m.color = c;
            return m;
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

        static void Prop(Layout L, Transform root, ArtSet art, string model, Vector2 at, float rot = 0, float s = 1)
        {
            var prefab = art?.Model(model);
            if (prefab == null) return;
            var go = Object.Instantiate(prefab, root, false);
            go.name = model;
            go.transform.position = World(at) - Vector3.up * 0.05f;
            go.transform.rotation = Quaternion.Euler(0, rot, 0);
            go.transform.localScale = Vector3.one * s;
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            L.PropTriangles += ArtSet.Triangles(go);
        }
    }
}
