using System.Collections;
using System.Collections.Generic;
using Nendo.Core;
using UnityEngine;

namespace Nendo.Game
{
    /// <summary>
    /// 地方5「火山」（T-204、設計 7.1）。村の北西、平面図の (624, 320) → 村の中心から西（+x）へ 34m・北（−z）へ 105m。70×70m。
    /// 座標は地方の中心からの lx（+ が西）・lz（+ が南＝村の方）。村の北の端（z = −30、x = 8）から道で南の端（lx = −26）に入る。
    /// 色の泉を4つすべて取り戻すまでは、村の道を霧でふさぐ（R-WORLD-02）。
    /// 道順：入口（粘土の泉1）→ 溶岩の川（板で渡る）→ 崖（3m、はしごで登る）→ 火口の台地（粘土の泉2）→
    /// 火口の庭（まん中に泥の堀に囲まれた島、外側に2本の塔と上昇気流）。番人：にごり王（最後）。しずくと色の泉はない。
    /// </summary>
    public static class Region5
    {
        public const float CenterX = 34f, CenterZ = -105f;
        public const float Half = 35f;
        public const float WallHalf = 33f;
        public const float Base = 0.4f;
        public const float EntranceLX = -26f;      // 村の道（x = 8）
        public const float RoadHalf = 3f;
        public const float RoadEndLZ = 75f;        // 村の北の端（z = −30）
        public static readonly RegionRules.Area Area = new RegionRules.Area("5", CenterX - Half, CenterX + Half, CenterZ - Half, CenterZ + Half);

        public const float RiverZ = 16f, RiverHalf = 2.5f;        // 溶岩の川（東西に通る。幅 5m）
        public const float LavaSurface = Base - 1.2f;
        public const float CliffZ = 4f, CliffHeight = 3f;          // 崖。これより北（lz が小さい）は台地
        public const float Top = Base + CliffHeight;               // 台地の高さ
        public static readonly Vector2 Arena = new Vector2(10f, -15f);   // 火口の庭のまん中（島）
        public const float MoatMid = 7.5f, MoatHalf = 2.5f;        // 泥の堀（島のまわりの輪。幅 5m）
        public const float MudSurface = Top - 1.2f;
        public const float TowerDist = 12.5f, TowerHalf = 1.7f, TowerHeight = 6f, TowerWindRadius = 1.5f;
        public static readonly float[] TowerAngles = { 90f, 270f };
        public const float FrontDist = 12f;                        // ① で王が立つ所（島から −lx の方へ）

        public static readonly Vector2[] Springs = { new Vector2(-22f, 26f), new Vector2(-12f, -8f) };
        public static readonly Vector2[] EnemySpots = { new Vector2(-4f, 9f), new Vector2(20f, 26f), new Vector2(-26f, 20f) };
        /// <summary>置く敵の種類（設計 6.3、T-206）。EnemySpots と同じ並び。</summary>
        public static readonly string[] EnemyKindsAt = { "katabutsu", "doronage", "irosui" };
        public const string SwarmKind = "dorokko";
        public static readonly Vector2 SwarmSpot = new Vector2(24f, 9f);
        public const int SwarmCount = 3;
        public static readonly float[] PuddleAngles = { 135f, 225f, 0f };   // 庭の粘土だまり（外の輪）
        public static readonly Vector2 MidPuddle = new Vector2(-14f, 9f);  // 川と崖のあいだ（板のあと、はしごの粘土。詰まないように）

        public class Layout
        {
            public readonly List<ClaySpring> Springs = new List<ClaySpring>();
            public readonly List<WindColumn> Winds = new List<WindColumn>();
            public readonly List<ClayPuddle> ArenaPuddles = new List<ClayPuddle>();
            public BossNigoriOu Boss;
            public readonly List<Enemy> Enemies = new List<Enemy>();
            public GameObject Terrain;
            public int PropTriangles;
        }

        static Vector2 Polar(float deg, float r)
        {
            float a = deg * Mathf.Deg2Rad;
            return Arena + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
        }
        public static Vector2 Tower(int i) => Polar(TowerAngles[i], TowerDist);
        public static Vector2 TowerWind(int i) => Polar(TowerAngles[i], TowerDist + TowerHalf + TowerWindRadius + 0.1f);
        public static Vector2 Front => Polar(180f, FrontDist);
        public static Vector2 Puddle(int i) => Polar(PuddleAngles[i], 13f);

        public static Vector3 World(Vector2 l) => new Vector3(CenterX + l.x, Height(CenterX + l.x, CenterZ + l.y), CenterZ + l.y);

        static float SmoothStep01(float a, float b, float v) { float k = Mathf.Clamp01((v - a) / (b - a)); return k * k * (3 - 2 * k); }

        /// <summary>地面の高さ（世界の座標）。塔と崖の面は箱なので、ここには入れない。</summary>
        public static float Height(float x, float z)
        {
            float lx = x - CenterX, lz = z - CenterZ;
            float h = Base + 0.3f * (Mathf.PerlinNoise(lx * 0.08f + 51f, lz * 0.08f + 9f) - 0.5f);
            float w = Mathf.Max(0, Mathf.Abs(lx - EntranceLX) - RoadHalf);
            if (lz > Half)
            {
                float k = Mathf.Clamp01((RoadEndLZ - lz) / (RoadEndLZ - Half - 5f));
                return Mathf.Lerp(0.03f, Base, k) + w * w * 0.35f;
            }
            float sx = Mathf.Max(0, Mathf.Abs(lx) - WallHalf), sz = Mathf.Max(0, -lz - WallHalf);
            float ss = lz > WallHalf && w > 0 ? lz - WallHalf : 0;
            h += (sx * sx + sz * sz + ss * ss) * 0.15f;
            // 台地（崖の北）
            h += CliffHeight * SmoothStep01(CliffZ - 0.8f, CliffZ - 1.4f, lz);   // 上がり始めは崖の面の箱の中
            // 溶岩の川
            float d = Mathf.Abs(lz - RiverZ);
            if (d < RiverHalf + 0.8f) h = Mathf.Lerp(h, Base - 2.0f, SmoothStep01(RiverHalf + 0.8f, RiverHalf, d));
            // 泥の堀
            float r = new Vector2(lx - Arena.x, lz - Arena.y).magnitude;
            float dm = Mathf.Abs(r - MoatMid);
            if (dm < MoatHalf + 0.8f) h = Mathf.Lerp(h, Top - 2.0f, SmoothStep01(MoatHalf + 0.8f, MoatHalf, dm));
            return h;
        }

        /// <summary>溶岩の川か泥の堀に落ちたか（最後の粘土の泉で復活）。</summary>
        public static bool InLavaOrMud(Vector3 p)
        {
            float lx = p.x - CenterX, lz = p.z - CenterZ;
            if (lx < -Half || lx > Half || lz < -Half || lz > Half) return false;
            if (Mathf.Abs(lz - RiverZ) < RiverHalf + 0.6f && p.y < LavaSurface - 0.2f) return true;
            float r = new Vector2(lx - Arena.x, lz - Arena.y).magnitude;
            return Mathf.Abs(r - MoatMid) < MoatHalf + 0.6f && p.y < MudSurface - 0.2f;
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
            L.Terrain = TerrainPatch.Build(root, new Vector2(CenterX - Half, CenterZ - Half), new Vector2(CenterX + Half, CenterZ + RoadEndLZ), 0.6f, Height,
                art != null ? art.terrain : Greybox.Grey(0.55f));
            L.Terrain.name = "Terrain_R5";
            var rock = Tint(art?.stone, new Color(0.36f, 0.32f, 0.31f));
            var lava = Tint(art?.terrain, new Color(1f, 0.42f, 0.15f));
            var mud = Tint(art?.terrain, new Color(0.33f, 0.25f, 0.2f));

            yield return null;
            float cx = CenterX, cz = CenterZ, ex = cx + EntranceLX;
            Wall(root, "R5_W", new Vector3(cx + WallHalf + 0.5f, 6f, cz), new Vector3(1, 16, 2 * Half));
            Wall(root, "R5_E", new Vector3(cx - WallHalf - 0.5f, 6f, cz), new Vector3(1, 16, 2 * Half));
            Wall(root, "R5_N", new Vector3(cx, 6f, cz - WallHalf - 0.5f), new Vector3(2 * Half, 16, 1));
            float eastLen = (EntranceLX - RoadHalf) + Half, westLen = Half - (EntranceLX + RoadHalf);
            Wall(root, "R5_S_E", new Vector3(cx - Half + eastLen * 0.5f, 6f, cz + WallHalf + 0.5f), new Vector3(eastLen, 16, 1));
            Wall(root, "R5_S_W", new Vector3(cx + Half - westLen * 0.5f, 6f, cz + WallHalf + 0.5f), new Vector3(westLen, 16, 1));
            float roadLen = RoadEndLZ - WallHalf;
            Wall(root, "R5_Road_E", new Vector3(ex - RoadHalf - 0.5f, 3f, cz + WallHalf + roadLen * 0.5f), new Vector3(1, 8, roadLen));
            Wall(root, "R5_Road_W", new Vector3(ex + RoadHalf + 0.5f, 3f, cz + WallHalf + roadLen * 0.5f), new Vector3(1, 8, roadLen));

            yield return null;
            // 溶岩の川と泥の堀（落ちたら復活）
            Plane(root, "Lava", new Vector3(cx, LavaSurface, cz + RiverZ), new Vector3(2 * Half, 1, RiverHalf * 2f + 3f), lava);
            float ms = (MoatMid + MoatHalf + 1.5f) * 2f;
            Plane(root, "Mud", new Vector3(cx + Arena.x, MudSurface, cz + Arena.y), new Vector3(ms, 1, ms), mud);
            var hz = new GameObject("LavaHazard").AddComponent<WaterHazard>();
            hz.transform.SetParent(root, false);
            hz.IsDeepWater = InLavaOrMud;
            // 崖の面（はしごを立てかける。台地の南の縁）
            Box(root, "CliffFace", new Vector3(cx, Top * 0.5f - 0.3f, cz + CliffZ - 1f), new Vector3(2 * WallHalf + 2f, Top + 0.6f, 2f), rock, true);   // 地形の坂は、この箱の中に隠れる

            yield return null;
            // 火口の庭の塔と上昇気流
            for (int i = 0; i < TowerAngles.Length; i++)
            {
                var t = Tower(i);
                Box(root, "VolcanoTower" + i, new Vector3(cx + t.x, Top + TowerHeight * 0.5f - 0.3f, cz + t.y), new Vector3(TowerHalf * 2, TowerHeight + 0.6f, TowerHalf * 2), rock, true);
                L.Winds.Add(WindColumn.Spawn(root, World(TowerWind(i)), Top + TowerHeight + 1.5f, TowerWindRadius));
            }

            yield return null;
            for (int i = 0; i < Springs.Length; i++)
            {
                var s = ClaySpring.Spawn(root, World(Springs[i]), art);
                s.Id = $"r5.spring{i + 1}";
                L.Springs.Add(s);
                ClayPuddle.Spawn(root, World(Springs[i] + new Vector2(2.5f, 1.5f)) + Vector3.up * 0.02f, null);
            }
            ClayPuddle.Spawn(root, World(MidPuddle) + Vector3.up * 0.02f, null);
            for (int i = 0; i < PuddleAngles.Length; i++)
                L.ArenaPuddles.Add(ClayPuddle.Spawn(root, World(Puddle(i)) + Vector3.up * 0.02f, null));

            var progress = GameState.Instance != null ? GameState.Instance.Progress : null;
            if (enemies)
            {
                for (int i = 0; i < EnemySpots.Length; i++) L.Enemies.Add(Enemy.Spawn(root, World(EnemySpots[i]) + Vector3.up * 0.05f, EnemyKindsAt[i]));
                L.Enemies.AddRange(Enemy.SpawnSwarm(root, World(SwarmSpot) + Vector3.up * 0.05f, SwarmCount, SwarmKind));
                if (progress == null || !progress.Cleared)
                    L.Boss = BossNigoriOu.Spawn(root, World(Front), World(Arena), art);
            }

            yield return null;
            Prop(L, root, art, "BasaltColumns", new Vector2(-28f, -24f), 20, 1.3f);
            Prop(L, root, art, "BasaltColumns", new Vector2(28f, -28f), 160, 1.1f);
            Prop(L, root, art, "BasaltColumns", new Vector2(28f, 28f), 250, 1.0f);
            Prop(L, root, art, "Rock", new Vector2(-30f, 6f), 70, 1.4f);

            yield return null;
            NavBake.Bake(root);
        }

        static Material Tint(Material baseMat, Color c)
        {
            var m = baseMat != null ? new Material(baseMat) : new Material(Greybox.Grey(0.5f));
            m.name = "R5_" + c;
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
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            L.PropTriangles += ArtSet.Triangles(go);
        }
    }
}
