using System.Collections;
using System.Collections.Generic;
using Nendo.Core;
using UnityEngine;

namespace Nendo.Game
{
    /// <summary>
    /// 地方2「お菓子の丘」（T-201、設計 7.1）。村の西（+x）、平面図の (408, 700) → 村の中心から西へ 88m・北へ 10m。90×90m。
    /// 座標は地方の中心からの lx（+ が西）・lz（+ が南）。村からの道は東の端（lx = -45、lz = 7）から入る。
    /// 道順：入口（粘土の泉1・板の型）→ 溶けるチョコの川（幅 5m、跳んでは越えられない。板で渡る。落ちたら復活）
    /// → 粘土の泉2・クッキーの段（しずく3）→ ゼリーの穴（底に隠れた型「おとり人形」、跳ねるゼリーで外へ）
    /// → 跳ねるゼリーで高台（3.5m）へ → 桃の色の泉（番人：綿あめ巨人）・粘土の泉3。しずく5つ。
    /// </summary>
    public static class Region2
    {
        public const float CenterX = 88f, CenterZ = -10f;
        public const float Half = 45f;
        public const float WallHalf = 43f;
        public const float Base = 0.4f;
        public const float EntranceLZ = 7f;            // 村からの道の通る所（lz）
        public const float RoadHalf = 3f;
        public static readonly RegionRules.Area Area = new RegionRules.Area("2", CenterX - Half, CenterX + Half, CenterZ - Half, CenterZ + Half);   // 道（村との間）は入れない

        public const float RiverX = -16f;              // チョコの川のまん中（lx）
        public const float RiverHalf = 2.5f;           // 深い所の半分の幅（幅 5m：跳ぶと 約4.3m しか届かない）
        public const float ChocolateSurface = Base - 1.2f;
        public const float PlateauLX = 4f, PlateauLZ = 14f, PlateauHeight = 3.5f;
        public static readonly Vector2 Pit = new Vector2(22f, -18f);   // ゼリーの穴（深さ 3m）
        public const float PitRadius = 4.2f, PitDepth = 3f;
        public const float JellyBounceHeight = 4.6f;   // 跳ねるゼリーで上がる高さ（高台 3.5m を越える）

        public static readonly Vector2[] Springs = { new Vector2(-34f, 12f), new Vector2(-4f, 2f), new Vector2(30f, 34f) };
        public static readonly Vector2 Fountain = new Vector2(16f, 24f);
        public static readonly Vector2 BoardMold = new Vector2(-28f, -2f);
        public static readonly Vector2 DecoyMold = Pit + new Vector2(-1.4f, 0.6f);   // 穴の底の西。跳ねるゼリー（東）から離す
        public static readonly Vector2 BossSpot = new Vector2(26f, 34f);
        public static readonly Vector2 Cookie = new Vector2(-4f, -30f);  // クッキーの段（3段、0.7m ずつ）
        public static readonly Vector2[] JellyPads = { new Vector2(10f, 12f), new Vector2(30f, 12f), Pit + new Vector2(1.6f, 0f) };
        public static readonly Vector2[] Drops =
        {
            new Vector2(-30f, -14f),          // 1 入口の草原
            new Vector2(RiverX, 6f),          // 2 チョコの川の上（板の上を通ると取れる）
            Cookie + new Vector2(0f, 2.8f),   // 3 クッキーの段のいちばん上
            Pit + new Vector2(0f, -1.5f),     // 4 ゼリーの穴の底
            new Vector2(36f, 20f),            // 5 高台
        };
        public static readonly Vector2[] EnemySpots = { new Vector2(2f, -12f), new Vector2(10f, 2f), new Vector2(34f, 2f) };
        /// <summary>置く敵の種類（設計 6.3、T-206）。EnemySpots と同じ並び。</summary>
        public static readonly string[] EnemyKindsAt = { "doronage", "irosui", "doronage" };
        public const string SwarmKind = "dorokko";
        public static readonly Vector2 SwarmSpot = new Vector2(-6f, 26f);
        public const int SwarmCount = 3;

        public class Layout
        {
            public readonly List<ClaySpring> Springs = new List<ClaySpring>();
            public readonly List<Pickup> Drops = new List<Pickup>();
            public readonly List<JellyPad> Jellies = new List<JellyPad>();
            public Pickup Board, Decoy;
            public ColorFountain Fountain;
            public BossWataame Boss;
            public readonly List<Enemy> Enemies = new List<Enemy>();
            public GameObject Terrain;
            public int PropTriangles;
        }

        public static Vector3 World(Vector2 l) => new Vector3(CenterX + l.x, Height(CenterX + l.x, CenterZ + l.y), CenterZ + l.y);

        static float SmoothStep01(float a, float b, float v) { float k = Mathf.Clamp01((v - a) / (b - a)); return k * k * (3 - 2 * k); }

        public static bool OnPlateau(float lx, float lz) => lx >= PlateauLX && lz >= PlateauLZ;

        /// <summary>地面の高さ（世界の座標）。</summary>
        public static float Height(float x, float z)
        {
            float lx = x - CenterX, lz = z - CenterZ;
            float h = Base + 0.35f * (Mathf.PerlinNoise(lx * 0.06f + 11f, lz * 0.06f + 4f) - 0.5f);
            if (lx < -Half)
            {
                // 村から続く道：村の地面（0m）から、なだらかに上る。道の外は土手
                float k = Mathf.Clamp01((lx + 58f) / 13f);
                h = Mathf.Lerp(0f, Base, k);
                float w = Mathf.Max(0, Mathf.Abs(lz - EntranceLZ) - RoadHalf);
                return h + w * w * 0.35f;
            }
            // 歩ける範囲の外の丘（西と北と南）
            float sx = Mathf.Max(0, lx - WallHalf), sz = Mathf.Max(0, Mathf.Abs(lz) - WallHalf);
            h += (sx * sx + sz * sz) * 0.15f;
            // 溶けるチョコの川（南北に流れる）
            float d = Mathf.Abs(lx - RiverX);
            if (d < RiverHalf + 0.8f) h = Mathf.Lerp(h, Base - 2.0f, SmoothStep01(RiverHalf + 0.8f, RiverHalf, d));   // 岸は急
            // ゼリーの穴
            float dp = Vector2.Distance(new Vector2(lx, lz), Pit);
            if (dp < PitRadius) h -= PitDepth * SmoothStep01(PitRadius, PitRadius - 1.2f, dp);
            if (OnPlateau(lx, lz)) h += PlateauHeight;
            return h;
        }

        /// <summary>チョコの川に沈んだか（落ちたのと同じく、最後の粘土の泉で復活）。</summary>
        public static bool IsInChocolate(Vector3 p)
        {
            float lx = p.x - CenterX, lz = p.z - CenterZ;
            if (lx < -Half || lx > Half || Mathf.Abs(lz) > Half) return false;
            return Mathf.Abs(lx - RiverX) < RiverHalf + 0.6f && p.y < ChocolateSurface - 0.2f;
        }

        public static Layout Build(Transform root, ArtSet art, bool enemies = true)
        {
            var L = new Layout();
            var it = BuildSteps(root, art, enemies, L);
            while (it.MoveNext()) { }
            return L;
        }

        /// <summary>少しずつ作る（T-111 と同じ。1回進めるごとに1つ）。</summary>
        public static IEnumerator BuildSteps(Transform root, ArtSet art, bool enemies, Layout L)
        {
            L.Terrain = TerrainPatch.Build(root, new Vector2(CenterX - 58f, CenterZ - Half), new Vector2(CenterX + Half, CenterZ + Half), 0.75f, Height,
                art != null ? art.terrain : Greybox.Grey(0.55f));
            L.Terrain.name = "Terrain_R2";
            Material stone = art?.stone, glow = art?.glow, wood = art?.wood;
            var choco = Tint(art?.terrain, new Color(0.36f, 0.22f, 0.14f));
            var jelly = Tint(art?.terrain, new Color(0.95f, 0.5f, 0.62f));
            var cookie = Tint(art?.terrain, new Color(0.86f, 0.64f, 0.38f));

            yield return null;
            // 歩ける範囲の見えない壁（東は入口の道だけ開ける）と、道の両わき
            float cx = CenterX, cz = CenterZ, ez = cz + EntranceLZ;
            Wall(root, "R2_W", new Vector3(cx + WallHalf + 0.5f, 4f, cz), new Vector3(1, 12, 2 * Half));
            Wall(root, "R2_N", new Vector3(cx, 4f, cz - WallHalf - 0.5f), new Vector3(2 * Half, 12, 1));
            Wall(root, "R2_S", new Vector3(cx, 6f, cz + WallHalf + 0.5f), new Vector3(2 * Half, 14, 1));
            float northLen = (EntranceLZ - RoadHalf) + Half, southLen = Half - (EntranceLZ + RoadHalf);
            Wall(root, "R2_E_N", new Vector3(cx - WallHalf - 0.5f, 4f, cz - Half + northLen * 0.5f), new Vector3(1, 12, northLen));
            Wall(root, "R2_E_S", new Vector3(cx - WallHalf - 0.5f, 4f, cz + Half - southLen * 0.5f), new Vector3(1, 12, southLen));
            Wall(root, "R2_Road_N", new Vector3(cx - 51f, 3f, ez - RoadHalf - 0.5f), new Vector3(16f, 8, 1));
            Wall(root, "R2_Road_S", new Vector3(cx - 51f, 3f, ez + RoadHalf + 0.5f), new Vector3(16f, 8, 1));

            yield return null;
            // 溶けるチョコの川（地面より下だけ見える、平らなチョコ）と、沈む決まり
            Plane(root, "Chocolate", new Vector3(cx + RiverX, ChocolateSurface, cz), new Vector3(RiverHalf * 2f + 3f, 1, 2 * Half), choco);
            var hz = new GameObject("ChocolateHazard").AddComponent<WaterHazard>();
            hz.transform.SetParent(root, false);
            hz.IsDeepWater = IsInChocolate;

            yield return null;
            // 高台（3.5m の石垣。南の面と東の面）と、その前の跳ねるゼリー
            float top = Base + PlateauHeight;
            float faceLen = WallHalf - PlateauLX + 2f;
            Box(root, "PlateauFaceN", new Vector3(cx + PlateauLX + faceLen * 0.5f - 1f, top * 0.5f - 0.4f, cz + PlateauLZ - 0.5f), new Vector3(faceLen, top + 0.8f, 1f), stone, true);
            float sideLen = WallHalf - PlateauLZ + 2f;
            Box(root, "PlateauFaceE", new Vector3(cx + PlateauLX - 0.5f, top * 0.5f - 0.4f, cz + PlateauLZ + sideLen * 0.5f - 1f), new Vector3(1f, top + 0.8f, sideLen), stone, true);
            foreach (var p in JellyPads)
            {
                var pad = JellyPad.Spawn(root, World(p) + Vector3.up * 0.02f, JellyBounceHeight, jelly, art);
                L.Jellies.Add(pad);
            }

            yield return null;
            // クッキーの段（0.7m ずつ3段。ジャンプで1段ずつ）
            for (int i = 0; i < 3; i++)
            {
                float hgt = 0.7f * (i + 1);
                var at = World(Cookie + new Vector2(0, i * 1.4f));
                Box(root, "Cookie" + i, new Vector3(at.x, Base + hgt * 0.5f - 0.2f, at.z), new Vector3(3.2f, hgt + 0.4f, 1.4f), cookie, true);
            }

            yield return null;
            // 粘土の泉3つ（そばに粘土だまり：R-CLAY-08）
            for (int i = 0; i < Springs.Length; i++)
            {
                var s = ClaySpring.Spawn(root, World(Springs[i]), art);
                s.Id = $"r2.spring{i + 1}";
                L.Springs.Add(s);
                ClayPuddle.Spawn(root, World(Springs[i] + new Vector2(2.5f, 1.5f)) + Vector3.up * 0.02f, null);
            }
            ClayPuddle.Spawn(root, World(BoardMold + new Vector2(-3f, 3f)) + Vector3.up * 0.02f, null);   // 板を作る粘土（川の手前）

            yield return null;
            // 色の泉（高台、番人：綿あめ巨人）と型：板（入口）、隠れた型：おとり人形（ゼリーの穴の底）
            L.Fountain = ColorFountain.Spawn(root, World(Fountain), "pink", stone, glow, art);
            ClayPuddle.Spawn(root, World(Fountain + new Vector2(-4f, 2f)) + Vector3.up * 0.02f, null);
            L.Board = Pickup.Spawn(root, World(BoardMold) + Vector3.up * 1.2f, Pickup.Kind.Mold, "board", wood, glow);
            L.Decoy = Pickup.Spawn(root, World(DecoyMold) + Vector3.up * 1.0f, Pickup.Kind.Mold, "decoy", wood, glow);
            var progress = GameState.Instance != null ? GameState.Instance.Progress : null;
            if (progress != null)
            {
                if (progress.HasMold("board")) L.Board.SetTaken();
                if (progress.HasMold("decoy")) L.Decoy.SetTaken();
                if (progress.HasFountain("pink")) L.Fountain.SetRestored();
            }

            yield return null;
            // 色のしずく5つ
            for (int i = 0; i < Drops.Length; i++)
            {
                var p = World(Drops[i]) + Vector3.up * 0.9f;
                if (i == 1) p = new Vector3(cx + RiverX, Base + 0.9f, cz + Drops[i].y);   // 川の上（板の高さ）
                if (i == 2) p = new Vector3(p.x, Base + 2.1f + 0.9f, p.z);              // クッキーのいちばん上
                var drop = Pickup.Spawn(root, p, Pickup.Kind.Drop, $"r2.drop{i + 1}", null, glow);
                if (progress != null && progress.HasDrop(drop.Id)) drop.SetTaken();
                L.Drops.Add(drop);
            }

            if (enemies)
            {
                for (int i = 0; i < EnemySpots.Length; i++) L.Enemies.Add(Enemy.Spawn(root, World(EnemySpots[i]) + Vector3.up * 0.05f, EnemyKindsAt[i]));
                L.Enemies.AddRange(Enemy.SpawnSwarm(root, World(SwarmSpot) + Vector3.up * 0.05f, SwarmCount, SwarmKind));
                if (progress == null || !progress.HasFountain("pink"))
                    L.Boss = BossWataame.Spawn(root, World(BossSpot), L.Fountain, art);   // 倒すまで色の泉は開かない
            }

            yield return null;
            // にぎやかさ：ゼリーの塊・クッキーの段（見た目）。歩く道からはずす
            Prop(L, root, art, "JellyBlock", new Vector2(-38f, -30f), 20, 1.2f);
            Prop(L, root, art, "JellyBlock", new Vector2(-6f, 38f), 70);
            Prop(L, root, art, "CookieSteps", new Vector2(38f, -36f), 200, 1.1f);
            Prop(L, root, art, "JellyBlock", new Vector2(38f, 40f), 140, 0.9f);
            Prop(L, root, art, "CookieSteps", new Vector2(-36f, 32f), 30);

            yield return null;
            NavBake.Bake(root);   // 敵が歩ける所（T-120）
        }

        static Material Tint(Material baseMat, Color c)
        {
            var m = baseMat != null ? new Material(baseMat) : new Material(Greybox.Grey(0.5f));
            m.name = "R2_" + c;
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
