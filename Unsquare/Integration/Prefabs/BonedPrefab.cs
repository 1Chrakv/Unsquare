using System;
using Colossal.Mathematics;
using Game.Prefabs;
using Unity.Mathematics;
using UnityEngine;
using Unsquare.Core.Bones;
using Unsquare.Core.Deformation;

namespace Unsquare.Integration.Prefabs
{
    /// <summary>
    /// Bone setup of render prefab clones that draw a rig mesh: per piece k of P, bone k holds translation, rotation U
    /// and scale Σ, its child bone P+k the rotation Vᵀ, so the pair applies U Σ Vᵀ + t (<see cref="AffinePose"/>).
    /// </summary>
    internal static class BonedPrefab
    {
        /// <summary>Meshes with their own bones (animated props, signs) keep the bake.</summary>
        public static bool CanRig(RenderPrefab source) => !source.Has<ProceduralAnimationProperties>();

        /// <summary>
        /// Identity bind poses keep the LOD caches that render prefabs share by mesh right for every shape (raycasts
        /// read them); the shape lives in the default pose.
        /// </summary>
        public static void AddBones(RenderPrefab clone, AffinePose[] poses)
        {
            int count = poses.Length;
            var bones = new ProceduralAnimationProperties.BoneInfo[BoneLayout.BoneCount(count)];
            for (int k = 0; k < count; k++)
            {
                var pose = poses[k];
                bones[k] = Bone($"UnsquareStretch{k}", pose.Translation, pose.U, pose.Scale, -1);
                bones[count + k] = Bone($"UnsquareTurn{k}", float3.zero, pose.VTransposed, new float3(1f), k);
            }
            var properties = clone.AddComponent<ProceduralAnimationProperties>();
            properties.m_Animations = Array.Empty<ProceduralAnimationProperties.AnimationInfo>();
            properties.m_Bones = bones;
        }

        /// <summary>Local bounds of the bent mesh: a cage maps a box into its corners' hull, plus the plan's error.</summary>
        public static Bounds3 DeformedBounds(Bounds3 local, in SubmeshTransform transform, IDeformation deformation,
            float error)
        {
            var bounds = MinMaxBounds.Empty;
            for (int corner = 0; corner < 8; corner++)
            {
                var p = math.select(local.min, local.max,
                    new bool3((corner & 1) != 0, (corner & 2) != 0, (corner & 4) != 0));
                var moved = transform.PointToLocal(deformation.Apply(transform.PointToBuilding(p), out _));
                bounds = bounds.Encapsulate(moved - error).Encapsulate(moved + error);
            }
            return new Bounds3(bounds.Min, bounds.Max);
        }

        private static ProceduralAnimationProperties.BoneInfo Bone(string name, float3 position, quaternion rotation,
            float3 scale, int parent) => new()
        {
            name = name,
            position = position,
            rotation = rotation,
            scale = scale,
            bindPose = Matrix4x4.identity,
            parentId = parent,
            m_Type = BoneType.None,
        };
    }
}
