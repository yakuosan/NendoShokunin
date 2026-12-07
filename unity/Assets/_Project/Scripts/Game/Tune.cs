using Nendo.Core;
using UnityEngine;

namespace Nendo.Game
{
    /// <summary>数値の表と文の表を読む（R-TECH-08, 09）。</summary>
    public static class Tune
    {
        static Tuning data;
        static TextTable text;

        public static Tuning Data
        {
            get
            {
                if (data == null) data = JsonUtility.FromJson<Tuning>(Resources.Load<TextAsset>("tuning").text);
                return data;
            }
        }

        public static TextTable Text
        {
            get
            {
                if (text == null) text = TextTable.Parse(Resources.Load<TextAsset>("text").text);
                return text;
            }
        }

        public static string T(string key) => Text.Get(key);
    }
}
