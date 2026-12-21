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

        /// <summary>The bone values in layout order: parent k = (t, U, Σ), child P+k = Vᵀ.</summary>
        public static BoneValue[] Values(AffinePose[] poses)
        {
            if (poses == null)
                throw new ArgumentNullException(nameof(poses));
            int count = poses.Length;
            var values = new BoneValue[BoneCount(count)];
            for (int k = 0; k < count; k++)
            {
                var pose = poses[k];
                values[k] = new BoneValue(pose.Translation, pose.U, pose.Scale);
                values[count + k] = new BoneValue(float3.zero, pose.VTransposed, new float3(1f));
            }
            return values;
        }

        /// <summary>The map each bone gives its vertices: parents alone, child P+k after its parent k.</summary>
        public static float4x4[] SkinMatrices(BoneValue[] layout)
        {
            if (layout == null)
                throw new ArgumentNullException(nameof(layout));
            int pieces = layout.Length / 2;
            var skin = new float4x4[layout.Length];
            for (int b = 0; b < layout.Length; b++)
            {
                var own = layout[b].ToMatrix();
                skin[b] = b < pieces ? own : math.mul(layout[b - pieces].ToMatrix(), own);
            }
            return skin;
        }
    }
}
