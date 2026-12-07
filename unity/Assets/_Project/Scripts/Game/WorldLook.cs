using System.Collections.Generic;
using Nendo.Core;
using UnityEngine;

namespace Nendo.Game
{
    /// <summary>
    /// 地面の形（T-104 の見た目の確かめ用。本物の地方は T-106, T-107 で作る）。高さの決まりからメッシュと当たり判定を作る。
    /// </summary>
    public static class TerrainPatch
    {
        public delegate float HeightFn(float x, float z);

        public static GameObject Build(Transform parent, Vector2 min, Vector2 max, float step, HeightFn h, Material mat)
        {
            int nx = Mathf.CeilToInt((max.x - min.x) / step) + 1, nz = Mathf.CeilToInt((max.y - min.y) / step) + 1;
            var v = new Vector3[nx * nz];
            for (int j = 0; j < nz; j++)
            for (int i = 0; i < nx; i++)
            {
                float x = min.x + i * step, z = min.y + j * step;
                v[j * nx + i] = new Vector3(x, h(x, z), z);
            }
            var tris = new int[(nx - 1) * (nz - 1) * 6];
            int t = 0;
            for (int j = 0; j < nz - 1; j++)
            for (int i = 0; i < nx - 1; i++)
            {
                int a = j * nx + i, b = a + 1, c = a + nx, d = c + 1;
                tris[t++] = a; tris[t++] = c; tris[t++] = b;
                tris[t++] = b; tris[t++] = c; tris[t++] = d;
            }
            var mesh = new Mesh { indexFormat = v.Length > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.vertices = v;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject("Terrain");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }
    }

    /// <summary>
    /// 草（T-104、設計 8.2）：カメラの近くだけ、まとめて描く（PC 25m、スマホ 12m）。影は落とさない。見た目だけ。
    /// 草の場所は、決まった乱数で一度だけ決める。
    /// </summary>
    public class GrassField
    {
        readonly List<Matrix4x4> all = new List<Matrix4x4>();
        readonly Matrix4x4[] batch = new Matrix4x4[1023];
        readonly Mesh mesh;
        readonly Material mat;
        public float Radius = 25f;   // 設計 8.2（スマホは 12m）
        public int Count => all.Count;

        public GrassField(Material mat, Vector2 min, Vector2 max, float density, TerrainPatch.HeightFn h, System.Func<float, float, bool> allow, uint seed)
        {
            this.mat = mat;
            mesh = Clump();
            var rng = new Rng(seed);
            int n = Mathf.RoundToInt((max.x - min.x) * (max.y - min.y) * density);
            for (int i = 0; i < n; i++)
            {
                float x = rng.Range(min.x, max.x), z = rng.Range(min.y, max.y);
                if (!allow(x, z)) continue;
                float y = h(x, z);
                // 坂には生やさない
                float dx = h(x + 0.3f, z) - h(x - 0.3f, z), dz = h(x, z + 0.3f) - h(x, z - 0.3f);
                if (dx * dx + dz * dz > 0.12f) continue;
                float s = rng.Range(0.55f, 1.0f);
                all.Add(Matrix4x4.TRS(new Vector3(x, y - 0.02f, z), Quaternion.Euler(0, rng.Range(0f, 360f), 0), new Vector3(s, s * rng.Range(0.8f, 1.2f), s)));
            }
        }

        /// <summary>このカメラの近くの草を描く（毎フレーム）。</summary>
        public int Draw(Camera cam)
        {
            if (cam == null || mat == null) return 0;
            var c = cam.transform.position;
            float r2 = Radius * Radius;
            int k = 0, drawn = 0;
            var rp = new RenderParams(mat) { camera = cam, shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off, receiveShadows = true };
            foreach (var m in all)
            {
                var p = m.GetColumn(3);
                float dx = p.x - c.x, dz = p.z - c.z;
                if (dx * dx + dz * dz > r2) continue;
                batch[k++] = m;
                if (k == batch.Length) { Graphics.RenderMeshInstanced(rp, mesh, 0, batch, k); drawn += k; k = 0; }
            }
            if (k > 0) { Graphics.RenderMeshInstanced(rp, mesh, 0, batch, k); drawn += k; }
            return drawn;
        }

        /// <summary>十字に組んだ2枚の板（高さ 0.45m）。</summary>
        static Mesh Clump()
        {
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var nrm = new List<Vector3>();
            var tri = new List<int>();
            for (int q = 0; q < 2; q++)
            {
                var r = Quaternion.Euler(0, q * 90, 0);
                int i0 = v.Count;
                v.Add(r * new Vector3(-0.25f, 0, 0)); v.Add(r * new Vector3(0.25f, 0, 0));
                v.Add(r * new Vector3(0.25f, 0.45f, 0)); v.Add(r * new Vector3(-0.25f, 0.45f, 0));
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(0, 1));
                for (int k = 0; k < 4; k++) nrm.Add(Vector3.up); // 地面と同じ向きの光に（草が地面になじむ）
                tri.AddRange(new[] { i0, i0 + 2, i0 + 1, i0, i0 + 3, i0 + 2 });
            }
            var m = new Mesh();
            m.SetVertices(v); m.SetUVs(0, uv); m.SetNormals(nrm); m.SetTriangles(tri, 0);
            m.RecalculateBounds();
            return m;
        }
    }

    /// <summary>空・太陽・霧（T-104）。暖かい光、はっきりした影、遠くは青くかすむ。</summary>
    public static class Atmosphere
    {
        public static Light Apply(Material sky)
        {
            if (sky != null) RenderSettings.skybox = sky;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.6f, 0.7f, 0.82f);
            RenderSettings.ambientEquatorColor = new Color(0.62f, 0.62f, 0.56f);
            RenderSettings.ambientGroundColor = new Color(0.32f, 0.3f, 0.24f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.74f, 0.83f, 0.9f);
            RenderSettings.fogStartDistance = 35f;
            RenderSettings.fogEndDistance = 140f;
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.9f, 0.76f);
            sun.intensity = 1.5f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            sun.transform.rotation = Quaternion.Euler(38, 150, 0);
            return sun;
        }
    }
}
