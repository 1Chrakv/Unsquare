using System;
using System.Collections.Generic;
using Game.Prefabs;
using Unity.Collections;
using Unity.Entities;
using Unsquare.Core.Bones;
using Unsquare.Core.Naming;
using Unsquare.Integration.Entities;
using Unsquare.Integration.Prefabs;
using Unsquare.Integration.Saves;

namespace Unsquare.Integration.Systems
{
    // Bones: how variants draw, their pose setup, and how many shapes of the city share each rig.
    public partial class VariantSystem
    {
        // Until the variant's prefab is initialized; kept over loads (prefabs live all session).
        private readonly Dictionary<Entity, (ObjectGeometryPrefab Prefab, VariantBones Bones)> _bonesPending = new();
        // Per variant name, for the session: prefabs live until the game quits, and so does how they draw.
        private readonly Dictionary<string, (MeshRendering Rendering, MeshChoice Choice)> _meshRendering =
            new(StringComparer.Ordinal);
        private readonly RigDemand<Entity> _rigDemand = new();
        // The building (and its extensions) being re-shaped: its old shapes don't count as sharing a rig.
        private readonly HashSet<Entity> _reshaping = new();
        private BonePoseSystem _bonePoses;

        private void MarkReshaping(Entity building)
        {
            InstalledExtensions.Collect(EntityManager, building, _extensions);
            _reshaping.Clear();
            _reshaping.UnionWith(_extensions);
            _reshaping.Add(building);
        }

        // Shapes on a rig as the city stands, this variant included (RigCost decides bones or bake from it).
        private Func<string, int> RigShapes(string variantName) =>
            rig => _rigDemand.Shapes(rig, variantName, _reshaping);

        private string VariantNameOf(Entity prefab) =>
            _prefabSystem.TryGetPrefab(prefab, out PrefabBase found) && VariantNaming.IsVariantName(found.name)
                ? found.name
                : null;

        // Once per variant, when its prefab is initialized.
        private void SetUpBones(Entity variant)
        {
            if (!_bonesPending.TryGetValue(variant, out var pending))
                return;
            _bonesPending.Remove(variant);
            try
            {
                VariantBoneSetup.Apply(EntityManager, _prefabSystem, variant, pending.Prefab, pending.Bones, _bonePoses);
            }
            catch (Exception e)
            {
                Mod.Log.Error(e, $"Setting up the bones of {pending.Prefab.name} failed; they stay at rest.");
            }
            QueueBoneRepair(variant);
        }

        // Legacy saves load buildings straight onto variants; saved while those were baked, they lack bone buffers.
        private void QueueBoneRepairs()
        {
            foreach (var variant in _variantPrefabs)
                QueueBoneRepair(variant);
        }

        private void QueueBoneRepair(Entity variant)
        {
            if (BoneBuffers.PrefabHasBones(EntityManager, variant))
                QueueRepair(variant, BoneBuffers.Types);
        }

        // Every saved building on the variant (and extension variants) it is about to get, so the first variant
        // created already sees how many shapes of the city share its rigs.
        private void CountSavedShapes(NativeArray<Entity> buildings)
        {
            var planned = new HashSet<string>(StringComparer.Ordinal);
            var rigs = new List<string>();
            foreach (var building in buildings)
            {
                if (!SavedCages.TryReadBuilding(EntityManager, _prefabSystem, building, _savedScratch,
                        out var basePrefab, out _, out var spec) ||
                    !TryGetBoxes(basePrefab, out var box, out var buildingBox))
                    continue;
                string variantName = VariantNaming.VariantName(basePrefab.name, spec);
                if (planned.Add(variantName))
                    PlanRigs(VariantRequest.ForBuilding(basePrefab, variantName, box, buildingBox, spec), rigs);
                _rigDemand.Assign(building, variantName);

                InstalledExtensions.Collect(EntityManager, building, _extensions);
                foreach (var extension in _extensions)
                {
                    if (!TryGetExtensionBase(extension, out var extensionBase) ||
                        !IsDeformedExtension(building, extension, extensionBase, out _))
                        continue;
                    string extensionName = VariantNaming.ExtensionVariantName(extensionBase.name, variantName);
                    if (planned.Add(extensionName))
                        PlanRigs(ExtensionRequest(extensionBase, extensionName, box, buildingBox, spec), rigs);
                    _rigDemand.Assign(extension, extensionName);
                }
            }
        }

        private void PlanRigs(VariantRequest request, List<string> rigs)
        {
            rigs.Clear();
            try
            {
                VariantMeshBuilder.PlanRigs(request, _options, rigs);
            }
            catch (Exception e)
            {
                Mod.Log.Warn($"Planning the rigs of {request.VariantName} failed, it counts for none: {e.Message}");
                rigs.Clear();
            }
            _rigDemand.SetRigs(request.VariantName, rigs);
        }
    }
}
