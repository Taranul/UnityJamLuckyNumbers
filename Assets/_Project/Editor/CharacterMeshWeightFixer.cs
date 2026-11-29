using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace LuckyNumbers.PhysicsPrototype.Editor
{
    /// <summary>
    /// Repairs mirrored Blender skin weights on the character FBX imports where left-arm vertices
    /// were accidentally weighted to right-arm bones.
    /// </summary>
    public class CharacterMeshWeightFixer : AssetPostprocessor
    {
        private static readonly Dictionary<string, string> RightToLeftBoneMap = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "RightShoulder", "LeftShoulder" },
            { "bone_004D", "bone_0031" },
            { "bone_004E", "bone_0032" },
            { "bone_0033", "bone_004F" },
            { "RightUpperArm", "LeftUpperArm" },
            { "bone_0038", "bone_001A" },
            { "bone_0039", "bone_001B" },
            { "bone_004C", "bone_0030" },
            { "RightLowerArm", "LeftLowerArm" },
            { "RightHand", "LeftHand" },
            { "RightIndex1", "LeftHand" },
            { "RightIndex2", "LeftHand" },
            { "RightIndex3", "LeftHand" },
            { "RightMiddle1", "LeftHand" },
            { "RightMiddle2", "LeftHand" },
            { "RightMiddle3", "LeftHand" },
            { "RightRing1", "LeftHand" },
            { "RightRing2", "LeftHand" },
            { "RightRing3", "LeftHand" },
            { "RightLittle1", "LeftHand" },
            { "RightLittle2", "LeftHand" },
            { "RightLittle3", "LeftHand" },
            { "RightThumb1", "LeftHand" },
            { "RightThumb2", "LeftHand" },
            { "RightThumb3", "LeftHand" }
        };

        private static bool IsTargetCharacterAsset(string path)
        {
            return string.Equals(path, "Assets/_Project/Resources/CharacterModel.fbx", StringComparison.OrdinalIgnoreCase)
                || string.Equals(path, "Assets/_Project/Export_Unity/GJ_Character_Humanoid_Merged.fbx", StringComparison.OrdinalIgnoreCase)
                || string.Equals(path, "Assets/_Project/Export_Unity/GJ_Character_Humanoid.fbx", StringComparison.OrdinalIgnoreCase);
        }

        private void OnPostprocessModel(GameObject root)
        {
            if (root == null || !IsTargetCharacterAsset(assetPath))
            {
                return;
            }

            Transform[] allTransforms = root.GetComponentsInChildren<Transform>(true);
            var nameToTransform = new Dictionary<string, Transform>(allTransforms.Length, StringComparer.Ordinal);
            for (int i = 0; i < allTransforms.Length; i++)
            {
                Transform t = allTransforms[i];
                if (!nameToTransform.ContainsKey(t.name))
                {
                    nameToTransform[t.name] = t;
                }
            }

            if (!nameToTransform.TryGetValue("LeftShoulder", out Transform leftShoulder) ||
                !nameToTransform.TryGetValue("RightShoulder", out Transform rightShoulder))
            {
                return;
            }

            float leftShoulderX = root.transform.InverseTransformPoint(leftShoulder.position).x;
            float rightShoulderX = root.transform.InverseTransformPoint(rightShoulder.position).x;
            if (Mathf.Abs(leftShoulderX - rightShoulderX) < 0.05f)
            {
                return;
            }

            float leftSign = Mathf.Sign(leftShoulderX);

            SkinnedMeshRenderer[] renderers = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            int totalRemappedVertices = 0;

            for (int r = 0; r < renderers.Length; r++)
            {
                totalRemappedVertices += FixRendererWeights(renderers[r], root.transform, nameToTransform, leftSign);
            }

            if (totalRemappedVertices > 0)
            {
                Debug.Log($"[CharacterMeshWeightFixer] Remapped {totalRemappedVertices} left-arm vertices on '{assetPath}'.");
            }
        }

        private static int FixRendererWeights(
            SkinnedMeshRenderer smr,
            Transform rootTransform,
            Dictionary<string, Transform> nameToTransform,
            float leftSign)
        {
            if (smr == null || smr.sharedMesh == null)
            {
                return 0;
            }

            Mesh mesh = smr.sharedMesh;
            Transform[] origBones = smr.bones;
            Matrix4x4[] origBindposes = mesh.bindposes;
            Vector3[] vertices = mesh.vertices;
            BoneWeight[] weights = mesh.boneWeights;

            if (origBones == null || origBindposes == null || weights == null || weights.Length != vertices.Length)
            {
                return 0;
            }

            var bonesList = new List<Transform>(origBones);
            var bindposeList = new List<Matrix4x4>(origBindposes);
            var boneToIndex = new Dictionary<Transform, int>(bonesList.Count);

            for (int i = 0; i < bonesList.Count; i++)
            {
                if (bonesList[i] != null && !boneToIndex.ContainsKey(bonesList[i]))
                {
                    boneToIndex[bonesList[i]] = i;
                }
            }

            bool hasAnyRightArmBone = false;
            for (int i = 0; i < bonesList.Count; i++)
            {
                if (bonesList[i] != null && RightToLeftBoneMap.ContainsKey(bonesList[i].name))
                {
                    hasAnyRightArmBone = true;
                    break;
                }
            }

            if (!hasAnyRightArmBone)
            {
                return 0;
            }

            int[] rightToLeftIndex = new int[bonesList.Count];
            for (int i = 0; i < rightToLeftIndex.Length; i++)
            {
                rightToLeftIndex[i] = -1;
            }

            Matrix4x4 smrLocalToWorld = smr.transform.localToWorldMatrix;
            int origCount = bonesList.Count;
            for (int i = 0; i < origCount; i++)
            {
                Transform rightBone = bonesList[i];
                if (rightBone == null || !RightToLeftBoneMap.TryGetValue(rightBone.name, out string leftBoneName))
                {
                    continue;
                }

                if (!nameToTransform.TryGetValue(leftBoneName, out Transform leftBone) || leftBone == null)
                {
                    continue;
                }

                if (!boneToIndex.TryGetValue(leftBone, out int leftIndex))
                {
                    leftIndex = bonesList.Count;
                    bonesList.Add(leftBone);
                    bindposeList.Add(leftBone.worldToLocalMatrix * smrLocalToWorld);
                    boneToIndex[leftBone] = leftIndex;
                }

                rightToLeftIndex[i] = leftIndex;
            }

            int remappedVertices = 0;
            for (int v = 0; v < vertices.Length; v++)
            {
                Vector3 worldPos = smr.transform.TransformPoint(vertices[v]);
                float rootX = rootTransform.InverseTransformPoint(worldPos).x;
                if (rootX * leftSign <= 0.05f)
                {
                    continue;
                }

                BoneWeight bw = weights[v];
                bool modified = false;

                if (bw.weight0 > 0f && bw.boneIndex0 < rightToLeftIndex.Length && rightToLeftIndex[bw.boneIndex0] >= 0)
                {
                    bw.boneIndex0 = rightToLeftIndex[bw.boneIndex0];
                    modified = true;
                }
                if (bw.weight1 > 0f && bw.boneIndex1 < rightToLeftIndex.Length && rightToLeftIndex[bw.boneIndex1] >= 0)
                {
                    bw.boneIndex1 = rightToLeftIndex[bw.boneIndex1];
                    modified = true;
                }
                if (bw.weight2 > 0f && bw.boneIndex2 < rightToLeftIndex.Length && rightToLeftIndex[bw.boneIndex2] >= 0)
                {
                    bw.boneIndex2 = rightToLeftIndex[bw.boneIndex2];
                    modified = true;
                }
                if (bw.weight3 > 0f && bw.boneIndex3 < rightToLeftIndex.Length && rightToLeftIndex[bw.boneIndex3] >= 0)
                {
                    bw.boneIndex3 = rightToLeftIndex[bw.boneIndex3];
                    modified = true;
                }

                if (modified)
                {
                    weights[v] = CombineDuplicateBoneInfluences(bw);
                    remappedVertices++;
                }
            }

            if (remappedVertices > 0)
            {
                mesh.bindposes = bindposeList.ToArray();
                smr.bones = bonesList.ToArray();
                mesh.boneWeights = weights;
                mesh.RecalculateBounds();
                smr.localBounds = mesh.bounds;
            }

            return remappedVertices;
        }

        private static BoneWeight CombineDuplicateBoneInfluences(BoneWeight bw)
        {
            int[] indices = { bw.boneIndex0, bw.boneIndex1, bw.boneIndex2, bw.boneIndex3 };
            float[] wts = { bw.weight0, bw.weight1, bw.weight2, bw.weight3 };

            for (int i = 0; i < 4; i++)
            {
                if (wts[i] <= 0f) continue;
                for (int j = i + 1; j < 4; j++)
                {
                    if (wts[j] > 0f && indices[j] == indices[i])
                    {
                        wts[i] += wts[j];
                        wts[j] = 0f;
                        indices[j] = 0;
                    }
                }
            }

            // Sort descending by weight
            for (int i = 0; i < 3; i++)
            {
                for (int j = i + 1; j < 4; j++)
                {
                    if (wts[j] > wts[i])
                    {
                        (wts[i], wts[j]) = (wts[j], wts[i]);
                        (indices[i], indices[j]) = (indices[j], indices[i]);
                    }
                }
            }

            float total = wts[0] + wts[1] + wts[2] + wts[3];
            if (total > 0f)
            {
                float inv = 1f / total;
                wts[0] *= inv;
                wts[1] *= inv;
                wts[2] *= inv;
                wts[3] *= inv;
            }

            return new BoneWeight
            {
                boneIndex0 = indices[0],
                boneIndex1 = indices[1],
                boneIndex2 = indices[2],
                boneIndex3 = indices[3],
                weight0 = wts[0],
                weight1 = wts[1],
                weight2 = wts[2],
                weight3 = wts[3]
            };
        }
    }
}
