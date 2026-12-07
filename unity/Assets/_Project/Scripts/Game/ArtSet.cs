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

        static ArtSet cached;
        public static ArtSet Load() => cached != null ? cached : cached = Resources.Load<ArtSet>("World/ArtSet");
    }
}
