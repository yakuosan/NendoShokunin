using Nendo.Game;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Nendo.UI
{
    /// <summary>
    /// 場面ができるたびに、画面の部品（HUD・円形メニュー・スマホのボタン・吹き出し・タイトルとメニュー）を付ける（T-115）。
    /// 「タイトルへ」「続きから」で場面を作り直したときにも付くように、場面の読み込みのたびに呼ぶ。
    /// </summary>
    public static class UiAttach
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
            GameSettings.Changed -= UiKit.RefreshTexts;
            GameSettings.Changed += UiKit.RefreshTexts;
        }

        static void OnLoaded(Scene s, LoadSceneMode mode)
        {
            if (SimLoop.Instance == null || !(SimLoop.Instance.Source is LiveInput)) return;
            if (Object.FindObjectOfType<Hud>() != null) return;   // もう付いている
            Hud.AutoAttach();
            KneadMenu.AutoAttach();
            TouchControls.AutoAttach();
            SpeechBubbles.AutoAttach();
            GameScreens.AutoAttach();
            RotateOverlay.AutoAttach();
        }
    }
}
