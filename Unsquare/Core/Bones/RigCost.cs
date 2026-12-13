using System;

namespace Unsquare.Core.Bones
{
    /// <summary>
    /// Bones or bake by mesh memory: a bake costs one mesh per shape, a rig one cut mesh with a bone stream shared by
    /// every shape on it. Bones pay off once the shapes sharing a rig reach its size in bakes (BonePerformance.md).
    /// </summary>
    public static class RigCost
    {
        /// <summary>
        /// A rig's memory in bakes of its mesh (all LODs) before one was measured: vertex-weighted cut factors of
        /// 9 Dec times 42 B per vertex plus the 20 B bone stream, over 42 B.
        /// </summary>
        public static float DefaultRatio(BoneTier tier) => tier switch
        {
            BoneTier.Affine => 1.5f,
            BoneTier.Grid3 => 1.9f,
            BoneTier.Grid6 => 2.4f,
            _ => throw new ArgumentException($"Unknown bone tier {tier}.", nameof(tier))
        };

        /// <summary>A measured rig's memory in bakes: its bytes over those of the source meshes it was cut from.</summary>
        public static float Ratio(long rigBytes, long sourceBytes)
        {
            if (rigBytes <= 0)
                throw new ArgumentException("Rig bytes must be positive.", nameof(rigBytes));
            if (sourceBytes <= 0)
                throw new ArgumentException("Source bytes must be positive.", nameof(sourceBytes));
            return (float)((double)rigBytes / sourceBytes);
        }

        /// <summary>
        /// True when <paramref name="shapes"/> on one rig (this one included) take no more memory than baking each;
        /// a tie goes to bones, which also draw their shapes in one batch group.
        /// </summary>
        public static bool PrefersBones(int shapes, float ratio)
        {
            if (shapes < 1)
                throw new ArgumentException("A rig has at least the shape asking.", nameof(shapes));
            if (!(ratio > 0f))
                throw new ArgumentException("The ratio must be positive.", nameof(ratio));
            return shapes >= ratio;
        }
    }
}
