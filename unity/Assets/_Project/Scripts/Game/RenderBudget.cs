using Nendo.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Nendo.Game
{
    /// <summary>
    /// 描く大きさを、画面の大きさと画質に合わせる（RenderRules、T-119）。画面の大きさが変わったら（全画面・回転）やり直す。
    /// エディターでは設定のファイルを書きかえてしまうので、ビルドのときだけ効かせる。
    /// </summary>
    public class RenderBudget : MonoBehaviour
    {
        int lastW, lastH;
        string lastQ;
        public static float CurrentScale { get; private set; } = 1f;

        void Update()
        {
            string q = SettingsRules.EffectiveQuality(GameSettings.Current.quality, Application.isMobilePlatform);
            if (Screen.width == lastW && Screen.height == lastH && q == lastQ) return;
            lastW = Screen.width; lastH = Screen.height; lastQ = q;
            CurrentScale = RenderRules.Scale(lastW, lastH, q);
#if !UNITY_EDITOR
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
            {
                urp.renderScale = CurrentScale;
                urp.shadowDistance = RenderRules.ShadowDistance(q);
            }
#endif
            Debug.Log($"[render] screen {lastW}x{lastH} quality {q} scale {CurrentScale:F2}");
        }
    }
}
