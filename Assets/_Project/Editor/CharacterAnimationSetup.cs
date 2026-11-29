using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LuckyNumbers.PhysicsPrototype.Editor
{
    /// <summary>
    /// Configures Humanoid rig and animation loop import settings for Export_Unity assets,
    /// builds CharacterAnimatorController, and updates Gameplay.unity for the 2x character scale.
    /// </summary>
    [InitializeOnLoad]
    public static class CharacterAnimationSetup
    {
        private const string MergedModelPath = "Assets/_Project/Export_Unity/GJ_Character_Humanoid_Merged.fbx";
        private const string SplitModelPath = "Assets/_Project/Export_Unity/GJ_Character_Humanoid.fbx";
        private const string ResourceModelPath = "Assets/_Project/Resources/CharacterModel.fbx";
        private const string JoggingAnimPath = "Assets/_Project/Export_Unity/Animations/Anim_Jogging_Loop.fbx";
        private const string RunningAnimPath = "Assets/_Project/Export_Unity/Animations/Anim_Running_Loop.fbx";
        private const string IdleAnimPath = "Assets/_Project/Resources/CharacterIdle.anim";
        private const string ControllerPath = "Assets/_Project/Resources/CharacterAnimatorController.controller";
        private const string ScenePath = "Assets/_Project/Scenes/Gameplay.unity";
        private const string LogPath = "Logs/CharacterAnimationSetup.log";
        private const string SetupVersionPrefKey = "LuckyNumbers_CharAnimSetupVersion";
        private const int CurrentSetupVersion = 2;

        static CharacterAnimationSetup()
        {
            EditorApplication.delayCall += EnsureSetupIfNeeded;
        }

        private static void EnsureSetupIfNeeded()
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath) != null &&
                EditorPrefs.GetInt(SetupVersionPrefKey, 0) >= CurrentSetupVersion)
            {
                return;
            }

            SetupAndVerify();
        }

        private static bool NeedsWeightReimport()
        {
            return EditorPrefs.GetInt(SetupVersionPrefKey, 0) < CurrentSetupVersion;
        }

        [MenuItem("Prototype/Setup Character Animations")]
        public static void SetupAndVerify()
        {
            StringBuilder log = new StringBuilder();
            try
            {
                log.AppendLine($"Started at {DateTime.Now:O}");
                ConfigureHumanoidModel(MergedModelPath, log);
                ConfigureHumanoidModel(SplitModelPath, log);
                ConfigureHumanoidModel(ResourceModelPath, log);

                AnimationClip jogClip = ConfigureLoopingHumanoidAnimation(JoggingAnimPath, "Jogging_Loop", log);
                AnimationClip runClip = ConfigureLoopingHumanoidAnimation(RunningAnimPath, "Running_Loop", log);
                if (jogClip == null || runClip == null)
                {
                    throw new InvalidOperationException(
                        $"[CharacterAnimationSetup] Failed to load animation clips. jogClip={jogClip}, runClip={runClip}");
                }

                AnimationClip idleClip = CreateOrUpdateIdleClip(log);
                AnimatorController controller = CreateOrUpdateAnimatorController(idleClip, jogClip, runClip, log);

                UpdateGameplayScene(controller, log);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();

                VerifyCharacterSetup(controller, log);
                EditorPrefs.SetInt(SetupVersionPrefKey, CurrentSetupVersion);
                log.AppendLine("[CharacterAnimationSetup] Setup and verification completed successfully.");
                Debug.Log("[CharacterAnimationSetup] Setup and verification completed successfully.");
            }
            catch (Exception ex)
            {
                log.AppendLine($"ERROR: {ex}");
                Debug.LogException(ex);
                throw;
            }
            finally
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(LogPath) ?? "Logs");
                    File.WriteAllText(LogPath, log.ToString());
                }
                catch { }
            }
        }

        private static void ConfigureHumanoidModel(string assetPath, StringBuilder log)
        {
            ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
            if (importer == null)
            {
                log.AppendLine($"WARN: ModelImporter not found at {assetPath}");
                return;
            }

            bool changed = false;
            if (importer.animationType != ModelImporterAnimationType.Human)
            {
                importer.animationType = ModelImporterAnimationType.Human;
                changed = true;
            }
            if (importer.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
            {
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                changed = true;
            }
            if (!importer.importAnimation)
            {
                importer.importAnimation = true;
                changed = true;
            }
            if (importer.optimizeBones)
            {
                importer.optimizeBones = false;
                changed = true;
            }

            if (changed || NeedsWeightReimport())
            {
                importer.SaveAndReimport();
            }

            Avatar avatar = LoadAvatarAtPath(assetPath);
            if (avatar == null || !avatar.isHuman)
            {
                ApplyExplicitHumanDescription(assetPath, importer, log);
                avatar = LoadAvatarAtPath(assetPath);
            }

            log.AppendLine($"Model '{assetPath}' Avatar valid={avatar != null && avatar.isValid}, human={avatar != null && avatar.isHuman}");
        }

        private static void ApplyExplicitHumanDescription(string assetPath, ModelImporter importer, StringBuilder log)
        {
            GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            if (root == null) return;

            Transform[] allTransforms = root.GetComponentsInChildren<Transform>(true);
            var nameToTransform = new Dictionary<string, Transform>(StringComparer.OrdinalIgnoreCase);
            var hierarchyNames = new List<string>(allTransforms.Length);

            foreach (Transform t in allTransforms)
            {
                hierarchyNames.Add(t.name);
                if (!nameToTransform.ContainsKey(t.name))
                {
                    nameToTransform[t.name] = t;
                }
                int colon = t.name.LastIndexOf(':');
                if (colon >= 0 && colon + 1 < t.name.Length)
                {
                    string stripped = t.name.Substring(colon + 1);
                    if (!nameToTransform.ContainsKey(stripped))
                    {
                        nameToTransform[stripped] = t;
                    }
                }
            }

            log.AppendLine($"Hierarchy for '{assetPath}': {string.Join(", ", hierarchyNames)}");

            var aliases = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
            {
                { "LeftUpperArm", new[] { "LeftUpperArm", "LeftArm", "UpperArm_L", "L_UpperArm" } },
                { "RightUpperArm", new[] { "RightUpperArm", "RightArm", "UpperArm_R", "R_UpperArm" } },
                { "LeftLowerArm", new[] { "LeftLowerArm", "LeftForeArm", "LowerArm_L", "L_LowerArm" } },
                { "RightLowerArm", new[] { "RightLowerArm", "RightForeArm", "LowerArm_R", "R_LowerArm" } },
                { "LeftUpperLeg", new[] { "LeftUpperLeg", "LeftUpLeg", "UpperLeg_L", "L_UpperLeg" } },
                { "RightUpperLeg", new[] { "RightUpperLeg", "RightUpLeg", "UpperLeg_R", "R_UpperLeg" } },
                { "LeftLowerLeg", new[] { "LeftLowerLeg", "LeftLeg", "LowerLeg_L", "L_LowerLeg" } },
                { "RightLowerLeg", new[] { "RightLowerLeg", "RightLeg", "LowerLeg_R", "R_LowerLeg" } },
                { "LeftToes", new[] { "LeftToes", "LeftToeBase", "Toes_L", "L_Toes" } },
                { "RightToes", new[] { "RightToes", "RightToeBase", "Toes_R", "R_Toes" } },
            };

            var humanBones = new List<HumanBone>();
            foreach (string humanName in HumanTrait.BoneName)
            {
                Transform matched = null;
                if (aliases.TryGetValue(humanName, out string[] candidates))
                {
                    foreach (string cand in candidates)
                    {
                        if (nameToTransform.TryGetValue(cand, out matched)) break;
                    }
                }
                else
                {
                    nameToTransform.TryGetValue(humanName, out matched);
                }

                if (matched != null)
                {
                    humanBones.Add(new HumanBone
                    {
                        boneName = matched.name,
                        humanName = humanName,
                        limit = new HumanLimit { useDefaultValues = true }
                    });
                }
            }

            var skeletonBones = new List<SkeletonBone>(allTransforms.Length);
            foreach (Transform t in allTransforms)
            {
                skeletonBones.Add(new SkeletonBone
                {
                    name = t.name,
                    position = t.localPosition,
                    rotation = t.localRotation,
                    scale = t.localScale
                });
            }

            HumanDescription desc = importer.humanDescription;
            desc.human = humanBones.ToArray();
            desc.skeleton = skeletonBones.ToArray();
            importer.humanDescription = desc;
            importer.SaveAndReimport();
            log.AppendLine($"Applied explicit HumanDescription to '{assetPath}' with {humanBones.Count} human bones and {skeletonBones.Count} skeleton bones.");
        }

        private static AnimationClip ConfigureLoopingHumanoidAnimation(string assetPath, string desiredClipName, StringBuilder log)
        {
            ModelImporter importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
            if (importer == null)
            {
                log.AppendLine($"ERROR: ModelImporter not found at {assetPath}");
                return null;
            }

            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.importAnimation = true;

            ModelImporterClipAnimation[] clips = importer.clipAnimations;
            if (clips == null || clips.Length == 0)
            {
                clips = importer.defaultClipAnimations;
            }

            if (clips == null || clips.Length == 0)
            {
                importer.SaveAndReimport();
                clips = importer.defaultClipAnimations;
            }

            for (int i = 0; i < clips.Length; i++)
            {
                if (i == 0 && !string.IsNullOrEmpty(desiredClipName))
                {
                    clips[i].name = desiredClipName;
                }
                clips[i].loopTime = true;
                clips[i].loopPose = true;
                clips[i].lockRootRotation = true;
                clips[i].lockRootHeightY = true;
                clips[i].lockRootPositionXZ = true;
                clips[i].keepOriginalOrientation = true;
                clips[i].keepOriginalPositionY = true;
                clips[i].keepOriginalPositionXZ = true;
            }

            importer.clipAnimations = clips;
            importer.SaveAndReimport();

            AnimationClip result = LoadPrimaryAnimationClip(assetPath);
            log.AppendLine(result != null
                ? $"Clip '{result.name}' from '{assetPath}': length={result.length:F3}s, isLooping={result.isLooping}, isHumanMotion={result.isHumanMotion}"
                : $"ERROR: No primary AnimationClip found in '{assetPath}'");
            return result;
        }

        private static AnimationClip CreateOrUpdateIdleClip(StringBuilder log)
        {
            GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ResourceModelPath)
                ?? AssetDatabase.LoadAssetAtPath<GameObject>(MergedModelPath);
            if (modelAsset == null)
            {
                throw new InvalidOperationException("[CharacterAnimationSetup] CharacterModel asset not found.");
            }

            GameObject tempInstance = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
            try
            {
                Animator animator = tempInstance.GetComponent<Animator>() ?? tempInstance.GetComponentInChildren<Animator>(true);
                if (animator == null)
                {
                    throw new InvalidOperationException("[CharacterAnimationSetup] CharacterModel has no Animator component.");
                }
                if (animator.avatar == null)
                {
                    animator.avatar = LoadAvatarAtPath(ResourceModelPath) ?? LoadAvatarAtPath(MergedModelPath);
                }
                if (animator.avatar == null || !animator.avatar.isValid || !animator.avatar.isHuman)
                {
                    throw new InvalidOperationException($"[CharacterAnimationSetup] CharacterModel Avatar invalid: avatar={animator.avatar}, isValid={animator.avatar?.isValid}, isHuman={animator.avatar?.isHuman}");
                }

                HumanPoseHandler poseHandler = new HumanPoseHandler(animator.avatar, animator.transform);
                HumanPose restPose = new HumanPose();
                poseHandler.GetHumanPose(ref restPose);
                poseHandler.Dispose();

                AnimationClip idleClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(IdleAnimPath);
                if (idleClip == null)
                {
                    idleClip = new AnimationClip();
                    AssetDatabase.CreateAsset(idleClip, IdleAnimPath);
                }
                else
                {
                    idleClip.ClearCurves();
                }

                idleClip.name = "CharacterIdle";
                const float duration = 2.4f;

                idleClip.SetCurve("", typeof(Animator), "RootT.x", AnimationCurve.Constant(0f, duration, restPose.bodyPosition.x));
                idleClip.SetCurve("", typeof(Animator), "RootT.y", AnimationCurve.Constant(0f, duration, restPose.bodyPosition.y));
                idleClip.SetCurve("", typeof(Animator), "RootT.z", AnimationCurve.Constant(0f, duration, restPose.bodyPosition.z));

                idleClip.SetCurve("", typeof(Animator), "RootQ.x", AnimationCurve.Constant(0f, duration, restPose.bodyRotation.x));
                idleClip.SetCurve("", typeof(Animator), "RootQ.y", AnimationCurve.Constant(0f, duration, restPose.bodyRotation.y));
                idleClip.SetCurve("", typeof(Animator), "RootQ.z", AnimationCurve.Constant(0f, duration, restPose.bodyRotation.z));
                idleClip.SetCurve("", typeof(Animator), "RootQ.w", AnimationCurve.Constant(0f, duration, restPose.bodyRotation.w));

                for (int i = 0; i < HumanTrait.MuscleCount; i++)
                {
                    string muscleName = HumanTrait.MuscleName[i];
                    float val = restPose.muscles[i];
                    AnimationCurve curve;
                    if (muscleName == "Chest Front-Back")
                    {
                        curve = new AnimationCurve(
                            new Keyframe(0f, val),
                            new Keyframe(duration * 0.5f, val + 0.035f),
                            new Keyframe(duration, val));
                    }
                    else
                    {
                        curve = AnimationCurve.Constant(0f, duration, val);
                    }
                    idleClip.SetCurve("", typeof(Animator), muscleName, curve);
                }

                AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(idleClip);
                settings.loopTime = true;
                settings.loopBlend = true;
                settings.keepOriginalOrientation = true;
                settings.keepOriginalPositionY = true;
                settings.keepOriginalPositionXZ = true;
                settings.loopBlendOrientation = true;
                settings.loopBlendPositionY = true;
                settings.loopBlendPositionXZ = true;
                AnimationUtility.SetAnimationClipSettings(idleClip, settings);

                EditorUtility.SetDirty(idleClip);
                log.AppendLine($"Created/updated '{IdleAnimPath}' (bodyPosY={restPose.bodyPosition.y:F3}, length={duration}s)");
                return idleClip;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempInstance);
            }
        }

        private static AnimatorController CreateOrUpdateAnimatorController(
            AnimationClip idleClip,
            AnimationClip jogClip,
            AnimationClip runClip,
            StringBuilder log)
        {
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
            {
                AssetDatabase.DeleteAsset(ControllerPath);
            }

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);

            AnimatorState locomotionState = controller.CreateBlendTreeInController("Locomotion", out BlendTree blendTree, 0);
            blendTree.name = "LocomotionBlendTree";
            blendTree.blendType = BlendTreeType.Simple1D;
            blendTree.blendParameter = "Speed";
            blendTree.useAutomaticThresholds = false;

            blendTree.AddChild(idleClip, 0.0f);
            blendTree.AddChild(jogClip, 0.5f);
            blendTree.AddChild(runClip, 1.0f);

            locomotionState.speed = 1.0f;

            EditorUtility.SetDirty(blendTree);
            EditorUtility.SetDirty(controller);
            log.AppendLine($"Created AnimatorController '{ControllerPath}' with Idle, Jogging_Loop, Running_Loop.");
            return controller;
        }

        private static void UpdateGameplayScene(AnimatorController controller, StringBuilder log)
        {
            Scene activeScene = SceneManager.GetActiveScene();
            bool wasActiveGameplay = string.Equals(activeScene.path, ScenePath, StringComparison.OrdinalIgnoreCase);
            bool wasAlreadyDirty = wasActiveGameplay && activeScene.isDirty;

            if (!wasActiveGameplay)
            {
                if (!Application.isBatchMode && activeScene.isDirty)
                {
                    log.AppendLine("WARN: Active scene has unsaved changes; skipping automatic Gameplay.unity update.");
                    return;
                }
                activeScene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }

            GameObject player = GameObject.Find("Player");
            if (player == null)
            {
                log.AppendLine("WARN: Player GameObject not found in Gameplay.unity.");
                return;
            }

            CapsuleCollider col = player.GetComponent<CapsuleCollider>();
            if (col != null)
            {
                col.radius = 1.0f;
                col.height = 4.0f;
                EditorUtility.SetDirty(col);
            }

            IcosahedronGenerator icoGen = UnityEngine.Object.FindFirstObjectByType<IcosahedronGenerator>();
            float floorY = (icoGen != null) ? -icoGen.FaceCenterDistance : -6.0460904f;
            Vector3 pos = player.transform.position;
            pos.y = floorY + 2.05f;
            player.transform.position = pos;
            EditorUtility.SetDirty(player.transform);

            PlayerController pc = player.GetComponent<PlayerController>();
            if (pc != null)
            {
                SerializedObject pcSo = new SerializedObject(pc);
                SerializedProperty scaleProp = pcSo.FindProperty("_characterScale");
                if (scaleProp != null) scaleProp.floatValue = 2.0f;
                SerializedProperty animProp = pcSo.FindProperty("_animatorController");
                if (animProp != null) animProp.objectReferenceValue = controller;
                pcSo.ApplyModifiedProperties();
                EditorUtility.SetDirty(pc);
            }

            Transform existingModel = player.transform.Find("CharacterModel");
            if (existingModel != null)
            {
                existingModel.localPosition = new Vector3(0f, -2.0f, 0f);
                existingModel.localScale = new Vector3(2f, 2f, 2f);
                Animator anim = existingModel.GetComponent<Animator>() ?? existingModel.GetComponentInChildren<Animator>(true);
                if (anim != null)
                {
                    anim.enabled = true;
                    anim.applyRootMotion = false;
                    anim.runtimeAnimatorController = controller;
                    EditorUtility.SetDirty(anim);
                }
                EditorUtility.SetDirty(existingModel);
            }

            EditorSceneManager.MarkSceneDirty(activeScene);
            if (!wasAlreadyDirty)
            {
                EditorSceneManager.SaveScene(activeScene);
            }
            log.AppendLine($"Updated Gameplay.unity Player positionY={pos.y:F4}, capsule=(r=1, h=4), scale=2.");
        }

        private static void VerifyCharacterSetup(AnimatorController controller, StringBuilder log)
        {
            GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(ResourceModelPath);
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
            Mesh baked = new Mesh();
            try
            {
                instance.transform.position = Vector3.zero;
                instance.transform.localScale = new Vector3(2f, 2f, 2f);
                Animator anim = instance.GetComponent<Animator>() ?? instance.GetComponentInChildren<Animator>(true);
                SkinnedMeshRenderer smr = instance.GetComponentInChildren<SkinnedMeshRenderer>(true);
                anim.enabled = true;
                anim.applyRootMotion = false;
                anim.runtimeAnimatorController = controller;
                anim.Rebind();

                float[] testSpeeds = { 0.0f, 0.5f, 1.0f };
                foreach (float speed in testSpeeds)
                {
                    anim.SetFloat("Speed", speed);
                    anim.Play("Locomotion", 0, 0.25f);
                    anim.Update(0f);
                    anim.Update(0.05f);

                    Transform hips = anim.GetBoneTransform(HumanBodyBones.Hips);
                    Transform leftFoot = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
                    Transform leftHand = anim.GetBoneTransform(HumanBodyBones.LeftHand);
                    Transform rightHand = anim.GetBoneTransform(HumanBodyBones.RightHand);
                    Transform head = anim.GetBoneTransform(HumanBodyBones.Head);

                    string boundsStr = "";
                    if (smr != null)
                    {
                        smr.BakeMesh(baked);
                        boundsStr = $", bakedSize={baked.bounds.size}";
                    }

                    log.AppendLine(
                        $"Verify Speed={speed:F1} -> hipsY={(hips != null ? hips.position.y : -1f):F3}, leftFootY={(leftFoot != null ? leftFoot.position.y : -1f):F3}, headY={(head != null ? head.position.y : -1f):F3}, leftHand={(leftHand != null ? leftHand.position.ToString("F2") : "null")}, rightHand={(rightHand != null ? rightHand.position.ToString("F2") : "null")}{boundsStr}");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(baked);
                UnityEngine.Object.DestroyImmediate(instance);
            }
        }

        private static Avatar LoadAvatarAtPath(string assetPath)
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            for (int i = 0; i < assets.Length; i++)
            {
                if (assets[i] is Avatar avatar)
                {
                    return avatar;
                }
            }
            return null;
        }

        private static AnimationClip LoadPrimaryAnimationClip(string assetPath)
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            for (int i = 0; i < assets.Length; i++)
            {
                if (assets[i] is AnimationClip clip && !clip.name.StartsWith("__preview__", StringComparison.Ordinal))
                {
                    return clip;
                }
            }
            return null;
        }
    }
}
