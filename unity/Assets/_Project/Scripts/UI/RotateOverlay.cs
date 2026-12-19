using Nendo.Game;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Nendo.UI
{
    /// <summary>
    /// 「横にしてね」（R-UI-07、T-117、UI の画面 S8）。スマホを縦に持っている間は、どの画面の上にも重ねて、ゲームを止める。
    /// 横にすると消えて、もとの画面に戻る（メニューは勝手に開かない：UI の質問 Q14 は未回答なので、いちばん単純に）。
    /// PC では、ウィンドウが縦長でも出さない（スマホのときだけ）。
    /// </summary>
    public class RotateOverlay : MonoBehaviour
    {
        /// <summary>テスト用：縦持ちかどうかを決める（null なら本物の画面の向き）。</summary>
        public static bool? ForcePortrait;
        /// <summary>テスト用：スマホとして扱う。</summary>
        public static bool ForceMobile;

        Canvas canvas;
        public bool Showing => canvas != null && canvas.enabled;

        public static bool IsPortrait() =>
            ForcePortrait ?? ((Application.isMobilePlatform || ForceMobile) && Screen.height > Screen.width);

        void Start()
        {
            canvas = UiKit.MakeCanvas(transform, "RotateCanvas", 200);
            canvas.gameObject.AddComponent<GraphicRaycaster>();   // 後ろを押せないように
            var root = canvas.transform;
            var dim = UiKit.Img(root, "Dim", null, Vector2.zero, Vector2.zero);
            dim.rectTransform.anchorMin = Vector2.zero;
            dim.rectTransform.anchorMax = Vector2.one;
            dim.color = new Color(0.16f, 0.12f, 0.09f, 0.85f);
            dim.raycastTarget = true;
            var card = UiKit.Group(root, "Card", new Vector2(0.5f, 0.5f), Vector2.zero);
            UiKit.Sliced(card, "Board", "plate_bubble", new Vector2(-250, 240), new Vector2(500, 480), 0.8f, new Vector4(24, 22, 0, 10));
            UiKit.Img(card, "Icon", "ui_rotate", new Vector2(0, 70), new Vector2(270, 222));
            var t = UiKit.Localize(UiKit.Text(card, "Text", "", 48, UiKit.Ink), "rotate.please");
            t.alignment = TextAlignmentOptions.Center;
            t.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            t.rectTransform.sizeDelta = new Vector2(430, 130);   // 縦の画面は狭い：英語は2行に折り返す
            t.enableWordWrapping = true;
            t.enableAutoSizing = true;
            t.fontSizeMin = 30;
            t.fontSizeMax = 48;
            t.rectTransform.anchoredPosition = new Vector2(0, -140);
            canvas.enabled = false;
        }

        void Update()
        {
            if (canvas == null) return;
            bool portrait = IsPortrait();
            if (canvas.enabled != portrait) canvas.enabled = portrait;
            GameFlow.SetBlocked(portrait);
        }

        void OnDestroy() => GameFlow.SetBlocked(false);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { ForcePortrait = null; ForceMobile = false; }

        public static void AutoAttach() => new GameObject("RotateOverlay").AddComponent<RotateOverlay>();
    }
}
