using System;
using Colossal.IO.AssetDatabase;
using Unsquare.Core.Naming;
using Unsquare.Core.Persistence;
using Mesh = UnityEngine.Mesh;

namespace Unsquare.Integration.Assets
{
    /// <summary>
    /// The geometry assets on disk (baked meshes and rigs) with what is remembered about them between sessions:
    /// bounds, last use and rig sizes. All of it can be rebuilt; nothing here is save-relevant.
    /// </summary>
    internal sealed class GeometryCache
    {
        public GeometryAssetStore Store { get; } = new();

        /// <summary>Bounds and last use per asset; lets restores skip vertex work.</summary>
        public BoundsCache Bounds { get; private set; } = new();

        /// <summary>Measured rig sizes for the bones-or-bake choice.</summary>
        public RigSizeCache RigSizes { get; private set; } = new();

        /// <summary>Geometry assets written to disk this session; lets callers report reuse.</summary>
        public int CreatedCount { get; private set; }

        /// <summary>Reads the cache files, once per session before anything is built.</summary>
        public void Load()
        {
            BoundsCache.Load(ModPaths.BoundsCacheFile, out var bounds);
            Bounds = bounds;
            RigSizeCache.Load(ModPaths.RigSizesFile, out var rigSizes);
            RigSizes = rigSizes;
        }

        public void SaveIfDirty()
        {
            if (Bounds.IsDirty)
                Bounds.Save(ModPaths.BoundsCacheFile);
            if (RigSizes.IsDirty)
                RigSizes.Save(ModPaths.RigSizesFile);
        }

        /// <summary>Saves the meshes as a new asset, which owns them from then on.</summary>
        public GeometryAsset Create(string assetName, StableHash hash, Mesh[] meshes)
        {
            var asset = Store.Create(assetName, hash, meshes);
            CreatedCount++;
            return asset;
        }

        /// <summary>Records a use of an asset: the order in which the cache evicts them.</summary>
        public void Touch(string assetName) => Bounds.Touch(assetName, DateTime.UtcNow);
    }
}
