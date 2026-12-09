using System;
using Unity.Mathematics;
using Unsquare.Core.Deformation;

namespace Unsquare.Core.Bones
{
    /// <summary>
    /// Bone order of a bone variant with P pieces: parents 0..P−1 (translation, U, Σ), then children P..2P−1
    /// (Vᵀ), child P+k under parent k. Vertices name their piece's child, which must fit in one byte.
    /// </summary>
    public static class BoneLayout
    {
        public const int MaxBones = 256;

        public static int BoneCount(int pieces) => 2 * pieces;

        public static int VertexBone(int piece, int pieces) => pieces + piece;

        /// <summary>
        /// Each piece's map in mesh-local space (the bones act on local vertices); false if a piece folds or the
        /// plan has too many pieces.
        /// </summary>
        public static bool TryLocalPoses(BonePlan plan, in SubmeshTransform transform, out AffinePose[] poses)
        {
            if (plan == null)
                throw new ArgumentNullException(nameof(plan));
            poses = null;
            if (BoneCount(plan.Pieces.Length) > MaxBones)
                return false;
            var toBuilding = new float4x4(transform.Rotation, transform.Position);
            var toLocal = math.fastinverse(toBuilding);
            var result = new AffinePose[plan.Pieces.Length];
            for (int k = 0; k < result.Length; k++)
            {
                if (!AffineSplit.TrySplit(math.mul(toLocal, math.mul(plan.Pieces[k], toBuilding)), out result[k]))
                    return false;
            }
            poses = result;
            return true;
        }
    }
}
