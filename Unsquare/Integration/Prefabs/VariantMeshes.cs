using System;
using System.Collections.Generic;
using Game.Prefabs;
using Unsquare.Core.Bones;

namespace Unsquare.Integration.Prefabs
{
    /// <summary>A variant's meshes, how they are drawn and what they rely on.</summary>
    internal sealed class VariantMeshes
    {
        public VariantMeshes(int count)
        {
            Infos = new ObjectMeshInfo[count];
        }

        public ObjectMeshInfo[] Infos { get; }
        public MeshRendering Rendering { get; set; } = MeshRendering.Plain;

        /// <summary>Why Auto chose bones or baking; None when forced or the meshes are unchanged.</summary>
        public MeshChoice Choice { get; set; } = MeshChoice.None;

        /// <summary>Poses and bent bounds of the meshes drawn with bones, or null if none are.</summary>
        public VariantBones Bones { get; set; }

        /// <summary>Names of the geometry assets, incl. LODs.</summary>
        public HashSet<string> Assets { get; } = new(StringComparer.Ordinal);

        /// <summary>The rigs the plan uses, whether the meshes ended up on them or baked.</summary>
        public List<string> PlannedRigs { get; } = new();
    }
}
