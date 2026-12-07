namespace Nendo.Core
{
    /// <summary>
    /// 型の並び（円形メニューの順。上から時計回り。設計 4.1、モックの「こねる」画面と同じ）。
    /// 8つ目までのうち、ばね・ブーメラン・おとり人形は隠れた型。
    /// </summary>
    public static class Molds
    {
        // SPEC-QUESTION: Q006 仕様書は「型は全部で8つ」だが、ふつうの型6つ＋隠れた型3つで9つになる。
        // 取りこぼしがないよう、円形メニューは9つ（40°ずつ）にしておく。
        public static readonly string[] Ring = { "ball", "hammer", "ladder", "board", "shield", "umbrella", "spring", "boomerang", "decoy" };
        public static float StepDeg => 360f / Ring.Length;

        /// <summary>はじめから持っている型（練習の広場、設計 7.2）。</summary>
        public static readonly string[] Starting = { "ball", "hammer" };

        public static int IndexOf(string id)
        {
            for (int i = 0; i < Ring.Length; i++) if (Ring[i] == id) return i;
            return -1;
        }
    }

    /// <summary>持っている道具（1つだけ、R-CLAY-06）。</summary>
    [System.Serializable]
    public class ToolInstance
    {
        public string type;
        public int size;      // 0=小 1=中 2=大
        public int usesLeft;  // -1 は回数でなく時間で崩れる
        public ToolInstance(string type, int size, int usesLeft) { this.type = type; this.size = size; this.usesLeft = usesLeft; }
    }
}
