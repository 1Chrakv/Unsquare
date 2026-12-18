using NUnit.Framework;
using Unsquare.Core.Bones;

namespace Unsquare.Tests.Bones
{
    public class RigCostTests
    {
        [Test]
        public void DefaultRatio_GrowsWithTheTier()
        {
            Assert.That(RigCost.DefaultRatio(BoneTier.Affine), Is.LessThan(RigCost.DefaultRatio(BoneTier.Grid3)));
            Assert.That(RigCost.DefaultRatio(BoneTier.Grid3), Is.LessThan(RigCost.DefaultRatio(BoneTier.Grid6)));
        }

        [Test]
        public void PrefersBones_OneOffShape_Bakes()
        {
            foreach (var tier in new[] { BoneTier.Affine, BoneTier.Grid3, BoneTier.Grid6 })
                Assert.That(RigCost.PrefersBones(1, RigCost.DefaultRatio(tier)), Is.False, tier.ToString());
        }

        [Test]
        public void PrefersBones_SecondShape_BonesForAffineAndGrid3Only()
        {
            Assert.That(RigCost.PrefersBones(2, RigCost.DefaultRatio(BoneTier.Affine)), Is.True);
            Assert.That(RigCost.PrefersBones(2, RigCost.DefaultRatio(BoneTier.Grid3)), Is.True);
            Assert.That(RigCost.PrefersBones(2, RigCost.DefaultRatio(BoneTier.Grid6)), Is.False);
            Assert.That(RigCost.PrefersBones(3, RigCost.DefaultRatio(BoneTier.Grid6)), Is.True);
        }

        [Test]
        public void PrefersBones_Tie_GoesToBones()
        {
            Assert.That(RigCost.PrefersBones(2, 2f), Is.True);
        }

        [Test]
        public void Ratio_TowerCutHard_NeedsManyShapes()
        {
            float ratio = RigCost.Ratio(4_400, 1_000);
            Assert.That(ratio, Is.EqualTo(4.4f).Within(1e-6f));
            Assert.That(RigCost.PrefersBones(4, ratio), Is.False);
            Assert.That(RigCost.PrefersBones(5, ratio), Is.True);
        }

        [TestCase(0L, 1L)]
        [TestCase(1L, 0L)]
        public void Ratio_NonPositiveBytes_Throws(long rig, long source)
        {
            Assert.That(() => RigCost.Ratio(rig, source), Throws.ArgumentException);
        }

        [Test]
        public void PrefersBones_InvalidArguments_Throw()
        {
            Assert.That(() => RigCost.PrefersBones(0, 1.5f), Throws.ArgumentException);
            Assert.That(() => RigCost.PrefersBones(1, 0f), Throws.ArgumentException);
            Assert.That(() => RigCost.PrefersBones(1, float.NaN), Throws.ArgumentException);
        }
    }
}
