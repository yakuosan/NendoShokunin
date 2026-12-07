using UnityEngine;

namespace Nendo.Game
{
    /// <summary>道具が当たるもの（敵、的、柵など）。</summary>
    public interface IHittable
    {
        /// <summary>当たった。from は当てた側の位置。</summary>
        void TakeHit(int damage, Vector3 from);
        bool Alive { get; }
    }

    /// <summary>的あての的（練習の広場、設計 7.2）。当たった数を数え、当たると少し揺れる。</summary>
    public class PracticeTarget : MonoBehaviour, ITargetable
    {
        public Vector3 AimPoint => transform.position;
        public Vector3 MarkerPoint => transform.position + Vector3.up * 1.4f;
        void OnEnable() => Targets.Add(this);
        void OnDisable() => Targets.Remove(this);
        public int Hits { get; private set; }
        public int DamageTaken { get; private set; }
        public bool Alive => true;
        float wobble;

        public void TakeHit(int damage, Vector3 from)
        {
            Hits++;
            DamageTaken += damage;
            wobble = 1f;
        }

        void Update()
        {
            if (wobble <= 0) return;
            wobble = Mathf.Max(0, wobble - Time.unscaledDeltaTime * 3f);
            transform.localRotation = Quaternion.Euler(Mathf.Sin(wobble * 30f) * 8f * wobble, 0, 0);
        }

        public static PracticeTarget Spawn(Transform parent, Vector3 pos)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            g.name = "Target";
            g.transform.SetParent(parent, false);
            g.transform.position = pos + Vector3.up * 0.9f;
            g.transform.localScale = new Vector3(0.8f, 0.9f, 0.8f);
            var m = Greybox.Grey(0.6f);
            m.color = new Color(0.85f, 0.4f, 0.35f);
            g.GetComponent<Renderer>().sharedMaterial = m;
            return g.AddComponent<PracticeTarget>();
        }
    }
}
