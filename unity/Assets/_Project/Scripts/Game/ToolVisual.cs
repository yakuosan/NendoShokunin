using Nendo.Core;
using UnityEngine;

namespace Nendo.Game
{
    /// <summary>手に持っている道具の、仮の見た目（⑥ で粘土のモデルに置き換える）。振る動きも見せる。</summary>
    public class ToolVisual : MonoBehaviour
    {
        PlayerKnead knead;
        PlayerToolUse use;
        Transform pivot, current;
        string shownType;
        int shownSize = -1;

        void Start()
        {
            knead = GetComponent<PlayerKnead>();
            use = GetComponent<PlayerToolUse>();
            pivot = new GameObject("ToolPivot").transform;
            pivot.SetParent(transform, false);
            pivot.localPosition = new Vector3(0.38f, 0.75f, 0.1f);
        }

        void LateUpdate()
        {
            var held = knead != null ? knead.Held : null;
            string type = held?.type;
            int size = held?.size ?? -1;
            if (use != null && use.SwingProgress >= 0 && held == null) { type = use.SwingingType; size = shownSize; }
            if (type != shownType || size != shownSize) Rebuild(type, size);
            // 振る：後ろから前へ
            float p = use != null ? use.SwingProgress : -1f;
            float ang = p < 0 ? 10f : Mathf.Lerp(-110f, 70f, Mathf.SmoothStep(0, 1, p));
            pivot.localRotation = Quaternion.Euler(ang, 0, 0);
        }

        void Rebuild(string type, int size)
        {
            if (current) Destroy(current.gameObject);
            shownType = type;
            shownSize = size;
            if (type == null) return;
            var root = new GameObject(type).transform;
            root.SetParent(pivot, false);
            current = root;
            float k = 0.8f + 0.25f * size;
            var clayCol = new Color(0.6f, 0.58f, 0.55f);
            if (type == "hammer")
            {
                Part(PrimitiveType.Cylinder, root, new Vector3(0, 0.3f * k, 0), new Vector3(0.07f, 0.32f * k, 0.07f), new Color(0.66f, 0.45f, 0.29f));
                Part(PrimitiveType.Cube, root, new Vector3(0, 0.66f * k, 0), new Vector3(0.42f, 0.24f, 0.24f) * k, clayCol);
            }
            else if (type == "ball")
            {
                float r = (0.15f + 0.05f * size) * 2f;
                Part(PrimitiveType.Sphere, root, new Vector3(0, 0.1f, 0.15f), Vector3.one * r, new Color(0.65f, 0.47f, 0.35f));
            }
            else
            {
                Part(PrimitiveType.Cube, root, new Vector3(0, 0.3f, 0), new Vector3(0.2f, 0.6f, 0.2f) * k, clayCol);
            }
        }

        static void Part(PrimitiveType t, Transform parent, Vector3 pos, Vector3 scale, Color c)
        {
            var g = GameObject.CreatePrimitive(t);
            Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = scale;
            var m = Greybox.Grey(0.5f);
            m.color = c;
            g.GetComponent<Renderer>().sharedMaterial = m;
        }
    }
}
