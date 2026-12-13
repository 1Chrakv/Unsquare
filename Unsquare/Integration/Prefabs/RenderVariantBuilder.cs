using System;
using System.Collections.Generic;
using Colossal.IO.AssetDatabase;
using Colossal.Mathematics;
using Game.Prefabs;
using Unsquare.Core.Bones;
using Unsquare.Core.Deformation;
using Unsquare.Core.Naming;
using Unsquare.Core.Persistence;
using Unsquare.Integration.Assets;
using Unsquare.Integration.Meshes;
using Object = UnityEngine.Object;

namespace Unsquare.Integration.Prefabs
{
    /// <summary>
    /// Produces deformed clones of render prefabs (incl. LODs): with a bone plan one render prefab per rig, shared by
    /// every shape of it (the shape is in each building's bones), otherwise backed by baked GeometryAssets. Results
    /// are cached per clone name; failures are cached too so they are not retried every frame.
    /// </summary>
    internal sealed class RenderVariantBuilder
    {
        private const string SkippedLodSuffix = "-fine";
        private const string RigSuffix = "-rig";

        private readonly GeometryAssetStore _store;
        private readonly SourceMeshCache _sources;
        private readonly Dictionary<string, Built> _cache = new(StringComparer.Ordinal);

        public RenderVariantBuilder(GeometryAssetStore store, SourceMeshCache sources)
        {
            _store = store;
            _sources = sources;
        }

        /// <summary>Replaced on every preload; lets restores skip vertex work.</summary>
        public BoundsCache BoundsCache { get; set; } = new();

        /// <summary>Measured rig sizes for the bones-or-bake choice; loaded at the session's first preload.</summary>
        public RigSizeCache RigSizes { get; set; } = new();

        /// <summary>Geometry assets written to disk this session; lets callers report reuse.</summary>
        public int CreatedAssetCount { get; private set; }

        /// <summary>Returns the deformed clone or null; adds every asset name it relies on to <paramref name="usedAssets"/>.</summary>
        /// <param name="bones">The variant's bone plan (one for the mesh and all its LODs), or null to bake.</param>
        /// <param name="skipCoarsestLod">Leaves out the coarsest LOD, whose large triangles can't follow a twist.</param>
        /// <param name="mustRig">Forced bones: return null instead of baking when the mesh can't be rigged.</param>
        /// <param name="rigged">True for a rig render prefab: the building's bones must then carry the shape.</param>
        public RenderPrefab GetOrBuild(RenderPrefab source, in SubmeshTransform transform, IDeformation deformation,
            string deformKey, BonePlan bones, bool mustRig, bool skipCoarsestLod, ISet<string> usedAssets,
            out bool rigged)
        {
            rigged = false;
            if (bones != null && BonedPrefab.CanRig(source))
            {
                var rig = GetOrBuildRig(source, transform, bones);
                if (rig.Prefab != null)
                {
                    rigged = true;
                    return Use(rig, usedAssets);
                }
            }
            if (mustRig)
                return null;
            var hash = AssetNaming.Hash(source.name, DeformKey.ForSubmesh(deformKey, transform));
            string assetName = AssetNaming.AssetName(hash);
            // Both LOD sets may exist in one session (threshold changed), so they need distinct prefab names.
            string cloneName = skipCoarsestLod ? assetName + SkippedLodSuffix : assetName;
            return Use(GetOrBuildBaked(source, transform, deformation, deformKey, skipCoarsestLod, hash, assetName,
                cloneName), usedAssets);
        }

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
            if (!RigSizes.TryGet(RigName(source, transform, plan), out long rig, out long sourceSize))
                return false;
            rigBytes += rig;
            sourceBytes += sourceSize;
            return true;
        }

        private static StableHash RigHash(RenderPrefab source, in SubmeshTransform transform, BonePlan plan) =>
            RigNaming.Hash(source.name, RigNaming.Key(plan.Tier, plan.BoxMin, plan.BoxMax, transform));

        private Built GetOrBuildRig(RenderPrefab source, SubmeshTransform transform, BonePlan plan)
        {
            var rigHash = RigHash(source, transform, plan);
            string rigName = AssetNaming.AssetName(rigHash);
            string cloneName = rigName + RigSuffix;
            if (_cache.TryGetValue(cloneName, out var rig))
            {
                if (rig.Prefab != null)
                    BoundsCache.Touch(rigName, DateTime.UtcNow); // the cache's eviction order
                return rig;
            }
            rig = TryBuildRig(source, transform, plan, rigHash, rigName, cloneName);
            _cache[cloneName] = rig;
            return rig;
        }

        private static RenderPrefab Use(Built built, ISet<string> usedAssets)
        {
            if (built.Prefab == null)
                return null;
            usedAssets.UnionWith(built.Assets);
            return built.Prefab;
        }

        private Built GetOrBuildBaked(RenderPrefab source, SubmeshTransform transform, IDeformation deformation,
            string deformKey, bool skipCoarsestLod, StableHash hash, string assetName, string cloneName)
        {
            if (!_cache.TryGetValue(cloneName, out var built))
            {
                built = TryBuild(source, transform, deformation, deformKey, skipCoarsestLod, hash, assetName,
                    cloneName);
                _cache[cloneName] = built;
            }
            return built;
        }

        /// <summary>Forgets cached results, e.g. after assets were deleted.</summary>
        public void Clear() => _cache.Clear();

        private Built TryBuild(RenderPrefab source, SubmeshTransform transform, IDeformation deformation,
            string deformKey, bool skipCoarsestLod, StableHash hash, string assetName, string cloneName)
        {
            try
            {
                var assets = new HashSet<string>(StringComparer.Ordinal) { assetName };
                var asset = ObtainAsset(source, transform, deformation, hash, assetName, out var bounds);

                var clone = (RenderPrefab)source.Clone(cloneName);
                clone.Remove<ObsoleteIdentifiers>();
                clone.geometryAsset = asset;
                clone.bounds = new Bounds3(bounds.Min, bounds.Max);

                if (!TryDeformLods(clone, source, transform, deformation, deformKey, skipCoarsestLod, assets))
                {
                    Object.Destroy(clone);
                    return Built.Failed;
                }
                return new Built(clone, assets);
            }
            catch (Exception e)
            {
                Mod.Log.Error(e, $"Baking render variant of {source.name} failed.");
                return Built.Failed;
            }
        }

        // Shared by every shape with this rig: rest bounds and identity poses; LODs are rigs with the same plan.
        private Built TryBuildRig(RenderPrefab source, SubmeshTransform transform, BonePlan plan, StableHash rigHash,
            string rigName, string cloneName)
        {
            RenderPrefab clone = null;
            try
            {
                if (BoneLayout.BoneCount(plan.Pieces.Length) > BoneLayout.MaxBones)
                    throw new InvalidOperationException($"The {plan} needs too many bones.");
                var asset = ObtainRig(source, transform, plan, rigHash, rigName);
                var assets = new HashSet<string>(StringComparer.Ordinal) { rigName };

                clone = (RenderPrefab)source.Clone(cloneName);
                clone.Remove<ObsoleteIdentifiers>();
                clone.geometryAsset = asset;
                BonedPrefab.AddBones(clone, plan.Pieces.Length);
                if (!TryRigLods(clone, source, transform, plan, assets))
                {
                    Object.Destroy(clone);
                    return Built.Failed;
                }
                return new Built(clone, assets);
            }
            catch (Exception e)
            {
                Mod.Log.Warn($"Bending {source.name} with bones failed, baking it instead: {e.Message}");
                if (clone != null)
                    Object.Destroy(clone);
                return Built.Failed;
            }
        }

        private GeometryAsset ObtainRig(RenderPrefab source, SubmeshTransform transform, BonePlan plan,
            StableHash rigHash, string rigName)
        {
            if (!_store.TryGet(rigHash, out var asset))
            {
                var sourceMeshes = _sources.Obtain(source)
                                   ?? throw new InvalidOperationException($"{source.name} has no geometry to rig.");
                var watch = System.Diagnostics.Stopwatch.StartNew();
                var rigged = RigMeshBuilder.Build(sourceMeshes, transform, plan);
                int before = 0, after = 0;
                for (int i = 0; i < rigged.Length; i++)
                {
                    before += sourceMeshes[i].vertexCount;
                    after += rigged[i].vertexCount;
                }
                long sourceBytes = MeshBytes.Of(sourceMeshes), rigBytes = MeshBytes.Of(rigged);
                if (sourceBytes > 0 && rigBytes > 0)
                    RigSizes.Set(rigName, rigBytes, sourceBytes);
                asset = _store.Create(rigName, rigHash, rigged); // asset owns the meshes now
                CreatedAssetCount++;
                Mod.Log.Info($"Rigged {source.name} as {rigName} ({plan.Tier}, {before} -> {after} vertices, " +
                             $"{rigBytes} / {sourceBytes} bytes, {watch.ElapsedMilliseconds} ms).");
            }
            // Rigs are cache entries like baked geometry: evicted when unused, rebuilt on demand.
            if (!BoundsCache.TryGet(rigName, out _))
                BoundsCache.Set(rigName, new MinMaxBounds(source.bounds.min, source.bounds.max));
            BoundsCache.Touch(rigName, DateTime.UtcNow);
            return asset;
        }

        private GeometryAsset ObtainAsset(RenderPrefab source, SubmeshTransform transform, IDeformation deformation,
            StableHash hash, string assetName, out MinMaxBounds bounds)
        {
            bool exists = _store.TryGet(hash, out var asset);
            if (exists && BoundsCache.TryGet(assetName, out bounds))
            {
                BoundsCache.Touch(assetName, DateTime.UtcNow); // the cache's eviction order
                return asset;
            }

            var sourceMeshes = _sources.Obtain(source)
                               ?? throw new InvalidOperationException($"{source.name} has no geometry to deform.");
            var meshes = MeshDeformer.DeformCopies(sourceMeshes, transform, deformation, out bounds);
            if (exists)
                MeshDeformer.Destroy(meshes); // only needed the bounds
            else
            {
                asset = _store.Create(assetName, hash, meshes); // asset owns the meshes now
                CreatedAssetCount++;
            }
            BoundsCache.Set(assetName, bounds);
            BoundsCache.Touch(assetName, DateTime.UtcNow);
            return asset;
        }

        // The building's bones bend every LOD, so each LOD draws its own rig; they keep the coarsest LOD.
        private bool TryRigLods(RenderPrefab clone, RenderPrefab source, SubmeshTransform transform, BonePlan plan,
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
                if (!BonedPrefab.CanRig(lodSource))
                    return false;
                var rig = GetOrBuildRig(lodSource, transform, plan);
                if (rig.Prefab == null)
                    return false;
                assets.UnionWith(rig.Assets);
                lods.Add(rig.Prefab);
            }
            lod.m_LodMeshes = lods.ToArray();
            return true;
        }

        // Without deformed LODs the original shape pops back at a distance.
        private bool TryDeformLods(RenderPrefab clone, RenderPrefab source, SubmeshTransform transform,
            IDeformation deformation, string deformKey, bool skipCoarsestLod, ISet<string> assets)
        {
            var lod = PrefabCloning.GetOwnedComponent<LodProperties>(clone, source);
            if (lod == null || lod.m_LodMeshes == null)
                return true;

            int skipped = skipCoarsestLod ? CoarsestIndex(lod.m_LodMeshes) : -1;
            var lods = new List<RenderPrefab>(lod.m_LodMeshes.Length);
            for (int i = 0; i < lod.m_LodMeshes.Length; i++)
            {
                var lodSource = lod.m_LodMeshes[i];
                if (lodSource == null || i == skipped)
                    continue;
                var deformed = GetOrBuild(lodSource, transform, deformation, deformKey, null, false, false, assets,
                    out _);
                if (deformed == null)
                    return false;
                lods.Add(deformed);
            }
            lod.m_LodMeshes = lods.ToArray();
            return true;
        }

        // The game orders LODs by index count, so the coarsest has the fewest; keep at least one LOD.
        private static int CoarsestIndex(RenderPrefab[] lods)
        {
            int coarsest = -1, present = 0;
            for (int i = 0; i < lods.Length; i++)
            {
                if (lods[i] == null)
                    continue;
                present++;
                if (coarsest < 0 || lods[i].indexCount < lods[coarsest].indexCount)
                    coarsest = i;
            }
            return present >= 2 ? coarsest : -1;
        }

        private sealed class Built
        {
            public static readonly Built Failed = new(null, Array.Empty<string>());

            public Built(RenderPrefab prefab, ICollection<string> assets)
            {
                Prefab = prefab;
                Assets = assets;
            }

            public RenderPrefab Prefab { get; }
            public ICollection<string> Assets { get; }
        }
    }
}
