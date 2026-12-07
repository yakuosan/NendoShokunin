using UnityEngine;

namespace Nendo.Game
{
    /// <summary>
    /// 手ごたえの演出への知らせ（T-015、R-ART-04）。ゲームの中身はここに知らせるだけで、演出は見た目の側が受け取る。
    /// 演出はゲームの結果を変えない（ヒットストップも、ステップを遅らせるだけで、中身は同じ）。
    /// </summary>
    public static class Fx
    {
        public static System.Action<Vector3, float> Hit;        // 道具が当たった（場所、強さ 0〜1）
        public static System.Action<Vector3> Defeat;            // 敵がぺたんとつぶれた
        public static System.Action<Vector3, int> Scoop;        // 粘土をすくった（場所、量）
        public static System.Action<Vector3, float> Land;       // 主人公が着地した（場所、落ちる速さ）
        public static System.Action<Vector3> Hurt;              // 主人公が攻撃を受けた
        public static System.Action<Vector3> Made;              // 道具ができた
        public static System.Action<Vector3> Tumble;            // 主人公がぐにゃっと転んだ
        public static System.Action<Vector3> ColorReturn;       // 色の泉を取り戻した（紙吹雪）

        public static void RaiseColorReturn(Vector3 p)
        {
            SimLoop.Instance?.HitStop(0.12f);
            ColorReturn?.Invoke(p);
        }

        // 演出の強さ（見た目だけ。SPEC-QUESTION: Q013 仕様にない。仮の値）
        public const float HitStopBase = 0.05f;      // 当たったときに止める時間（現実の秒）
        public const float HitStopPerSize = 0.025f;  // 大きい道具ほど長く
        public const float DefeatStop = 0.09f;

        public static void RaiseHit(Vector3 p, int size)
        {
            SimLoop.Instance?.HitStop(HitStopBase + HitStopPerSize * size);
            Hit?.Invoke(p, Mathf.Clamp01(0.35f + 0.3f * size));
        }

        public static void RaiseDefeat(Vector3 p)
        {
            SimLoop.Instance?.HitStop(DefeatStop);
            Defeat?.Invoke(p);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Hit = null; Defeat = null; Scoop = null; Land = null; Hurt = null; Made = null; Tumble = null; ColorReturn = null; }
    }
}
