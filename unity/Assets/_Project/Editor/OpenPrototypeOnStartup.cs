using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace Nendo.EditorTools
{
    /// <summary>
    /// Unity Hub からエディターで開いたとき、空のシーンなら試作のシーンを開く。
    /// メニュー「ねんど職人 > 試作のシーンを開く」からも開ける。
    /// </summary>
    [InitializeOnLoad]
    public static class OpenPrototypeOnStartup
    {
        static OpenPrototypeOnStartup()
        {
            if (UnityEditorInternal.InternalEditorUtility.inBatchMode) return;
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) return;
                var active = SceneManager.GetActiveScene();
                bool empty = string.IsNullOrEmpty(active.path) && !active.isDirty;
                if (empty && System.IO.File.Exists(ProjectSetup.PrototypeScene))
                    EditorSceneManager.OpenScene(ProjectSetup.PrototypeScene);
            };
        }

        [MenuItem("ねんど職人/試作のシーンを開く")]
        static void Open()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ProjectSetup.PrototypeScene);
        }
    }
}
