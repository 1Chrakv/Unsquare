using Unity.Mathematics;

namespace Unsquare.Core.Bones
{
    /// <summary>One bone's local pose (the game's bone fields): translation, rotation and scale.</summary>
    public readonly struct BoneValue
    {
        public BoneValue(float3 position, quaternion rotation, float3 scale)
        {
            Position = position;
            Rotation = rotation;
            Scale = scale;
        }

        public float3 Position { get; }
        public quaternion Rotation { get; }
        public float3 Scale { get; }

        public float4x4 ToMatrix() => float4x4.TRS(Position, Rotation, Scale);
    }
}
