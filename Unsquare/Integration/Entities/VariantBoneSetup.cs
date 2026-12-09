using System.Collections.Generic;
using Colossal.Entities;
using Colossal.Mathematics;
using Game.Objects;
using Game.Prefabs;
using Unity.Entities;
using Unity.Mathematics;
using Unsquare.Integration.Prefabs;
using Unsquare.Integration.Systems;

namespace Unsquare.Integration.Entities
{
    /// <summary>
    /// Finishes a variant drawn with bones once its prefab is initialized: registers its poses (the shared rig render
    /// prefabs are at rest) and gives it the bent meshes' height and terraform area, which the game took from the rest
    /// bounds. For buildings the game sets the bounds' plan extent to the lot anyway.
    /// </summary>
    internal static class VariantBoneSetup
    {
        public static void Apply(EntityManager entityManager, PrefabSystem prefabSystem, Entity variantEntity,
            ObjectGeometryPrefab variant, VariantBones bones, BonePoseSystem poses)
        {
            RegisterPoses(entityManager, prefabSystem, variantEntity, variant, bones, poses);
            PatchGeometry(entityManager, variantEntity, variant, bones);
        }

        // The building's bones are its sub-meshes' bones one after another, in prefab order.
        private static void RegisterPoses(EntityManager entityManager, PrefabSystem prefabSystem, Entity variantEntity,
            ObjectGeometryPrefab variant, VariantBones bones, BonePoseSystem poses)
        {
            if (!entityManager.TryGetBuffer(variantEntity, true, out DynamicBuffer<SubMesh> subMeshes))
            {
                Mod.Log.Warn($"Variant {variant.name} has no sub-meshes; its bones stay at rest.");
                return;
            }
            var byEntity = new Dictionary<Entity, VariantBones.RiggedMesh>();
            foreach (var mesh in bones.Meshes)
            {
                if (prefabSystem.TryGetEntity(mesh.Rig, out var rigEntity))
                    byEntity[rigEntity] = mesh;
            }

            var segments = new List<BonePoseSystem.PoseSegmentData>(bones.Meshes.Count);
            int offset = 0;
            for (int i = 0; i < subMeshes.Length; i++)
            {
                var meshEntity = subMeshes[i].m_SubMesh;
                if (!entityManager.TryGetBuffer(meshEntity, true, out DynamicBuffer<ProceduralBone> meshBones))
                    continue;
                if (byEntity.TryGetValue(meshEntity, out var rigged))
                {
                    if (rigged.Values.Length != meshBones.Length)
                    {
                        Mod.Log.Warn($"Variant {variant.name}: {rigged.Rig.name} has {meshBones.Length} bones, " +
                                     $"the shape {rigged.Values.Length}; its bones stay at rest.");
                        return;
                    }
                    segments.Add(new BonePoseSystem.PoseSegmentData(offset, meshEntity,
                        InGameOrder(rigged.Values, meshBones), SkinByBind(rigged.Values)));
                }
                offset += meshBones.Length;
            }
            poses.Register(variantEntity, offset, segments.ToArray());
        }

        // Parent k alone, child P+k under it (identity bind poses): what the game's skinning should arrive at.
        private static float4x4[] SkinByBind(Core.Bones.BoneValue[] layout)
        {
            int pieces = layout.Length / 2;
            var skin = new float4x4[layout.Length];
            for (int b = 0; b < layout.Length; b++)
                skin[b] = b < pieces ? layout[b].ToMatrix() : math.mul(layout[b - pieces].ToMatrix(), layout[b].ToMatrix());
            return skin;
        }

        // The game sorts a mesh's bones by depth (unstably) and keeps each one's authored index as its bind index.
        private static Core.Bones.BoneValue[] InGameOrder(Core.Bones.BoneValue[] layout, DynamicBuffer<ProceduralBone> meshBones)
        {
            var ordered = new Core.Bones.BoneValue[layout.Length];
            for (int i = 0; i < ordered.Length; i++)
                ordered[i] = layout[meshBones[i].m_BindIndex];
            return ordered;
        }

        private static void PatchGeometry(EntityManager entityManager, Entity variantEntity, ObjectGeometryPrefab variant,
            VariantBones bones)
        {
            if (!entityManager.TryGetComponent(variantEntity, out ObjectGeometryData geometry))
                return;
            var bent = BentBounds(variant, bones);
            if (bent.min.x > bent.max.x)
                return;
            if ((geometry.m_Flags & GeometryFlags.Standing) != 0)
                bent.max.y = math.max(bent.max.y, geometry.m_LegSize.y + 0.1f);

            if (entityManager.HasComponent<BuildingExtensionData>(variantEntity))
            {
                // Extensions' bounds are clipped to their owner's lot; only grow their height.
                geometry.m_Bounds.min.y = math.min(geometry.m_Bounds.min.y, bent.min.y);
                geometry.m_Bounds.max.y = math.max(geometry.m_Bounds.max.y, bent.max.y);
                geometry.m_Size.y = math.max(geometry.m_Size.y, geometry.m_Bounds.max.y);
                entityManager.SetComponentData(variantEntity, geometry);
                return;
            }
            if (!entityManager.TryGetComponent(variantEntity, out BuildingData building))
                return;
            // As the game's building init does it from the meshes' bounds.
            geometry.m_Bounds.min.y = math.min(bent.min.y, 0f);
            geometry.m_Bounds.max.y = math.max(bent.max.y, 5f);
            geometry.m_Size.y = math.max(bent.max.y, 5f);
            entityManager.SetComponentData(variantEntity, geometry);

            if ((geometry.m_Flags & GeometryFlags.Standing) != 0 ||
                !entityManager.TryGetComponent(variantEntity, out BuildingTerraformData terraform) ||
                !(variant is BuildingPrefab buildingPrefab))
                return;
            var half = (float2)building.m_LotSize * 4f;
            BuildingInitializeSystem.InitializeTerraformData(buildingPrefab.GetComponent<BuildingTerraformOverride>(),
                ref terraform, new Bounds2(-half, half), bent.xz);
            entityManager.SetComponentData(variantEntity, terraform);
        }

        // The union of the meshes' bounds placed in the prefab, as the game's object init builds it.
        private static Bounds3 BentBounds(ObjectGeometryPrefab variant, VariantBones bones)
        {
            var bentByIndex = new Dictionary<int, Bounds3>();
            foreach (var mesh in bones.Meshes)
                bentByIndex[mesh.MeshIndex] = mesh.BentBounds;
            var bounds = new Bounds3(new float3(float.MaxValue), new float3(float.MinValue));
            for (int i = 0; i < variant.m_Meshes.Length; i++)
            {
                var info = variant.m_Meshes[i];
                if (!(info.m_Mesh is RenderPrefab render))
                    continue;
                var local = bentByIndex.TryGetValue(i, out var bent) ? bent : render.bounds;
                bounds |= variant.m_Circular || info.m_Rotation.Equals(quaternion.identity)
                    ? local + info.m_Position
                    : MathUtils.Bounds(MathUtils.Box(local, info.m_Rotation, info.m_Position));
            }
            return bounds;
        }
    }
}
