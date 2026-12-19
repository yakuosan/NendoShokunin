using UnityEngine;

namespace Nendo.Game
{
    /// <summary>
    /// 壊せる木の柵（練習の広場、設計 7.2「使う：柵を壊す」）。道具が当たると、ぺたんと壊れて通れるようになる。
    /// 自動の狙いの相手にはしない（敵ではないので）。
    /// </summary>
    public class BreakableFence : MonoBehaviour, IHittable
    {
        public bool Broken { get; private set; }
        public bool Alive => !Broken;
        Collider block;
        GameObject look;

        public void TakeHit(int damage, Vector3 from)
        {
            if (Broken) return;
            Broken = true;
            if (block) block.enabled = false;
            if (look) look.SetActive(false);
            Fx.RaiseDefeat(transform.position + Vector3.up * 0.6f);
        }

        /// <summary>演出なしで壊れた形にする（練習を終えたあと、続きから遊ぶとき）。</summary>
        public void SetBroken()
        {
            Broken = true;
            if (block) block.enabled = false;
            if (look) look.SetActive(false);
        }

        /// <summary>長さ length の柵。見た目は Fence のモデル（3m）、当たりは主人公が跳び越せない高さの箱。</summary>
        public static BreakableFence Spawn(Transform parent, Vector3 pos, float rotY, GameObject model)
        {
            var g = new GameObject("BreakableFence");
            NavBake.Ignore(g);   // 壊れる柵は、歩ける所に穴をあけない（壊れたあとも道がふさがらないように）
            g.transform.SetParent(parent, false);
            g.transform.position = pos;
            g.transform.rotation = Quaternion.Euler(0, rotY, 0);
            var f = g.AddComponent<BreakableFence>();
            var box = g.AddComponent<BoxCollider>();
            box.size = new Vector3(3f, 2.2f, 0.4f);     // ジャンプ（1.1m）で越えられない
            box.center = new Vector3(0, 1.1f, 0);
            f.block = box;
            if (model != null)
            {
                f.look = Object.Instantiate(model, g.transform, false);
                f.look.name = "Look";
            }
            else
            {
                f.look = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.Destroy(f.look.GetComponent<Collider>());
                f.look.transform.SetParent(g.transform, false);
                f.look.transform.localScale = new Vector3(3f, 1f, 0.15f);
                f.look.transform.localPosition = new Vector3(0, 0.5f, 0);
            }
            return f;
        }
    }
}
