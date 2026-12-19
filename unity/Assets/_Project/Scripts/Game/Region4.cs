using System.Collections;
using System.Collections.Generic;
using Nendo.Core;
using UnityEngine;

namespace Nendo.Game
{
    /// <summary>
    /// 地方4「雲の上」（T-203、設計 7.1）。村の北東、平面図の (952, 332) → 村の中心から東へ 48m・北へ 102m。90×90m。
    /// 座標は地方の中心からの lx（+ が西）・lz（+ が南＝村の方）。村の北の端（z = −30、x = −8）から道で南の端（lx = 40）に入る。
    /// 道順：入口（粘土の泉1・かさの型）→ 雲の切れ間（幅 10m。落ちたら復活）を、浮かぶ足場2つで跳んで渡る →
    /// 粘土の泉2 → 雲の壁（高さ 7m。はしごもばねも届かない）を、上昇気流にかさで乗って越える →
    /// 粘土の泉3 → 雲の庭（3本の雲の塔、それぞれに上昇気流。まん中に青の色の泉、番人：雷雲）。しずく5つ。
    /// </summary>
    public static class Region4
    {
        public const float CenterX = -48f, CenterZ = -102f;
        public const float Half = 45f;
        public const float WallHalf = 43f;
        public const float Base = 0.4f;
        public const float EntranceLX = 40f;       // 村の道（x = −8）
        public const float RoadHalf = 3f;
        public const float RoadEndLZ = 72f;        // 村の北の端（z = −30）
        public static readonly RegionRules.Area Area = new RegionRules.Area("4", CenterX - Half, CenterX + Half, CenterZ - Half, CenterZ + Half);

        public const float GapZ = 19f, GapHalf = 5f, GapDepth = 25f;           // 雲の切れ間（東西に通る）
        public static readonly Vector3[] Steps = { new Vector3(30f, 0.3f, 21.2f), new Vector3(30f, 0.6f, 16.8f) };   // 浮かぶ足場（lx, 上の面の高さ, lz）
        public const float StepSize = 2.6f;
        public const float CloudWallZ0 = -2f, CloudWallZ1 = 3f, CloudWallHeight = 7f;   // 雲の壁
        public static readonly Vector2 WindUp = new Vector2(18f, 5.4f);       // 壁の南の上昇気流
        public static readonly Vector2 WindBack = new Vector2(24f, -4.4f);    // 壁の北の上昇気流（帰り道）
        public const float WindRadius = 1.6f, WindOver = 1.5f;                // 上の端は、上がる先の面より 1.5m 上
        public static readonly Vector2 Arena = new Vector2(-14f, -24f);      // 雲の庭のまん中
        public const float TowerDist = 6.5f, TowerHalf = 1.7f, TowerHeight = 6f, TowerWindRadius = 1.5f;
        public static readonly float[] TowerAngles = { 0f, 120f, 240f };

        public static readonly Vector2[] Springs = { new Vector2(36f, 36f), new Vector2(24f, 9f), new Vector2(8f, -10f) };
        public static readonly Vector2 Fountain = Arena;
        public static readonly Vector2 UmbrellaMold = new Vector2(28f, 36f);
        public static readonly Vector2[] Drops =
        {
            new Vector2(38f, 28f),                      // 1 入口
            new Vector2(Steps[1].x, Steps[1].z),        // 2 2つめの浮かぶ足場の上
            WindUp,                                     // 3 上昇気流の中（上がりながら取る）
            Tower(0),                                   // 4 雲の塔の上
            new Vector2(-38f, -38f),                    // 5 庭の奥のすみ
        };
        public static readonly Vector2[] EnemySpots = { new Vector2(34f, -14f), new Vector2(-36f, -6f), new Vector2(2f, -38f) };
        /// <summary>置く敵の種類（設計 6.3、T-206）。EnemySpots と同じ並び。</summary>
        public static readonly string[] EnemyKindsAt = { "irosui", "doronage", "katabutsu" };
        public const string SwarmKind = "irosui";
        public static readonly Vector2 SwarmSpot = new Vector2(36f, -34f);
        public const int SwarmCount = 2;

        public class Layout
        {
            public readonly List<ClaySpring> Springs = new List<ClaySpring>();
            public readonly List<Pickup> Drops = new List<Pickup>();
            public readonly List<WindColumn> Winds = new List<WindColumn>();
            public readonly List<ClayPuddle> ArenaPuddles = new List<ClayPuddle>();
            public Pickup Umbrella;
            public ColorFountain Fountain;
            public BossRaiun Boss;
            public readonly List<Enemy> Enemies = new List<Enemy>();
            public GameObject Terrain;
            public int PropTriangles;
        }

        /// <summary>雲の塔の場所（lx, lz）。</summary>
        public static Vector2 Tower(int i)
        {
            float a = TowerAngles[i] * Mathf.Deg2Rad;
            return Arena + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * TowerDist;
        }

        /// <summary>雲の塔の外側の上昇気流の場所（lx, lz）。</summary>
        public static Vector2 TowerWind(int i)
        {
            float a = TowerAngles[i] * Mathf.Deg2Rad;
            return Arena + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (TowerDist + TowerHalf + TowerWindRadius + 0.1f);
        }

        public static Vector3 World(Vector2 l) => new Vector3(CenterX + l.x, Height(CenterX + l.x, CenterZ + l.y), CenterZ + l.y);

        static float SmoothStep01(float a, float b, float v) { float k = Mathf.Clamp01((v - a) / (b - a)); return k * k * (3 - 2 * k); }

        /// <summary>地面の高さ（世界の座標）。雲の壁・塔・浮かぶ足場は箱なので、ここには入れない。</summary>
        public static float Height(float x, float z)
        {
            float lx = x - CenterX, lz = z - CenterZ;
            float h = Base + 0.35f * (Mathf.PerlinNoise(lx * 0.07f + 31f, lz * 0.07f + 5f) - 0.5f);
            float w = Mathf.Max(0, Mathf.Abs(lx - EntranceLX) - RoadHalf);
            if (lz > Half)
            {
                // 村から続く道
                float k = Mathf.Clamp01((RoadEndLZ - lz) / (RoadEndLZ - Half - 5f));
                return Mathf.Lerp(0.03f, Base, k) + w * w * 0.35f;
            }
            float sx = Mathf.Max(0, Mathf.Abs(lx) - WallHalf), sz = Mathf.Max(0, -lz - WallHalf);
            float ss = lz > WallHalf && w > 0 ? lz - WallHalf : 0;
            h += (sx * sx + sz * sz + ss * ss) * 0.15f;
            float d = Mathf.Abs(lz - GapZ);
            if (d < GapHalf + 0.6f && Mathf.Abs(lx) < Half + 1f)
                h = Mathf.Lerp(h, Base - GapDepth, SmoothStep01(GapHalf + 0.6f, GapHalf, d));
            return h;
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
            L.Terrain = TerrainPatch.Build(root, new Vector2(CenterX - Half, CenterZ - Half), new Vector2(CenterX + Half, CenterZ + RoadEndLZ), 0.75f, Height,
                art != null ? art.terrain : Greybox.Grey(0.55f));
            L.Terrain.name = "Terrain_R4";
            Material glow = art?.glow, wood = art?.wood;
            var cloud = Tint(art?.stone, new Color(0.93f, 0.95f, 1f));
            var cloudDim = Tint(art?.stone, new Color(0.8f, 0.84f, 0.94f));

            yield return null;
            float cx = CenterX, cz = CenterZ, ex = cx + EntranceLX;
            Wall(root, "R4_W", new Vector3(cx + WallHalf + 0.5f, 6f, cz), new Vector3(1, 16, 2 * Half));
            Wall(root, "R4_E", new Vector3(cx - WallHalf - 0.5f, 6f, cz), new Vector3(1, 16, 2 * Half));
            Wall(root, "R4_N", new Vector3(cx, 6f, cz - WallHalf - 0.5f), new Vector3(2 * Half, 16, 1));
            float eastLen = (EntranceLX - RoadHalf) + Half, westLen = Half - (EntranceLX + RoadHalf);
            Wall(root, "R4_S_E", new Vector3(cx - Half + eastLen * 0.5f, 6f, cz + WallHalf + 0.5f), new Vector3(eastLen, 16, 1));
            Wall(root, "R4_S_W", new Vector3(cx + Half - westLen * 0.5f, 6f, cz + WallHalf + 0.5f), new Vector3(westLen, 16, 1));
            float roadLen = RoadEndLZ - WallHalf;
            Wall(root, "R4_Road_E", new Vector3(ex - RoadHalf - 0.5f, 3f, cz + WallHalf + roadLen * 0.5f), new Vector3(1, 8, roadLen));
            Wall(root, "R4_Road_W", new Vector3(ex + RoadHalf + 0.5f, 3f, cz + WallHalf + roadLen * 0.5f), new Vector3(1, 8, roadLen));

            yield return null;
            // 雲の切れ間（落ちたら、地方の下の高さで復活）。浮かぶ足場を2つ
            for (int i = 0; i < Steps.Length; i++)
            {
                var s = Steps[i];
                Box(root, "SkyStep" + i, new Vector3(cx + s.x, Base + s.y - 0.4f, cz + s.z), new Vector3(StepSize, 0.8f, StepSize), cloud, true);
            }
            // 雲の壁（端から端まで）
            Box(root, "CloudWall", new Vector3(cx, Base + CloudWallHeight * 0.5f - 0.2f, cz + (CloudWallZ0 + CloudWallZ1) * 0.5f),
                new Vector3(2 * WallHalf + 2f, CloudWallHeight + 0.4f, CloudWallZ1 - CloudWallZ0), cloudDim, true);
            L.Winds.Add(WindColumn.Spawn(root, World(WindUp), Base + CloudWallHeight + WindOver, WindRadius));
            L.Winds.Add(WindColumn.Spawn(root, World(WindBack), Base + CloudWallHeight + WindOver, WindRadius));

            yield return null;
            // 雲の庭：3本の雲の塔と、外側の上昇気流
            for (int i = 0; i < TowerAngles.Length; i++)
            {
                var t = Tower(i);
                Box(root, "CloudTower" + i, new Vector3(cx + t.x, Base + TowerHeight * 0.5f - 0.3f, cz + t.y), new Vector3(TowerHalf * 2, TowerHeight + 0.6f, TowerHalf * 2), cloud, true);
                L.Winds.Add(WindColumn.Spawn(root, World(TowerWind(i)), Base + TowerHeight + WindOver, TowerWindRadius));
            }

            yield return null;
            for (int i = 0; i < Springs.Length; i++)
            {
                var s = ClaySpring.Spawn(root, World(Springs[i]), art);
                s.Id = $"r4.spring{i + 1}";
                L.Springs.Add(s);
                ClayPuddle.Spawn(root, World(Springs[i] + new Vector2(2.5f, 1.5f)) + Vector3.up * 0.02f, null);
            }
            // 庭の粘土だまり（塔と塔のあいだ）。塔の上で投げるボールの粘土
            for (int i = 0; i < TowerAngles.Length; i++)
            {
                float a = (TowerAngles[i] + 60f) * Mathf.Deg2Rad;
                var p = Arena + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * TowerDist;
                L.ArenaPuddles.Add(ClayPuddle.Spawn(root, World(p) + Vector3.up * 0.02f, null));
            }

            yield return null;
            L.Fountain = ColorFountain.Spawn(root, World(Fountain), "blue", art?.stone, glow, art);
            L.Umbrella = Pickup.Spawn(root, World(UmbrellaMold) + Vector3.up * 1.2f, Pickup.Kind.Mold, "umbrella", wood, glow);
            var progress = GameState.Instance != null ? GameState.Instance.Progress : null;
            if (progress != null)
            {
                if (progress.HasMold("umbrella")) L.Umbrella.SetTaken();
                if (progress.HasFountain("blue")) L.Fountain.SetRestored();
            }

            yield return null;
            for (int i = 0; i < Drops.Length; i++)
            {
                var p = World(Drops[i]) + Vector3.up * 0.9f;
                if (i == 1) p = new Vector3(cx + Steps[1].x, Base + Steps[1].y + 0.9f, cz + Steps[1].z);
                if (i == 2) p = new Vector3(p.x, Base + 4.5f, p.z);
                if (i == 3) p = new Vector3(p.x, Base + TowerHeight + 0.9f, p.z);
                var drop = Pickup.Spawn(root, p, Pickup.Kind.Drop, $"r4.drop{i + 1}", null, glow);
                if (progress != null && progress.HasDrop(drop.Id)) drop.SetTaken();
                L.Drops.Add(drop);
            }

            if (enemies)
            {
                for (int i = 0; i < EnemySpots.Length; i++) L.Enemies.Add(Enemy.Spawn(root, World(EnemySpots[i]) + Vector3.up * 0.05f, EnemyKindsAt[i]));
                L.Enemies.AddRange(Enemy.SpawnSwarm(root, World(SwarmSpot) + Vector3.up * 0.05f, SwarmCount, SwarmKind));
                if (progress == null || !progress.HasFountain("blue"))
                    L.Boss = BossRaiun.Spawn(root, World(Arena), L.Fountain, art);
            }

            yield return null;
            // 空に浮かぶ雲の島と岩（見た目だけ。当たりなし）
            Prop(L, root, art, "CloudPlatform", new Vector2(-30f, 32f), 6f, 20, 1.6f);
            Prop(L, root, art, "CloudPlatform", new Vector2(38f, -2f), 11f, 140, 1.2f);
            Prop(L, root, art, "SkyRock", new Vector2(-36f, 10f), 9f, 70, 1.4f);
            Prop(L, root, art, "SkyRock", new Vector2(10f, -40f), 13f, 200, 1.1f);

            yield return null;
            NavBake.Bake(root);
        }

        static Material Tint(Material baseMat, Color c)
        {
            var m = baseMat != null ? new Material(baseMat) : new Material(Greybox.Grey(0.5f));
            m.name = "R4_" + c;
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

        static void Prop(Layout L, Transform root, ArtSet art, string model, Vector2 at, float up, float rot = 0, float s = 1)
        {
            var prefab = art?.Model(model);
            if (prefab == null) return;
            var go = Object.Instantiate(prefab, root, false);
            go.name = model;
            go.transform.position = new Vector3(CenterX + at.x, Base + up, CenterZ + at.y);
            go.transform.rotation = Quaternion.Euler(0, rot, 0);
            go.transform.localScale = Vector3.one * s;
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            L.PropTriangles += ArtSet.Triangles(go);
        }
    }
}
