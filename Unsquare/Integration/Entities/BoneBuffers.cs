using Colossal.Entities;
using Game.Prefabs;
using Game.Rendering;
using Unity.Collections;
using Unity.Entities;

namespace Unsquare.Integration.Entities
{
    /// <summary>
    /// Instances only get bone buffers when created, so a swap onto a prefab drawn with bones must add them. A swap
    /// off one keeps them: the game's bone init then frees their heap blocks and empties them. Their data is never
    /// saved (the types are empty-serializable); loads re-swap.
    /// </summary>
    internal static class BoneBuffers
    {
        public static readonly ComponentType[] Types =
        {
            ComponentType.ReadWrite<Skeleton>(), ComponentType.ReadWrite<Bone>(), ComponentType.ReadWrite<BoneHistory>(),
        };

        /// <summary>Whether instances of <paramref name="prefab"/> are created with bone buffers.</summary>
        public static bool PrefabHasBones(EntityManager entityManager, Entity prefab)
        {
            if (!entityManager.TryGetComponent(prefab, out ObjectData data) || !data.m_Archetype.Valid)
                return false;
            using var types = data.m_Archetype.GetComponentTypes(Allocator.Temp);
            foreach (var type in types)
            {
                if (type.TypeIndex == Types[0].TypeIndex)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Fits <paramref name="entity"/>'s bone buffers to its new prefab; call after setting its PrefabRef, before
        /// marking it updated. With buffers of the same size the game keeps the old bones, so they get the new pose.
        /// </summary>
        public static void Apply(EntityManager entityManager, Entity entity, Entity targetPrefab)
        {
            if (!PrefabHasBones(entityManager, targetPrefab))
                return; // removing the buffers would leak the skeleton's heap blocks
            if (!entityManager.HasBuffer<Skeleton>(entity))
            {
                Add(entityManager, entity);
                return;
            }
            WriteDefaultPose(entityManager, entity, targetPrefab);
            var skeletons = entityManager.GetBuffer<Skeleton>(entity);
            for (int i = 0; i < skeletons.Length; i++)
            {
                ref var skeleton = ref skeletons.ElementAt(i);
                skeleton.m_CurrentUpdated = true;
                skeleton.m_HistoryUpdated = true;
            }
        }

        /// <summary>Adds the missing bone buffers; the game fills them once the entity's batches are updated.</summary>
        public static void Add(EntityManager entityManager, Entity entity)
        {
            if (!entityManager.HasBuffer<Skeleton>(entity))
                entityManager.AddBuffer<Skeleton>(entity);
            if (!entityManager.HasBuffer<Bone>(entity))
                entityManager.AddBuffer<Bone>(entity);
            if (!entityManager.HasBuffer<BoneHistory>(entity))
                entityManager.AddBuffer<BoneHistory>(entity);
        }

        // Same layout as the game's bone init: the sub-meshes' bones one after another. Other sizes reinitialise anyway.
        private static void WriteDefaultPose(EntityManager entityManager, Entity entity, Entity targetPrefab)
        {
            if (!entityManager.HasBuffer<Bone>(entity) || !entityManager.HasBuffer<SubMesh>(targetPrefab))
                return;
            var subMeshes = entityManager.GetBuffer<SubMesh>(targetPrefab, true);
            int total = 0;
            for (int i = 0; i < subMeshes.Length; i++)
            {
                if (entityManager.HasBuffer<ProceduralBone>(subMeshes[i].m_SubMesh))
                    total += entityManager.GetBuffer<ProceduralBone>(subMeshes[i].m_SubMesh, true).Length;
            }
            var bones = entityManager.GetBuffer<Bone>(entity);
            if (bones.Length != total)
                return;
            int offset = 0;
            for (int i = 0; i < subMeshes.Length; i++)
            {
                if (!entityManager.HasBuffer<ProceduralBone>(subMeshes[i].m_SubMesh))
                    continue;
                var prefabBones = entityManager.GetBuffer<ProceduralBone>(subMeshes[i].m_SubMesh, true);
                for (int b = 0; b < prefabBones.Length; b++)
                {
                    var bone = prefabBones[b];
                    bones[offset++] = new Bone
                    {
                        m_Position = bone.m_Position, m_Rotation = bone.m_Rotation, m_Scale = bone.m_Scale,
                    };
                }
            }
        }
    }
}
