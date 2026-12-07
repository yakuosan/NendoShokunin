using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Nendo.EditorTools
{
    /// <summary>
    /// 主人公の動きの仕組み（Animator）とプレハブを作る（T-102）。
    /// tools/unity.sh -quit -executeMethod Nendo.EditorTools.HeroAssets.Build
    /// </summary>
    public static class HeroAssets
    {
        const string Fbx = "Assets/_Project/Art/Models/Hero_A_Rig.fbx";
        const string Dir = "Assets/_Project/Resources/Hero";
        public const string ControllerPath = Dir + "/HeroAnimator.controller";
        public const string PrefabPath = Dir + "/Hero_A.prefab";

        public static void Build()
        {
            Directory.CreateDirectory(Dir);
            AssetDatabase.ImportAsset(Fbx, ImportAssetOptions.ForceUpdate);
            var clips = AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToArray();
            AnimationClip Clip(string n) => clips.FirstOrDefault(c => c.name == n || c.name.EndsWith("|" + n));
            foreach (var c in clips) Debug.Log($"[HeroAssets] clip {c.name} {c.length:F2}s loop {c.isLooping}");

            AssetDatabase.DeleteAsset(ControllerPath);
            var ac = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ac.AddParameter("Knead", AnimatorControllerParameterType.Bool);
            ac.AddParameter("Swing", AnimatorControllerParameterType.Trigger);
            ac.AddParameter("Throw", AnimatorControllerParameterType.Trigger);
            ac.AddParameter("Hurt", AnimatorControllerParameterType.Trigger);
            ac.AddParameter("ActionSpeed", AnimatorControllerParameterType.Float);
            var sm = ac.layers[0].stateMachine;

            // 立つ ⇄ 走る（速さでまぜる）
            var loco = ac.CreateBlendTreeInController("Locomotion", out var tree, 0);
            tree.blendParameter = "Speed";
            tree.AddChild(Clip("Idle"), 0f);
            tree.AddChild(Clip("Run"), 1f);
            sm.defaultState = loco;

            AnimatorState Add(string name, string clip, bool speedParam)
            {
                var s = sm.AddState(name);
                s.motion = Clip(clip);
                if (speedParam) { s.speedParameterActive = true; s.speedParameter = "ActionSpeed"; }
                return s;
            }
            var knead = Add("Knead", "Knead", false);
            var swing = Add("Swing", "Swing", true);
            var thr = Add("Throw", "Throw", true);
            var hurt = Add("Hurt", "Hurt", false);

            void FromAny(AnimatorState to, string trigger)
            {
                var t = sm.AddAnyStateTransition(to);
                t.AddCondition(AnimatorConditionMode.If, 0, trigger);
                t.duration = 0.05f;
                t.canTransitionToSelf = true;
            }
            void BackToLoco(AnimatorState from)
            {
                var t = from.AddTransition(loco);
                t.hasExitTime = true;
                t.exitTime = 0.95f;
                t.duration = 0.12f;
            }
            FromAny(swing, "Swing");
            FromAny(thr, "Throw");
            FromAny(hurt, "Hurt");
            BackToLoco(swing);
            BackToLoco(thr);
            BackToLoco(hurt);
            var toKnead = loco.AddTransition(knead);
            toKnead.AddCondition(AnimatorConditionMode.If, 0, "Knead");
            toKnead.duration = 0.1f;
            var fromKnead = knead.AddTransition(loco);
            fromKnead.AddCondition(AnimatorConditionMode.IfNot, 0, "Knead");
            fromKnead.duration = 0.1f;
            AssetDatabase.SaveAssets();

            // プレハブ：骨入りの書き出し（bake_space_transform なし）は、そのままで正面が Unity の +Z になる
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
            var root = new GameObject("Visual");
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
            inst.transform.SetParent(root.transform, false);
            inst.transform.localRotation = Quaternion.identity;
            var anim = inst.GetComponent<Animator>();
            if (anim == null) anim = inst.AddComponent<Animator>(); // Unity の部品は ?? で比べられない
            anim.runtimeAnimatorController = ac;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            Debug.Log("[HeroAssets] built " + PrefabPath);
        }
    }
}
