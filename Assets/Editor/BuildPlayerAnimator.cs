using System;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace LostKingdom.Editor
{
    /// <summary>Builds a Humanoid locomotion and interaction controller from imported Mixamo clips.</summary>
    public static class BuildPlayerAnimator
    {
        const string ClipFolder = "Assets/ExternalAssets/Character/Animations";
        const string OutputFolder = "Assets/ExternalAssets/Character";
        const string OutputPath = OutputFolder + "/MysticForestPlayer.controller";

        [MenuItem("LostKingdom/Build Mixamo Animator")]
        public static void Build()
        {
            EnsureFolder();
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(OutputPath)) AssetDatabase.DeleteAsset(OutputPath);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(OutputPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("IsGrounded", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Jump", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Collect", AnimatorControllerParameterType.Trigger);

            AnimationClip idle = FindClip("idle", "breathing");
            AnimationClip walk = FindClip("walk");
            AnimationClip run = FindClip("run", "jog");
            AnimationClip jump = FindClip("jump_start", "jump start", "jump");
            AnimationClip fall = FindClip("falling_idle", "falling idle", "fall");
            AnimationClip land = FindClip("landing", "land");
            AnimationClip collect = FindClip("interact", "pickup", "pick up", "collect");

            var root = controller.layers[0].stateMachine;
            var locomotion = root.AddState("Locomotion");
            var blend = new BlendTree { name = "Locomotion 1D", blendType = BlendTreeType.Simple1D, blendParameter = "Speed", useAutomaticThresholds = false };
            AssetDatabase.AddObjectToAsset(blend, controller);
            if (idle) blend.AddChild(idle, 0f);
            if (walk) blend.AddChild(walk, .5f);
            if (run) blend.AddChild(run, 1f);
            locomotion.motion = blend;
            root.defaultState = locomotion;

            AnimatorState jumpState = Add(root, "Jump_Start", jump);
            AnimatorState fallState = Add(root, "Falling_Idle", fall);
            AnimatorState landState = Add(root, "Landing", land);
            AnimatorState collectState = Add(root, "Interact_PickUp", collect);

            var anyJump = root.AddAnyStateTransition(jumpState); anyJump.AddCondition(AnimatorConditionMode.If, 0, "Jump"); anyJump.duration = .08f; anyJump.hasExitTime = false;
            var jumpToFall = jumpState.AddTransition(fallState); jumpToFall.hasExitTime = true; jumpToFall.exitTime = .85f; jumpToFall.duration = .12f;
            var fallToLand = fallState.AddTransition(landState); fallToLand.AddCondition(AnimatorConditionMode.If, 0, "IsGrounded"); fallToLand.hasExitTime = false; fallToLand.duration = .08f;
            var landToMove = landState.AddTransition(locomotion); landToMove.hasExitTime = true; landToMove.exitTime = .8f; landToMove.duration = .15f;
            var anyCollect = root.AddAnyStateTransition(collectState); anyCollect.AddCondition(AnimatorConditionMode.If, 0, "Collect"); anyCollect.duration = .12f; anyCollect.hasExitTime = false;
            var collectToMove = collectState.AddTransition(locomotion); collectToMove.hasExitTime = true; collectToMove.exitTime = .9f; collectToMove.duration = .18f;

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            Selection.activeObject = controller;
            Debug.Log("Mixamo Animator built at " + OutputPath + ". Place matching clips in " + ClipFolder + " and rerun to populate its states.");
        }

        static AnimatorState Add(AnimatorStateMachine root, string name, Motion motion)
        {
            var state = root.AddState(name);
            if (motion) state.motion = motion;
            return state;
        }

        static AnimationClip FindClip(params string[] hints)
        {
            string[] guids = AssetDatabase.FindAssets("t:AnimationClip", new[] { ClipFolder });
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var clips = AssetDatabase.LoadAllAssetsAtPath(path);
                foreach (var item in clips)
                {
                    var clip = item as AnimationClip;
                    if (!clip || clip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase)) continue;
                    string name = clip.name.Replace("_", " ").ToLowerInvariant();
                    foreach (string hint in hints) if (name.Contains(hint)) return clip;
                }
            }
            return null;
        }

        static void EnsureFolder()
        {
            if (!AssetDatabase.IsValidFolder("Assets/ExternalAssets")) AssetDatabase.CreateFolder("Assets", "ExternalAssets");
            if (!AssetDatabase.IsValidFolder("Assets/ExternalAssets/Character")) AssetDatabase.CreateFolder("Assets/ExternalAssets", "Character");
            if (!AssetDatabase.IsValidFolder(ClipFolder)) AssetDatabase.CreateFolder(OutputFolder, "Animations");
        }
    }
}
