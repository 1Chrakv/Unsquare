using System.Collections.Generic;
using Unity.Entities;
using Unsquare.Core.Bones;

namespace Unsquare.Integration.Entities
{
    /// <summary>The shape of a variant drawn with bones: how many bones its buildings have and what the rigs' hold.</summary>
    internal sealed class BuildingPose
    {
        public BuildingPose(int boneCount, IReadOnlyList<MeshPose> meshes)
        {
            BoneCount = boneCount;
            Meshes = meshes;
        }

        /// <summary>Bones of all the building's meshes, including ones with bones of their own.</summary>
        public int BoneCount { get; }

        public IReadOnlyList<MeshPose> Meshes { get; }

        /// <summary>One rig's bones: from <see cref="BoneOffset"/> on, in the game's order, not the layout's.</summary>
        public readonly struct MeshPose
        {
            public MeshPose(int boneOffset, Entity mesh, BoneValue[] layout)
            {
                BoneOffset = boneOffset;
                Mesh = mesh;
                Layout = layout;
            }

            public int BoneOffset { get; }
            public Entity Mesh { get; }

            /// <summary>Values in layout order (<see cref="BoneLayout"/>), which is the bones' bind index.</summary>
            public BoneValue[] Layout { get; }
        }
    }
}
