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
    /// Bone setup of the render prefab that draws a rig mesh: per piece k of P a bone k and its child P+k
    /// (<see cref="BoneLayout"/>). One render prefab serves every shape of the rig; each building's bones carry its
    /// shape (<see cref="Systems.BonePoseSystem"/>).
    /// </summary>
    internal static class BonedPrefab
    {
        /// <summary>Meshes with their own bones (animated props, signs) keep the bake.</summary>
        public static bool CanRig(RenderPrefab source) => !source.Has<ProceduralAnimationProperties>();

        /// <summary>Whether the mesh and every LOD of it can be rigged (forced bones must not bake any of them).</summary>
        public static bool CanRigWithLods(RenderPrefab source)
        {
            if (!CanRig(source))
                return false;
            if (!source.TryGetExactly(out LodProperties lod) || lod.m_LodMeshes == null)
                return true;
            foreach (var lodSource in lod.m_LodMeshes)
            {
                if (lodSource != null && !CanRig(lodSource))
                    return false;
            }
            return true;
        }

        /// <summary>
        /// Identity bind and default poses: the rest shape is the rig itself, and the LOD caches that render prefabs
        /// share by mesh stay right for every shape (raycasts read them).
        /// </summary>
        public static void AddBones(RenderPrefab clone, int pieces)
        {
            var bones = new ProceduralAnimationProperties.BoneInfo[BoneLayout.BoneCount(pieces)];
            for (int k = 0; k < pieces; k++)
            {
                bones[k] = Bone($"UnsquareStretch{k}", -1);
                bones[pieces + k] = Bone($"UnsquareTurn{k}", k);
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

        private static ProceduralAnimationProperties.BoneInfo Bone(string name, int parent) => new()
        {
            name = name,
            position = float3.zero,
            rotation = quaternion.identity,
            scale = new float3(1f),
            bindPose = Matrix4x4.identity,
            parentId = parent,
            m_Type = BoneType.None,
        };
    }
}
