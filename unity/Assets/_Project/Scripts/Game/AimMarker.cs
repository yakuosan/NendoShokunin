using UnityEngine;

namespace Nendo.Game
{
    /// <summary>狙っている相手の頭の上の、小さな黄色い三角（R-INPUT-01、モックの戦闘中の画面）。見た目だけ。</summary>
    public class AimMarker : MonoBehaviour
    {
        public PlayerAim Aim;
        Transform tri;

        void Start()
        {
            var g = new GameObject("AimMarkerTri");
            g.transform.SetParent(transform, false);
            var mf = g.AddComponent<MeshFilter>();
            mf.sharedMesh = Triangle();
            var mr = g.AddComponent<MeshRenderer>();
            var m = Greybox.Grey(1f);
            m.color = new Color(1f, 0.84f, 0.47f);
            mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tri = g.transform;
            tri.gameObject.SetActive(false);
        }

        void LateUpdate()
        {
            var t = Aim != null ? Aim.Current : null;
            bool show = t != null && t.Alive;
            tri.gameObject.SetActive(show);
            if (!show) return;
            var cam = Camera.main;
            float bob = Mathf.Sin(Time.unscaledTime * 4f) * 0.08f;
            tri.position = t.MarkerPoint + Vector3.up * bob;
            if (cam) tri.rotation = Quaternion.LookRotation(tri.position - cam.transform.position, Vector3.up);
        }

        static Mesh Triangle()
        {
            var m = new Mesh();
            float w = 0.22f, h = 0.3f;
            m.vertices = new[] { new Vector3(-w, h * 0.5f, 0), new Vector3(w, h * 0.5f, 0), new Vector3(0, -h * 0.5f, 0) };
            m.triangles = new[] { 0, 1, 2, 2, 1, 0 };
            m.normals = new[] { Vector3.back, Vector3.back, Vector3.back };
            m.RecalculateBounds();
            return m;
        }
    }
}
