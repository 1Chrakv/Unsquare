using System;
using System.Collections.Generic;
using Game.Prefabs;
using Unsquare.Core.Bones;
using Unsquare.Core.Cage;
using Unsquare.Core.Deformation;
using Unsquare.Core.Naming;
using Unsquare.Core.Options;

namespace Unsquare.Integration.Prefabs
{
    /// <summary>
    /// Decides per variant and mesh between bones and baking, and gets the meshes from <see cref="RigPrefabBuilder"/>
    /// or <see cref="RenderVariantBuilder"/>.
    /// </summary>
    internal sealed class VariantMeshBuilder
    {
        private readonly RigPrefabBuilder _rigs;
        private readonly RenderVariantBuilder _bakes;

        public VariantMeshBuilder(RigPrefabBuilder rigs, RenderVariantBuilder bakes)
        {
            _rigs = rigs;
            _bakes = bakes;
        }

        /// <param name="rigShapes">Shapes in the city that would share a rig (by name), this one included; Auto
        /// bakes a mesh whose rig isn't shared enough to save memory (<see cref="RigCost"/>).</param>
        /// <param name="bonesRefused">Forced bones can't bend a mesh; nothing was baked in its place.</param>
        public bool TryBuild(VariantRequest request, PipelineOptions options, Func<string, int> rigShapes,
            out VariantMeshes meshes, out bool bonesRefused)
        {
            bonesRefused = false;
            var sources = request.BasePrefab.m_Meshes;
            meshes = new VariantMeshes(sources.Length);
            for (int i = 0; i < sources.Length; i++)
                meshes.Infos[i] = PrefabCloning.ShallowCopy(sources[i]);
            if (request.MeshOffsets.IsIdentity)
            {
                // Only the lot is deformed: the base meshes fit as they are, no bake and no assets.
                Mod.Log.Info($"Meshes of {request.VariantName}: undeformed, reusing the base meshes");
                return true;
            }

            var plan = PlanBones(request, options, out var noPlanReason, out string report);
            Mod.Log.Info($"Meshes of {request.VariantName}: {report}");
            bool forceBones = request.Spec.Method == MeshMethod.Bones;
            if (forceBones && !CanForceBones(request, plan))
            {
                bonesRefused = true;
                return false;
            }
            bool twisted = request.TwistMeters > options.CoarseLodTwistMeters;
            Mod.Log.Info($"LODs of {request.VariantName}: twist {request.TwistMeters:0.00} m, coarsest LOD " +
                         (twisted ? "dropped where baked" : "kept"));

            bool onlyShared = request.Spec.Method == MeshMethod.Auto && options.BonesOnlyWhenShared;
            if (!TryDeform(request, plan, forceBones, twisted, onlyShared ? rigShapes : null, meshes,
                    out bool anyNotShared))
            {
                bonesRefused = forceBones;
                return false;
            }
            bool usesBones = meshes.Bones != null;
            meshes.Rendering = usesBones ? MeshRendering.Bones : MeshRendering.Baked;
            if (request.Spec.Method == MeshMethod.Auto)
                meshes.Choice = MeshChoices.Of(noPlanReason, usesBones, onlyShared, anyNotShared);
            return true;
        }

        /// <summary>
        /// Adds the rigs <see cref="TryBuild"/> would plan, without building anything; lets a load count every saved
        /// shape per rig before the first variant decides.
        /// </summary>
        public static void PlanRigs(VariantRequest request, PipelineOptions options, ICollection<string> rigs)
        {
            if (request.MeshOffsets.IsIdentity || request.BasePrefab.m_Meshes == null)
                return;
            var plan = PlanBones(request, options, out _, out _);
            if (plan == null)
                return;
            foreach (var info in request.BasePrefab.m_Meshes)
            {
                if (!(info.m_Mesh is RenderPrefab render))
                    continue;
                var transform = new SubmeshTransform(info.m_Position, info.m_Rotation);
                if (BoneLayout.TryLocalPoses(plan, transform, out _))
                    rigs.Add(RigPrefabBuilder.RigName(render, transform, plan));
            }
        }

        // From the cage, the method and the tolerance only, so every machine plans a shape the same way; whether a
        // mesh then takes bones depends on the city (RigCost). Null: no plan; noPlanReason says why for Auto.
        private static BonePlan PlanBones(VariantRequest request, PipelineOptions options,
            out MeshChoice? noPlanReason, out string report)
        {
            var method = request.Spec.Method;
            bool forced = method == MeshMethod.Bones;
            noPlanReason = MeshChoice.TooBent;
            if (method == MeshMethod.Bake)
            {
                report = "baked, always baked";
                return null;
            }
            if (!forced && !options.BendWithBones)
            {
                noPlanReason = MeshChoice.BonesOff;
                report = "baked, bones off";
                return null;
            }
            if (!CageKernel.TryFrom(request.Meshes, out var kernel))
            {
                report = (forced ? "forced bones refused" : "baked") + ", not a plain cage";
                return null;
            }

            float tolerance = options.BoneToleranceMeters;
            if (forced
                    ? BonePlanner.TryPlanForced(kernel, tolerance, out var plan, out string tiers)
                    : BonePlanner.TryPlan(kernel, tolerance, out plan, out tiers))
            {
                noPlanReason = null;
                report = $"{(forced ? "forced bones," : "bone plan")} {plan} ({tiers})";
                return plan;
            }
            report = forced
                ? $"forced bones refused, every bone tier folds ({tiers})"
                : FormattableString.Invariant($"baked, no bone plan within {tolerance} m ({tiers})");
            return null;
        }

        // Checked before any rig is built, so a refused shape leaves no assets behind.
        private static bool CanForceBones(VariantRequest request, BonePlan plan)
        {
            if (plan == null)
                return false;
            foreach (var info in request.BasePrefab.m_Meshes)
            {
                if (!(info.m_Mesh is RenderPrefab render))
                    continue;
                string problem = !BonedPrefab.CanRigWithLods(render) ? $"{render.name} has its own bones"
                    : !BoneLayout.TryLocalPoses(plan, new SubmeshTransform(info.m_Position, info.m_Rotation), out _)
                        ? $"a piece folds in {render.name}"
                        : null;
                if (problem == null)
                    continue;
                Mod.Log.Info($"Meshes of {request.VariantName}: forced bones refused, {problem}");
                return false;
            }
            return true;
        }

        // rigShapes null: every mesh the plan can pose takes bones (forced, or the share rule is off).
        private bool TryDeform(VariantRequest request, BonePlan plan, bool forceBones, bool twisted,
            Func<string, int> rigShapes, VariantMeshes meshes, out bool anyNotShared)
        {
            anyNotShared = false;
            string deformKey = DeformKey.Create(request.LotBox, request.MeshOffsets);
            for (int i = 0; i < meshes.Infos.Length; i++)
            {
                var info = meshes.Infos[i];
                if (!(info.m_Mesh is RenderPrefab render))
                    continue;
                var transform = new SubmeshTransform(info.m_Position, info.m_Rotation);
                // A piece folding in this mesh's frame can't be posed: that mesh bakes (forced bones checked before).
                if (plan != null && BoneLayout.TryLocalPoses(plan, transform, out var poses))
                {
                    string rigName = RigPrefabBuilder.RigName(render, transform, plan);
                    meshes.PlannedRigs.Add(rigName);
                    if (rigShapes != null && !IsShared(request, render, transform, plan, rigShapes(rigName)))
                        anyNotShared = true;
                    else if (TryRig(request, i, render, transform, plan, poses, meshes))
                        continue;
                    else
                        Mod.Log.Warn($"Mesh {render.name} of {request.VariantName}: no rig, " +
                                     (forceBones ? "forced bones refused" : "baked instead"));
                }
                if (forceBones)
                    return false;
                var baked = _bakes.GetOrBuild(render, transform, request.Meshes, deformKey, twisted, meshes.Assets);
                if (baked == null)
                    return false;
                info.m_Mesh = baked;
            }
            return true;
        }

        // Rigs keep the coarsest LOD even when twisted: its cut pieces follow the shape like the finer ones.
        private bool TryRig(VariantRequest request, int index, RenderPrefab render, in SubmeshTransform transform,
            BonePlan plan, AffinePose[] poses, VariantMeshes meshes)
        {
            var rig = _rigs.GetOrBuild(render, transform, plan, meshes.Assets);
            if (rig == null)
                return false;
            meshes.Infos[index].m_Mesh = rig;
            meshes.Bones ??= new VariantBones();
            meshes.Bones.Add(index, rig, BoneLayout.Values(poses),
                BonedPrefab.DeformedBounds(render.bounds, transform, request.Meshes, plan.Error));
            return true;
        }

        // Bones only where enough shapes share the rig to outweigh its cut, widened mesh (BoneVariants.md).
        private bool IsShared(VariantRequest request, RenderPrefab render, in SubmeshTransform transform,
            BonePlan plan, int shapes)
        {
            float ratio = _rigs.RigRatio(render, transform, plan);
            bool shared = RigCost.PrefersBones(shapes, ratio);
            Mod.Log.Info(FormattableString.Invariant(
                $"Mesh {render.name} of {request.VariantName}: {(shared ? "bones" : "baked")}, {shapes} shapes on its rig, rig = {ratio:0.00} bakes"));
            return shared;
        }
    }
}
