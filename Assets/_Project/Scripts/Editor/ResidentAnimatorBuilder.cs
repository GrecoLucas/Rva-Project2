using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace ArcaneRestoration.EditorTools
{
    [InitializeOnLoad]
    static class ResidentAnimatorBuilder
    {
        const string k_Model = "Assets/_Project/Art/ThirdParty/Kenney/MiniCharacters/character-male-a.fbx";
        const string k_Controller = "Assets/_Project/Resources/Residents/ResidentAnimator.controller";
        static readonly string[] k_Looping = { "idle", "walk", "sprint", "sit" };

        static ResidentAnimatorBuilder()
        {
            EditorApplication.delayCall += () =>
            {
                if (!File.Exists(k_Controller) && File.Exists(k_Model))
                    Build();
                EnsureSittingState();
            };
        }

        [MenuItem("Arcane Restoration/Build Resident Animator")]
        static void Build()
        {
            MakeLoopsLoop();

            var clips = new Dictionary<string, AnimationClip>();
            foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(k_Model).OfType<AnimationClip>())
                if (!clip.name.StartsWith("__preview__"))
                    clips[ShortName(clip.name)] = clip;

            var idle = Find(clips, "idle");
            var walk = Find(clips, "walk");
            var pickUp = Find(clips, "pick-up");
            var cheer = Find(clips, "emote-yes");
            if (idle == null || walk == null)
            {
                Debug.LogError($"Resident animator: idle/walk clips not found in {k_Model}. Clips: {string.Join(", ", clips.Keys)}");
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(k_Controller));
            AssetDatabase.DeleteAsset(k_Controller);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(k_Controller);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("PickUp", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Cheer", AnimatorControllerParameterType.Trigger);

            var machine = controller.layers[0].stateMachine;
            var locomotion = controller.CreateBlendTreeInController("Locomotion", out var tree, 0);
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = "Speed";
            tree.useAutomaticThresholds = false;
            tree.AddChild(idle, 0f);
            tree.AddChild(walk, 1.3f);
            machine.defaultState = locomotion;

            AddAction(machine, locomotion, "PickUp", pickUp, "PickUp");
            AddAction(machine, locomotion, "Cheer", cheer, "Cheer");

            AssetDatabase.SaveAssets();
            EnsureSittingState();
            Debug.Log($"Resident animator built: {k_Controller}");
        }

        static void EnsureSittingState()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(k_Controller);
            if (controller == null || controller.parameters.Any(parameter => parameter.name == "Sitting"))
                return;
            var clip = AssetDatabase.LoadAllAssetsAtPath(k_Model).OfType<AnimationClip>()
                .FirstOrDefault(candidate => ShortName(candidate.name) == "sit");
            if (clip == null)
                return;
            MakeLoopsLoop();
            controller.AddParameter("Sitting", AnimatorControllerParameterType.Bool);
            var machine = controller.layers[0].stateMachine;
            var sit = machine.AddState("Sitting");
            sit.motion = clip;
            var enter = machine.AddAnyStateTransition(sit);
            enter.AddCondition(AnimatorConditionMode.If, 0f, "Sitting");
            enter.hasExitTime = false;
            enter.canTransitionToSelf = false;
            enter.duration = .25f;
            var leave = sit.AddTransition(machine.defaultState);
            leave.AddCondition(AnimatorConditionMode.IfNot, 0f, "Sitting");
            leave.hasExitTime = false;
            leave.duration = .25f;
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
        }

        static void AddAction(AnimatorStateMachine machine, AnimatorState back, string name, AnimationClip clip, string trigger)
        {
            if (clip == null)
            {
                Debug.LogWarning($"Resident animator: no clip for {name}, it is skipped.");
                return;
            }
            var state = machine.AddState(name);
            state.motion = clip;
            var enter = machine.AddAnyStateTransition(state);
            enter.AddCondition(AnimatorConditionMode.If, 0f, trigger);
            enter.canTransitionToSelf = false;
            enter.hasExitTime = false;
            enter.duration = 0.15f;
            var leave = state.AddTransition(back);
            leave.hasExitTime = true;
            leave.exitTime = 0.9f;
            leave.duration = 0.2f;
        }

        static void MakeLoopsLoop()
        {
            if (AssetImporter.GetAtPath(k_Model) is not ModelImporter importer)
                return;
            var clips = importer.clipAnimations;
            bool changed = false;
            if (clips == null || clips.Length == 0)
            {
                clips = importer.defaultClipAnimations;
                changed = true;
            }
            foreach (var clip in clips)
            {
                bool loop = k_Looping.Contains(ShortName(clip.name));
                if (clip.loopTime != loop)
                {
                    clip.loopTime = loop;
                    changed = true;
                }
            }
            if (!changed)
                return;
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
        }

        static AnimationClip Find(Dictionary<string, AnimationClip> clips, string name) =>
            clips.TryGetValue(name, out var clip) ? clip : null;

        static string ShortName(string name)
        {
            int bar = name.LastIndexOf('|');
            return (bar >= 0 ? name.Substring(bar + 1) : name).Trim().ToLowerInvariant();
        }
    }
}
