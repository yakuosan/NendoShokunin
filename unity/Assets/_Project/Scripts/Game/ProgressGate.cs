using UnityEngine;

namespace Nendo.Game
{
    /// <summary>
    /// 地方の入口の「灰色の霧」（設計 7.1：地方の境目の霧、平面図の「1のあと」）。決まった色の泉を取り戻すまで通れない。
    /// 取り戻したとき（GameState.OnFountain、シミュレーションの中）に開くので、同じ入力なら同じステップで開く。
    /// </summary>
    public class ProgressGate : MonoBehaviour
    {
        public string NeedFountain;
        public bool Open { get; private set; }
        BoxCollider block;
        GameObject look;

        public static ProgressGate Spawn(Transform parent, Vector3 foot, Vector3 size, string needFountain)
        {
            var g = new GameObject("Gate_" + needFountain);
            g.transform.SetParent(parent, false);
            g.transform.position = foot;
            var gate = g.AddComponent<ProgressGate>();
            gate.NeedFountain = needFountain;
            gate.block = g.AddComponent<BoxCollider>();
            gate.block.size = size;
            gate.block.center = new Vector3(0, size.y * 0.5f, 0);
            // 見た目：うすい灰色の霧の板を何枚か重ねる
            var look = new GameObject("Fog");
            look.transform.SetParent(g.transform, false);
            for (int i = 0; i < 3; i++)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(q.GetComponent<Collider>());
                q.transform.SetParent(look.transform, false);
                q.transform.localPosition = new Vector3((i - 1) * 0.35f, size.y * 0.5f, 0);
                q.transform.localScale = new Vector3(0.1f, size.y, size.z);
                q.GetComponent<Renderer>().sharedMaterial = Greybox.Grey(0.78f - i * 0.06f);
            }
            gate.look = look;
            NavBake.Ignore(g);
            var gs = GameState.Instance;
            if (gs != null && gate.Satisfied(gs.Progress)) gate.SetOpen();
            return gate;
        }

        void OnEnable() => GameState.OnFountain += OnFountain;
        void OnDisable() => GameState.OnFountain -= OnFountain;

        void OnFountain(string id)
        {
            if (id == NeedFountain || (NeedFountain == All && GameState.Instance != null && Satisfied(GameState.Instance.Progress))) SetOpen();
        }

        /// <summary>"all"：色の泉を4つすべて取り戻したとき（火山への道、R-WORLD-02、T-204）。</summary>
        public const string All = "all";

        public bool Satisfied(Nendo.Core.GameProgress p) =>
            NeedFountain == All ? p.FountainCount >= Nendo.Core.GameProgress.TotalFountains : p.HasFountain(NeedFountain);

        public void SetOpen()
        {
            Open = true;
            if (block) block.enabled = false;
            if (look) look.SetActive(false);
        }
    }
}
