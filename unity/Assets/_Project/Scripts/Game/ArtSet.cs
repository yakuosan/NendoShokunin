using System.Collections.Generic;
using UnityEngine;

namespace Nendo.Game
{
    /// <summary>
    /// 場面を組み立てるときに使うモデルと質感の一覧（Resources/World/ArtSet）。
    /// エディタの手順（LookDev.EnsureArtSet）が、Art/Models と Resources/World から作る。
    /// </summary>
    [CreateAssetMenu(menuName = "Nendo/ArtSet")]
    public class ArtSet : ScriptableObject
    {
        [System.Serializable]
        public class Entry
        {
            public string name;
            public GameObject model;
        }

        public List<Entry> models = new List<Entry>();
        public Material terrain, water, grass, sky, stone, wood, glow;

        public GameObject Model(string name)
        {
            foreach (var e in models) if (e.name == name) return e.model;
            return null;
        }

        /// <summary>
        /// モデルを置く（見た目だけ。当たりは外す）。モデルの「水」（water__ の質感）は、動く水の質感に差しかえる。
        /// 書き出したモデルの前の面は +z を向くので、yaw で向きを決める。なければ null。
        /// </summary>
        public GameObject Place(string name, Transform parent, Vector3 pos, float yaw = 0f, Vector3? scale = null)
        {
            var prefab = Model(name);
            if (prefab == null) return null;
            var go = Object.Instantiate(prefab, parent, false);
            go.name = name;
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            if (scale.HasValue) go.transform.localScale = scale.Value;
            foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            if (water != null)
                foreach (var r in go.GetComponentsInChildren<Renderer>())
                {
                    var mats = r.sharedMaterials;
                    bool changed = false;
                    for (int i = 0; i < mats.Length; i++)
                        if (mats[i] != null && mats[i].name.StartsWith("water__")) { mats[i] = water; changed = true; }
                    if (changed) r.sharedMaterials = mats;
                }
            return go;
        }

        /// <summary>モデルの三角形の数（軽さの記録用）。</summary>
        public static int Triangles(GameObject go)
        {
            int n = 0;
            if (go == null) return 0;
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                for (int k = 0; k < mf.sharedMesh.subMeshCount; k++) n += (int)mf.sharedMesh.GetIndexCount(k) / 3;
            return n;
        }

        static ArtSet cached;
        public static ArtSet Load() => cached != null ? cached : cached = Resources.Load<ArtSet>("World/ArtSet");
    }
}
