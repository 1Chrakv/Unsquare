using System;
using System.Collections.Generic;
using Game.Prefabs;

namespace Unsquare.Integration.Prefabs
{
    /// <summary>A render prefab built this session and the assets it relies on (incl. LODs), or a failed attempt.</summary>
    internal sealed class BuiltRender
    {
        /// <summary>Cached like a success, so a failure is not retried on every request.</summary>
        public static readonly BuiltRender Failed = new(null, Array.Empty<string>());

        private readonly ICollection<string> _assets;

        public BuiltRender(RenderPrefab prefab, ICollection<string> assets)
        {
            Prefab = prefab;
            _assets = assets;
        }

        public RenderPrefab Prefab { get; }

        /// <summary>The prefab (null if it failed), after adding its assets to <paramref name="usedAssets"/>.</summary>
        public RenderPrefab Use(ISet<string> usedAssets)
        {
            usedAssets.UnionWith(_assets);
            return Prefab;
        }
    }
}
