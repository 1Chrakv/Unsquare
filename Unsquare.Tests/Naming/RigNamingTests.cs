using NUnit.Framework;
using Unity.Mathematics;
using Unsquare.Core.Bones;
using Unsquare.Core.Deformation;
using Unsquare.Core.Naming;

namespace Unsquare.Tests.Naming
{
    public class RigNamingTests
    {
        private static readonly float3 Min = new(-12f, -2.9f, -24f);
        private static readonly float3 Max = new(12f, 20.3f, 24f);
        private static readonly SubmeshTransform Placement = new(new float3(0f, 0.5f, 1f), quaternion.RotateY(0.5f));

        [Test]
        public void Key_Affine_DependsOnTheMeshOnly()
        {
            Assert.That(RigNaming.Key(BoneTier.Affine, Min, Max, Placement), Is.EqualTo("affine"));
            Assert.That(RigNaming.Key(BoneTier.Affine, Max, Max + 1f, SubmeshTransform.Identity), Is.EqualTo("affine"));
        }

        [Test]
        public void Key_Grid_HoldsTierBoxAndPlacementInCentimetres()
        {
            Assert.That(RigNaming.Key(BoneTier.Grid6, Min, Max, Placement),
                Is.EqualTo("grid6|-1200,-290,-2400|1200,2030,2400|at0,50,100|rot0,2474,0,9689"));
        }

        [Test]
        public void Hash_IsStable()
        {
            // Rig asset names are on disk: this value must never change.
            var key = RigNaming.Key(BoneTier.Grid3, Min, Max, SubmeshTransform.Identity);
            Assert.That(AssetNaming.AssetName(RigNaming.Hash("GER_ResidentialMedium07_L1_3x6 Mesh", key)),
                Is.EqualTo("UQ_642568964f6b5c12"));
        }

        [Test]
        public void Hash_DiffersPerTierAndFromBakedAssets()
        {
            var grid3 = RigNaming.Hash("Mesh", RigNaming.Key(BoneTier.Grid3, Min, Max, Placement));
            var grid6 = RigNaming.Hash("Mesh", RigNaming.Key(BoneTier.Grid6, Min, Max, Placement));
            var affine = RigNaming.Hash("Mesh", RigNaming.Key(BoneTier.Affine, Min, Max, Placement));
            Assert.That(grid3, Is.Not.EqualTo(grid6));
            Assert.That(grid3, Is.Not.EqualTo(affine));
            Assert.That(affine, Is.Not.EqualTo(AssetNaming.Hash("Mesh", "affine")));
            Assert.That(AssetNaming.IsOwnAssetName(AssetNaming.AssetName(grid3)), Is.True);
        }
    }
}
