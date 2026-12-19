using System;
using System.Collections.Generic;

namespace Nendo.Core
{
    /// <summary>
    /// 1ステップ分の入力（設計 10）。毎ステップ、本物の入力をこの形にしてから使う。
    /// 記録して再生すれば、同じ結果になる（R-TECH-04）。
    /// </summary>
    [Serializable]
    public struct InputFrame
    {
        public float moveX, moveY;     // -1〜1（カメラから見た向き）
        public float camYaw;           // カメラの向き（度）。視点の入力はここにまとめる
        public float camPitch;
        public float selX, selY;       // こねる中に動かした量（型を選ぶ）
        public int buttons;            // Buttons のビットの組み合わせ
        public int pick;               // 型を直接選ぶ（1〜9 = 円形メニューの順の番号。0 は選ばない）。PC の数字キー
        public int wheel;              // 型を順に選ぶ（+1 次、-1 前、0 なし）。PC のマウスのホイール

        public bool Has(Buttons b) => (buttons & (int)b) != 0;
    }

    [Flags]
    public enum Buttons
    {
        None = 0,
        Use = 1,
        Knead = 2,
        Jump = 4,
        Menu = 8,
    }

    /// <summary>入力の記録（JsonUtility で書き出せる形）。</summary>
    [Serializable]
    public class InputRecording
    {
        public int version = 1;
        public uint seed;
        public List<InputFrame> frames = new List<InputFrame>();
    }
}
