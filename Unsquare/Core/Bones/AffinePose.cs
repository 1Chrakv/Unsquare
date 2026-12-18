using Unity.Mathematics;

namespace Unsquare.Core.Bones
{
    /// <summary>
    /// An affine map as two bones: a parent with translation, rotation U and scale Σ and a child with rotation Vᵀ,
    /// so the chain is p ↦ U Σ Vᵀ p + t. Bones are translation, rotation and scale only; this carries shear too.
    /// </summary>
    public readonly struct AffinePose
    {
        public AffinePose(float3 translation, quaternion u, float3 scale, quaternion vTransposed)
        {
            Translation = translation;
            U = u;
            Scale = scale;
            VTransposed = vTransposed;
        }

        public float3 Translation { get; }
        public quaternion U { get; }
        public float3 Scale { get; }
        public quaternion VTransposed { get; }

        /// <summary>The map the two bones apply, parent ∘ child.</summary>
        public float4x4 ToMatrix() =>
            math.mul(float4x4.TRS(Translation, U, Scale), new float4x4(VTransposed, float3.zero));
    }
}
