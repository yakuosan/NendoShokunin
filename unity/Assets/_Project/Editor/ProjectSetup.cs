using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Nendo.EditorTools
{
    /// <summary>
    /// プロジェクトの設定をコードで決める（T-001〜T-003）。何度流しても同じ結果になる。
    /// tools/unity.sh -quit -executeMethod Nendo.EditorTools.ProjectSetup.Apply
    /// </summary>
    public static class ProjectSetup
    {
        const string SettingsDir = "Assets/_Project/Settings";
        const string PipelinePath = SettingsDir + "/URP_Pipeline.asset";
        const string RendererPath = SettingsDir + "/URP_Renderer.asset";
        public const string PrototypeScene = "Assets/_Project/Scenes/Prototype.unity";

        public static void Apply()
        {
            Directory.CreateDirectory(SettingsDir);
            Directory.CreateDirectory("Assets/_Project/Scenes");
            SetupPipeline();
            SetupPlayer();
            SetupPhysicsAndTime();
            SetupInputHandling();
            EnsureMaterials();
            EnsurePrototypeScene();
            AssetDatabase.SaveAssets();
            Debug.Log("[ProjectSetup] done");
        }

        static void SetupPipeline()
        {
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (renderer == null)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, RendererPath);
            }
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (pipeline == null)
            {
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline, PipelinePath);
            }
            // WebGL 向けの軽い設定（設計 8.2）
            pipeline.supportsHDR = false;
            pipeline.msaaSampleCount = 1; // WebGL で invalidateFramebuffer の警告が大量に出るため、MSAA は切る
            pipeline.shadowDistance = 40f;
            pipeline.shadowCascadeCount = 1;
            pipeline.renderScale = 1f;
            // SRP Batcher は切る。Nendo/Triplanar は影のパスを URP の Lit から借りていて、質感のデータの並びが違うため、
            // SRP Batcher が入っていると色がおかしくなる（T-101 で確かめた）。描く数が少ないので、速さへの影響は小さい
            pipeline.useSRPBatcher = false;
            EditorUtility.SetDirty(pipeline);

            GraphicsSettings.defaultRenderPipeline = pipeline;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = pipeline;
            }
            QualitySettings.SetQualityLevel(current, false);
        }

        static void SetupPlayer()
        {
            PlayerSettings.companyName = "NendoShokunin";
            PlayerSettings.productName = "ねんど職人";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.runInBackground = true;
            PlayerSettings.defaultWebScreenWidth = 1920;
            PlayerSettings.defaultWebScreenHeight = 1080;
            // unityroom：Gzip、Decompression Fallback は使わない（R-TECH-02）
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = false;
            // 前のビルドの読み込みの控えで落ちないよう、ファイル名にハッシュを付ける
            PlayerSettings.WebGL.nameFilesAsHashes = true;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.SetManagedStrippingLevel(BuildTargetGroup.WebGL, ManagedStrippingLevel.Low);
        }

        static void SetupPhysicsAndTime()
        {
            // 固定ステップ 0.02秒、物理は自分のループで進める（R-TECH-04、設計 10）
            Time.fixedDeltaTime = 0.02f;
            Physics.simulationMode = SimulationMode.Script;
            var dyn = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/DynamicsManager.asset");
            if (dyn.Length > 0)
            {
                var so = new SerializedObject(dyn[0]);
                var p = so.FindProperty("m_EnableEnhancedDeterminism");
                if (p != null) { p.boolValue = true; so.ApplyModifiedPropertiesWithoutUndo(); }
            }
        }

        static void SetupInputHandling()
        {
            // 入力は Input System だけを使う（1 = 新しい方だけ）
            var ps = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (ps.Length == 0) return;
            var so = new SerializedObject(ps[0]);
            var p = so.FindProperty("activeInputHandler");
            if (p != null) { p.intValue = 1; so.ApplyModifiedPropertiesWithoutUndo(); }
        }

        /// <summary>試作で使う質感（実行中に Shader.Find すると、ビルドでシェーダーが消えるため、アセットにしておく）。</summary>
        static void EnsureMaterials()
        {
            const string path = "Assets/_Project/Resources/Mat_Grey.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(path) == null)
            {
                var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                m.SetFloat("_Smoothness", 0.2f);
                AssetDatabase.CreateAsset(m, path);
            }
            // 粒（T-015）。頂点の色を使う、光の影響を受けない半透明
            const string ppath = "Assets/_Project/Resources/Mat_Particle.mat";
            if (AssetDatabase.LoadAssetAtPath<Material>(ppath) == null)
            {
                var pm = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                pm.SetFloat("_Surface", 1f);   // 半透明
                pm.SetFloat("_Blend", 0f);     // アルファ
                pm.SetOverrideTag("RenderType", "Transparent");
                pm.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                pm.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                pm.SetInt("_ZWrite", 0);
                pm.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                pm.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                AssetDatabase.CreateAsset(pm, ppath);
            }
        }

        static void EnsurePrototypeScene()
        {
            var scene = File.Exists(PrototypeScene)
                ? EditorSceneManager.OpenScene(PrototypeScene, OpenSceneMode.Single)
                : EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            if (Object.FindObjectOfType<Nendo.Game.PrototypeBootstrap>() == null)
            {
                new GameObject("Bootstrap").AddComponent<Nendo.Game.PrototypeBootstrap>();
            }
            EditorSceneManager.SaveScene(scene, PrototypeScene);
            // 村の場面（T-106）を先頭に、試作の場面はうしろに置く
            var list = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (!list.Exists(x => x.path == PrototypeScene)) list.Add(new EditorBuildSettingsScene(PrototypeScene, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
