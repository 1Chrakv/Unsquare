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
    /// saved (the types are empty-serializable); loads re-swap. The poses are written by <see cref="Systems.BonePoseSystem"/>.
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
        /// marking it updated (the update makes the game refill the bones and the pose system write the new pose).
        /// </summary>
        public static void Apply(EntityManager entityManager, Entity entity, Entity targetPrefab)
        {
            if (!PrefabHasBones(entityManager, targetPrefab))
                return; // removing the buffers would leak the skeleton's heap blocks
            Add(entityManager, entity);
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
    }
}
