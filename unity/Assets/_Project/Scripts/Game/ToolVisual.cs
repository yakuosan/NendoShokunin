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
        bool onHand;   // 骨の手に持っているとき、振る動きは Animator に任せる
        string shownType;
        int shownSize = -1;

        void Start()
        {
            knead = GetComponent<PlayerKnead>();
            use = GetComponent<PlayerToolUse>();
            pivot = new GameObject("ToolPivot").transform;
            var hand = FindDeep(transform, "Hand.R");
            if (hand != null)
            {
                // 手の骨は、手首から指先の向き（Y）。道具の柄は、こぶしから前へ出す
                onHand = true;
                pivot.SetParent(hand, false);
                pivot.localPosition = new Vector3(0, 0.06f, 0);
                pivot.localRotation = Quaternion.Euler(90, 0, 0); // SPEC-QUESTION: Q014 手に持つ向き（見た目の調整）
            }
            else
            {
                pivot.SetParent(transform, false);
                pivot.localPosition = new Vector3(0.38f, 0.75f, 0.1f);
            }
        }

        void LateUpdate()
        {
            var held = knead != null ? knead.Held : null;
            string type = held?.type;
            int size = held?.size ?? -1;
            if (use != null && use.SwingProgress >= 0 && held == null) { type = use.SwingingType; size = shownSize; }
            if (type != shownType || size != shownSize) Rebuild(type, size);
            // 振る：後ろから前へ
            if (onHand) return;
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
            else if (type == "ladder")
            {
                // 小さくたたんだはしご（置くと長さ 2／3／4 m）
                foreach (float s in new[] { -0.12f, 0.12f })
                    Part(PrimitiveType.Cube, root, new Vector3(s, 0.35f * k, 0), new Vector3(0.05f, 0.7f * k, 0.05f), clayCol);
                for (int i = 0; i < 3; i++)
                    Part(PrimitiveType.Cube, root, new Vector3(0, (0.15f + 0.2f * i) * k, 0), new Vector3(0.24f, 0.04f, 0.04f), clayCol);
            }
            else if (type == "board")
            {
                Part(PrimitiveType.Cube, root, new Vector3(0, 0.35f * k, 0), new Vector3(0.32f, 0.7f * k, 0.06f), clayCol);
            }
            else if (type == "spring")
            {
                for (int i = 0; i < 4; i++)
                    Part(PrimitiveType.Cylinder, root, new Vector3(0, (0.1f + 0.08f * i) * k, 0.1f), new Vector3(0.22f, 0.02f, 0.22f) * k, clayCol);
            }
            else
            {
                Part(PrimitiveType.Cube, root, new Vector3(0, 0.3f, 0), new Vector3(0.2f, 0.6f, 0.2f) * k, clayCol);
            }
        }

        static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                var f = FindDeep(c, name);
                if (f != null) return f;
            }
            return null;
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
