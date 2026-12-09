using System.Collections.Generic;
using Colossal.Mathematics;
using Game.Prefabs;
using Unsquare.Core.Bones;

namespace Unsquare.Integration.Prefabs
{
    /// <summary>
    /// What a variant drawn with bones needs once its prefab is initialized: per rigged mesh the shared rig render
    /// prefab, this shape's bone values and its bent bounds (the rig keeps the rest bounds).
    /// </summary>
    internal sealed class VariantBones
    {
        private readonly List<RiggedMesh> _meshes = new();

        public IReadOnlyList<RiggedMesh> Meshes => _meshes;

        public void Add(int meshIndex, RenderPrefab rig, BoneValue[] values, Bounds3 bentBounds) =>
            _meshes.Add(new RiggedMesh(meshIndex, rig, values, bentBounds));

        public readonly struct RiggedMesh
        {
            public RiggedMesh(int meshIndex, RenderPrefab rig, BoneValue[] values, Bounds3 bentBounds)
            {
                MeshIndex = meshIndex;
                Rig = rig;
                Values = values;
                BentBounds = bentBounds;
            }

            /// <summary>Index into the variant's <c>m_Meshes</c>.</summary>
            public int MeshIndex { get; }
            public RenderPrefab Rig { get; }
            public BoneValue[] Values { get; }
            /// <summary>Mesh-local bounds of the bent mesh.</summary>
            public Bounds3 BentBounds { get; }
        }
    }
}
