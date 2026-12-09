using System;
using System.Globalization;
using Unity.Mathematics;
using Unsquare.Core.Bones;
using Unsquare.Core.Deformation;

namespace Unsquare.Core.Naming
{
    /// <summary>
    /// Names of rig assets: a base mesh with bone weights, cut along a bone tier's grid, shared by every shape of
    /// the buildings using it. Affine rigs depend on the mesh only; grid rigs also on the box and placement.
    /// </summary>
    public static class RigNaming
    {
        private const string SeedPrefix = "Unsquare:rig:v1:";

        public static string Key(BoneTier tier, float3 boxMin, float3 boxMax, SubmeshTransform transform)
        {
            if (tier == BoneTier.Affine)
                return "affine";
            int4 rotation = (int4)math.round(transform.Rotation.value * 10000f);
            return string.Format(CultureInfo.InvariantCulture, "grid{0}|{1}|{2}|at{3}|rot{4},{5},{6},{7}",
                (int)tier, Centimeters(boxMin), Centimeters(boxMax),
                Centimeters(transform.Position), rotation.x, rotation.y, rotation.z, rotation.w);
        }

        /// <summary>
        /// The rig asset's hash; its name and GUID follow from it like those of baked assets. The seed version is
        /// the rig format: bump it to invalidate every rig, e.g. after changing the cut or the bone stream.
        /// </summary>
        public static StableHash Hash(string renderName, string rigKey)
        {
            if (string.IsNullOrEmpty(renderName))
                throw new ArgumentException("Render name required.", nameof(renderName));
            if (string.IsNullOrEmpty(rigKey))
                throw new ArgumentException("Rig key required.", nameof(rigKey));
            return StableHash.Compute(SeedPrefix + renderName + ":" + rigKey);
        }

        private static string Centimeters(float3 meters)
        {
            int3 cm = (int3)math.round(meters * 100f);
            return string.Format(CultureInfo.InvariantCulture, "{0},{1},{2}", cm.x, cm.y, cm.z);
        }
    }
}
