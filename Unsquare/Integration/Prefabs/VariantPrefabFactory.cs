using System;
using System.Collections.Generic;
using Game.Prefabs;
using Unity.Mathematics;
using Unsquare.Core.Bones;
using Unsquare.Core.Cage;
using Unsquare.Core.Deformation;
using Unsquare.Core.Naming;
using Unsquare.Core.Options;
using Unsquare.Integration.Prefabs.Attachments;
using Object = UnityEngine.Object;

namespace Unsquare.Integration.Prefabs
{
    /// <summary>
    /// Clones a building prefab with deformed render meshes and attachments (props, …) and registers it.
    /// The clone is hidden from menus, Find It and the zone spawner.
    /// </summary>
    internal sealed class VariantPrefabFactory
    {
        public const string VariantCategory = "Unsquare/Variants";
        private const string FindItCategory = "FindIt";

        private readonly PrefabSystem _prefabSystem;
        private readonly RenderVariantBuilder _renderBuilder;
        private readonly IReadOnlyList<IAttachmentDeformer> _attachmentDeformers;

        public VariantPrefabFactory(PrefabSystem prefabSystem, RenderVariantBuilder renderBuilder,
            IReadOnlyList<IAttachmentDeformer> attachmentDeformers)
        {
            _prefabSystem = prefabSystem;
            _renderBuilder = renderBuilder;
            _attachmentDeformers = attachmentDeformers;
        }

        /// <param name="box">The lot cage box.</param>
        /// <param name="buildingBox">The building's mesh box; props align to its faces (facades).</param>
        /// <param name="frameOrigin">Where <paramref name="basePrefab"/>'s origin sits in the cage's building space:
        /// zero for the building itself, the extension's position for an upgrade extension.</param>
        /// <param name="meshesFollowLot">Bake the meshes (and what hangs on them) with the lot cage, e.g. a car park
        /// extension beside the building.</param>
        /// <param name="options">Attachments, the coarse LOD twist limit and whether bones may bend the meshes.</param>
        /// <param name="rigShapes">Shapes in the city that would share a rig (by name), this one included; Auto
        /// bakes a mesh whose rig isn't shared enough to save memory (<see cref="RigCost"/>).</param>
        /// <param name="plannedRigs">Gets the rigs the plan uses, whether the meshes ended up on them or baked.</param>
        /// <param name="bones">Poses and bent bounds of the meshes drawn with bones, or null if none are.</param>
        /// <param name="bonesRefused">Forced bones can't bend a mesh; nothing was baked in its place.</param>
        /// <param name="choice">Why Auto chose bones or baking; None when forced or the meshes are unchanged.</param>
        public bool TryCreate(ObjectGeometryPrefab basePrefab, string variantName, CageBox box,
            CageBox buildingBox, float3 frameOrigin, DeformSpec spec, bool meshesFollowLot, PipelineOptions options,
            Func<string, int> rigShapes, ISet<string> usedAssets, ICollection<string> plannedRigs,
            out ObjectGeometryPrefab variant, out MeshRendering rendering, out VariantBones bones,
            out bool bonesRefused, out MeshChoice choice)
        {
            variant = null;
            choice = MeshChoice.None;
            bones = null;
            bonesRefused = false;
            rendering = MeshRendering.Plain;
            var attachments = options.Attachments;
            var split = SplitDeformations.Create(box, buildingBox, spec);
            IDeformation building = meshesFollowLot ? split.Lot : split.Building;
            IDeformation ground = split.Ground, lot = split.Lot;
            var meshOffsets = meshesFollowLot ? spec.LotOffsets : spec.BuildingOffsets;
            float twist = meshesFollowLot
                ? CageTwist.MaxResidualMeters(meshOffsets)
                : SplitDeformations.BuildingTwistMeters(box, buildingBox, spec);
            if (!frameOrigin.Equals(float3.zero))
            {
                building = new TranslatedDeformation(building, frameOrigin);
                ground = new TranslatedDeformation(ground, frameOrigin);
                lot = new TranslatedDeformation(lot, frameOrigin);
                box = box.RelativeTo(frameOrigin);
                buildingBox = buildingBox.RelativeTo(frameOrigin);
            }
            var context = new AttachmentContext(building, ground, lot, box, buildingBox, -frameOrigin.y, attachments);

            ObjectMeshInfo[] meshes;
            if (meshOffsets.IsIdentity)
            {
                // Only the lot is deformed: the base meshes fit as they are, no bake and no assets.
                Mod.Log.Info($"Meshes of {variantName}: undeformed, reusing the base meshes");
                meshes = new ObjectMeshInfo[basePrefab.m_Meshes.Length];
                for (int i = 0; i < meshes.Length; i++)
                    meshes[i] = PrefabCloning.ShallowCopy(basePrefab.m_Meshes[i]);
            }
            else
            {
                var plan = PlanBones(variantName, building, spec, options, true, out var noPlanReason);
                bool forceBones = spec.Method == MeshMethod.Bones;
                if (forceBones && !CanForceBones(variantName, basePrefab, plan))
                {
                    bonesRefused = true;
                    return false;
                }
                // Bones keep the coarsest LOD: its cut pieces follow the shape like the finer ones.
                bool twisted = twist > options.CoarseLodTwistMeters;
                Mod.Log.Info($"LODs of {variantName}: twist {twist:0.00} m, coarsest LOD " +
                    (twisted ? "dropped where baked" : "kept"));
                var share = forceBones || spec.Method != MeshMethod.Auto || !options.BonesOnlyWhenShared
                    ? null
                    : rigShapes;
                if (!TryDeformMeshes(basePrefab, variantName, building, DeformKey.Create(box, meshOffsets), plan,
                        forceBones, twisted, share, usedAssets, plannedRigs, out meshes, out bones,
                        out bool anyNotShared))
                {
                    bonesRefused = forceBones;
                    return false;
                }
                rendering = bones != null ? MeshRendering.Bones : MeshRendering.Baked;
                if (spec.Method == MeshMethod.Auto)
                    choice = MeshChoices.Of(plan != null, noPlanReason, bones != null, share != null, anyNotShared);
            }

            ObjectGeometryPrefab clone = null;
            try
            {
                clone = (ObjectGeometryPrefab)basePrefab.Clone(variantName);
                clone.m_Meshes = meshes;
                clone.Remove<SpawnableBuilding>();   // the zone spawner must never pick a variant
                clone.Remove<ObsoleteIdentifiers>(); // would alias the base prefab's old IDs
                KeepOutOfMenus(clone, basePrefab);
                HideFromAssetBrowsers(clone, basePrefab);
                var counts = new List<string>(_attachmentDeformers.Count);
                foreach (var attachmentDeformer in _attachmentDeformers)
                {
                    counts.Add(attachments.IsEnabled(attachmentDeformer.Kind)
                        ? attachmentDeformer.Apply(clone, basePrefab, context).ToString()
                        : $"{attachmentDeformer.Kind} off");
                }
                Mod.Log.Info($"Attachments of {variantName}: {string.Join(", ", counts)}");

                if (!_prefabSystem.AddPrefab(clone))
                {
                    Mod.Log.Warn($"PrefabSystem rejected variant {variantName}.");
                    Object.Destroy(clone);
                    return false;
                }
                variant = clone;
                return true;
            }
            catch (Exception e)
            {
                Mod.Log.Error(e, $"Creating variant {variantName} failed.");
                if (clone != null)
                    Object.Destroy(clone);
                return false;
            }
        }

        /// <summary>
        /// The rigs <see cref="TryCreate"/> would plan for these meshes, without baking or creating anything; lets a
        /// load count every saved shape per rig before the first variant decides.
        /// </summary>
        public static void PlanRigs(ObjectGeometryPrefab basePrefab, CageBox box, CageBox buildingBox,
            float3 frameOrigin, DeformSpec spec, bool meshesFollowLot, PipelineOptions options,
            ICollection<string> rigs)
        {
            var meshOffsets = meshesFollowLot ? spec.LotOffsets : spec.BuildingOffsets;
            if (meshOffsets.IsIdentity || basePrefab.m_Meshes == null)
                return;
            var split = SplitDeformations.Create(box, buildingBox, spec);
            IDeformation building = meshesFollowLot ? split.Lot : split.Building;
            if (!frameOrigin.Equals(float3.zero))
                building = new TranslatedDeformation(building, frameOrigin);
            var plan = PlanBones(basePrefab.name, building, spec, options, false, out _);
            if (plan == null)
                return;
            foreach (var info in basePrefab.m_Meshes)
            {
                if (!(info.m_Mesh is RenderPrefab render))
                    continue;
                var transform = new SubmeshTransform(info.m_Position, info.m_Rotation);
                if (BoneLayout.TryLocalPoses(plan, transform, out _))
                    rigs.Add(RenderVariantBuilder.RigName(render, transform, plan));
            }
        }

        // The tier from the cage, the method and the tolerance only, so every machine plans a shape the same way;
        // whether a mesh then takes it depends on the city (RigCost). Forced bones take Auto's tier, else the
        // closest one however far off; null refuses the shape.
        private static BonePlan PlanBones(string variantName, IDeformation deformation, DeformSpec spec,
            PipelineOptions options, bool log, out MeshChoice noPlanReason)
        {
            string reason;
            noPlanReason = MeshChoice.TooBent;
            if (spec.Method == MeshMethod.Bake)
            {
                reason = "always baked";
                noPlanReason = MeshChoice.None;
            }
            else if (spec.Method == MeshMethod.Auto && !options.BendWithBones)
            {
                reason = "bones off";
                noPlanReason = MeshChoice.BonesOff;
            }
            else if (!CageKernel.TryFrom(deformation, out var kernel))
                reason = "not a plain cage";
            else if (spec.Method == MeshMethod.Bones)
            {
                if (BonePlanner.TryPlanForced(kernel, options.BoneToleranceMeters, out var best, out string bestReport))
                {
                    if (log)
                        Mod.Log.Info($"Meshes of {variantName}: forced bones, {best} ({bestReport})");
                    return best;
                }
                reason = $"every bone tier folds ({bestReport})";
            }
            else if (BonePlanner.TryPlan(kernel, options.BoneToleranceMeters, out var plan, out string report))
            {
                if (log)
                    Mod.Log.Info($"Meshes of {variantName}: bone plan {plan} ({report})");
                return plan;
            }
            else
                reason = FormattableString.Invariant($"no bone plan within {options.BoneToleranceMeters} m") + $" ({report})";
            if (log)
                Mod.Log.Info(spec.Method == MeshMethod.Bones
                    ? $"Meshes of {variantName}: forced bones refused, {reason}"
                    : $"Meshes of {variantName}: baked, {reason}");
            return null;
        }

        // Bones only where enough shapes share the rig to outweigh its cut, widened mesh (BonePerformance.md).
        private bool IsShared(string variantName, RenderPrefab render, in SubmeshTransform transform, BonePlan plan,
            string rigName, Func<string, int> rigShapes)
        {
            int shapes = rigShapes(rigName);
            float ratio = _renderBuilder.RigRatio(render, transform, plan);
            bool shared = RigCost.PrefersBones(shapes, ratio);
            Mod.Log.Info(FormattableString.Invariant(
                $"Mesh {render.name} of {variantName}: {(shared ? "bones" : "baked")}, {shapes} shapes on its rig, rig = {ratio:0.00} bakes"));
            return shared;
        }

        // Checked before any rig is built, so a refused shape leaves no assets behind.
        private static bool CanForceBones(string variantName, ObjectGeometryPrefab basePrefab, BonePlan plan)
        {
            if (plan == null)
                return false;
            foreach (var info in basePrefab.m_Meshes)
            {
                if (!(info.m_Mesh is RenderPrefab render))
                    continue;
                if (!BonedPrefab.CanRigWithLods(render))
                {
                    Mod.Log.Info($"Meshes of {variantName}: forced bones refused, {render.name} has its own bones");
                    return false;
                }
                if (!BoneLayout.TryLocalPoses(plan, new SubmeshTransform(info.m_Position, info.m_Rotation), out _))
                {
                    Mod.Log.Info($"Meshes of {variantName}: forced bones refused, a piece folds in {render.name}");
                    return false;
                }
            }
            return true;
        }

        // rigShapes null: every mesh the plan can pose takes bones (forced, or the rule is off).
        private bool TryDeformMeshes(ObjectGeometryPrefab basePrefab, string variantName, IDeformation deformation,
            string deformKey, BonePlan plan, bool mustRig, bool twisted, Func<string, int> rigShapes,
            ISet<string> usedAssets, ICollection<string> plannedRigs, out ObjectMeshInfo[] meshes,
            out VariantBones bones, out bool anyNotShared)
        {
            bones = null;
            anyNotShared = false;
            meshes = new ObjectMeshInfo[basePrefab.m_Meshes.Length];
            for (int i = 0; i < meshes.Length; i++)
            {
                var info = PrefabCloning.ShallowCopy(basePrefab.m_Meshes[i]);
                meshes[i] = info;
                if (!(info.m_Mesh is RenderPrefab render))
                    continue;
                var transform = new SubmeshTransform(info.m_Position, info.m_Rotation);
                // A piece folding in this mesh's frame can't be posed: bake that mesh (forced bones checked before).
                AffinePose[] poses = null;
                var meshPlan = plan != null && BoneLayout.TryLocalPoses(plan, transform, out poses) ? plan : null;
                if (meshPlan != null)
                {
                    string rigName = RenderVariantBuilder.RigName(render, transform, meshPlan);
                    plannedRigs?.Add(rigName);
                    if (rigShapes != null && !IsShared(variantName, render, transform, meshPlan, rigName, rigShapes))
                    {
                        meshPlan = null;
                        anyNotShared = true;
                    }
                }
                // Baked meshes of a twisted shape drop the coarsest LOD; rigged ones keep it.
                var deformed = _renderBuilder.GetOrBuild(render, transform, deformation, deformKey, meshPlan, mustRig,
                    twisted && meshPlan == null, usedAssets, out bool rigged);
                if (deformed == null)
                    return false;
                info.m_Mesh = deformed;
                if (!rigged)
                    continue;
                bones ??= new VariantBones();
                bones.Add(i, deformed, BoneLayout.Values(poses),
                    BonedPrefab.DeformedBounds(render.bounds, transform, deformation, plan.Error));
            }
            return true;
        }

        // The info panel lists installed upgrades only if their prefab has UIObjectData, so upgrades keep a UIObject
        // without menu group; unlock requirements would put them in milestone screens.
        private static void KeepOutOfMenus(ObjectGeometryPrefab clone, PrefabBase source)
        {
            if (!source.Has<ServiceUpgrade>())
            {
                clone.Remove<UIObject>();
                return;
            }
            var uiObject = PrefabCloning.GetOwnedComponent<UIObject>(clone, source);
            if (uiObject != null)
                uiObject.m_Group = null;
            clone.Remove<Unlockable>();
            clone.Remove<ManualUnlockable>();
        }

        private static void HideFromAssetBrowsers(ObjectGeometryPrefab clone, PrefabBase source)
        {
            var category = PrefabCloning.GetOwnedComponent<EditorAssetCategoryOverride>(clone, source);
            if (category == null)
                category = clone.AddComponent<EditorAssetCategoryOverride>();
            category.m_IncludeCategories = new[] { VariantCategory };
            category.m_ExcludeCategories = new[] { FindItCategory };
        }
    }
}
