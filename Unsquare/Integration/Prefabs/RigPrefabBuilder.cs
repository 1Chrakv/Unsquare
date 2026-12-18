using System;
using System.Collections.Generic;
using System.Diagnostics;
using Colossal.IO.AssetDatabase;
using Game.Prefabs;
using Unsquare.Core.Bones;
using Unsquare.Core.Deformation;
using Unsquare.Core.Naming;
using Unsquare.Integration.Assets;
using Unsquare.Integration.Meshes;
using Object = UnityEngine.Object;

namespace Unsquare.Integration.Prefabs
{
    /// <summary>
    /// Builds the render prefabs that bones bend (incl. LODs): one per rig, at rest, shared by every shape of it.
    /// The shape is in each building's bones (<see cref="Systems.BonePoseSystem"/>). Cached for the session.
    /// </summary>
    internal sealed class RigPrefabBuilder
    {
        private const string RigSuffix = "-rig";

        private readonly GeometryCache _geometry;
        private readonly SourceMeshCache _sources;
        private readonly Dictionary<string, BuiltRender> _cache = new(StringComparer.Ordinal);

        public RigPrefabBuilder(GeometryCache geometry, SourceMeshCache sources)
        {
            _geometry = geometry;
            _sources = sources;
        }

        /// <summary>The mesh's rig, or null if it can't take bones; adds the assets it relies on.</summary>
        public RenderPrefab GetOrBuild(RenderPrefab source, in SubmeshTransform transform, BonePlan plan,
            ISet<string> usedAssets) =>
            BonedPrefab.CanRig(source) ? GetOrBuild(source, transform, plan).Use(usedAssets) : null;

        /// <summary>The rig asset a mesh draws with this plan; every shape of the plan's rig shares it.</summary>
        public static string RigName(RenderPrefab source, in SubmeshTransform transform, BonePlan plan) =>
            AssetNaming.AssetName(RigHash(source, transform, plan));

        /// <summary>
        /// Memory of the mesh's rig (with its LODs) in bakes of it: measured when every rig of the chain was built
        /// once, else the tier's estimate.
        /// </summary>
        public float RigRatio(RenderPrefab source, in SubmeshTransform transform, BonePlan plan)
        {
            long rigBytes = 0, sourceBytes = 0;
            if (!AddSizes(source, transform, plan, ref rigBytes, ref sourceBytes))
                return RigCost.DefaultRatio(plan.Tier);
            if (source.TryGet(out LodProperties lod) && lod.m_LodMeshes != null)
            {
                foreach (var lodSource in lod.m_LodMeshes)
                {
                    if (lodSource != null && !AddSizes(lodSource, transform, plan, ref rigBytes, ref sourceBytes))
                        return RigCost.DefaultRatio(plan.Tier);
                }
            }
            return RigCost.Ratio(rigBytes, sourceBytes);
        }

        private bool AddSizes(RenderPrefab source, in SubmeshTransform transform, BonePlan plan, ref long rigBytes,
            ref long sourceBytes)
        {
            if (!_geometry.RigSizes.TryGet(RigName(source, transform, plan), out long rig, out long sourceSize))
                return false;
            rigBytes += rig;
            sourceBytes += sourceSize;
            return true;
        }

        private static StableHash RigHash(RenderPrefab source, in SubmeshTransform transform, BonePlan plan) =>
            RigNaming.Hash(source.name, RigNaming.Key(plan.Tier, plan.BoxMin, plan.BoxMax, transform));

        private BuiltRender GetOrBuild(RenderPrefab source, in SubmeshTransform transform, BonePlan plan)
        {
            var hash = RigHash(source, transform, plan);
            string rigName = AssetNaming.AssetName(hash);
            if (_cache.TryGetValue(rigName, out var built))
            {
                if (built.Prefab != null)
                    _geometry.Touch(rigName);
                return built;
            }
            built = TryBuild(source, transform, plan, hash, rigName);
            _cache[rigName] = built;
            return built;
        }

        // Rest bounds and identity poses; LODs are rigs with the same plan.
        private BuiltRender TryBuild(RenderPrefab source, in SubmeshTransform transform, BonePlan plan, StableHash hash,
            string rigName)
        {
            RenderPrefab clone = null;
            try
            {
                var asset = ObtainAsset(source, transform, plan, hash, rigName);
                var assets = new HashSet<string>(StringComparer.Ordinal) { rigName };

                clone = (RenderPrefab)source.Clone(rigName + RigSuffix);
                clone.Remove<ObsoleteIdentifiers>();
                clone.geometryAsset = asset;
                BonedPrefab.AddBones(clone, plan.Pieces.Length);
                if (TryRigLods(clone, source, transform, plan, assets))
                    return new BuiltRender(clone, assets);
            }
            catch (Exception e)
            {
                Mod.Log.Warn($"Building the rig of {source.name} failed: {e.Message}");
            }
            if (clone != null)
                Object.Destroy(clone);
            return BuiltRender.Failed;
        }

        private GeometryAsset ObtainAsset(RenderPrefab source, in SubmeshTransform transform, BonePlan plan,
            StableHash hash, string rigName)
        {
            if (!_geometry.Store.TryGet(hash, out var asset))
                asset = CreateAsset(source, transform, plan, hash, rigName);
            // Rigs are cache entries like baked geometry: evicted when unused, rebuilt on demand.
            if (!_geometry.Bounds.TryGet(rigName, out _))
                _geometry.Bounds.Set(rigName, new MinMaxBounds(source.bounds.min, source.bounds.max));
            _geometry.Touch(rigName);
            return asset;
        }

        private GeometryAsset CreateAsset(RenderPrefab source, in SubmeshTransform transform, BonePlan plan,
            StableHash hash, string rigName)
        {
            var sourceMeshes = _sources.Obtain(source)
                               ?? throw new InvalidOperationException($"{source.name} has no geometry to rig.");
            var watch = Stopwatch.StartNew();
            var rigged = RigMeshBuilder.Build(sourceMeshes, transform, plan);
            int before = 0, after = 0;
            for (int i = 0; i < rigged.Length; i++)
            {
                before += sourceMeshes[i].vertexCount;
                after += rigged[i].vertexCount;
            }
            long sourceBytes = MeshBytes.Of(sourceMeshes), rigBytes = MeshBytes.Of(rigged);
            if (sourceBytes > 0 && rigBytes > 0)
                _geometry.RigSizes.Set(rigName, rigBytes, sourceBytes);
            var asset = _geometry.Create(rigName, hash, rigged);
            Mod.Log.Info($"Rigged {source.name} as {rigName} ({plan.Tier}, {before} -> {after} vertices, " +
                         $"{rigBytes} / {sourceBytes} bytes, {watch.ElapsedMilliseconds} ms).");
            return asset;
        }

        // The building's bones bend every LOD, so each LOD draws its own rig, the coarsest one too.
        private bool TryRigLods(RenderPrefab clone, RenderPrefab source, in SubmeshTransform transform, BonePlan plan,
            ISet<string> assets)
        {
            var lod = PrefabCloning.GetOwnedComponent<LodProperties>(clone, source);
            if (lod == null || lod.m_LodMeshes == null)
                return true;
            var lods = new List<RenderPrefab>(lod.m_LodMeshes.Length);
            foreach (var lodSource in lod.m_LodMeshes)
            {
                if (lodSource == null)
                    continue;
                var rig = GetOrBuild(lodSource, transform, plan, assets);
                if (rig == null)
                    return false;
                lods.Add(rig);
            }
            lod.m_LodMeshes = lods.ToArray();
            return true;
        }
    }
}
