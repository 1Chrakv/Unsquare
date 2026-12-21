using NUnit.Framework;
using Unsquare.Core.Bones;

namespace Unsquare.Tests.Bones
{
    public class RigDemandTests
    {
        [Test]
        public void Shapes_NothingPlanned_CountsOnlySelf()
        {
            var demand = new RigDemand<int>();
            Assert.That(demand.Shapes("rig", "UQ_a"), Is.EqualTo(1));
        }

        [Test]
        public void Shapes_OtherVariantWithBuilding_Counts()
        {
            var demand = new RigDemand<int>();
            demand.SetRigs("UQ_a", new[] { "rig" });
            demand.Assign(1, "UQ_a");
            Assert.That(demand.Shapes("rig", "UQ_b"), Is.EqualTo(2));
        }

        [Test]
        public void Shapes_VariantWithoutBuildings_DoesNotCount()
        {
            var demand = new RigDemand<int>();
            demand.SetRigs("UQ_a", new[] { "rig" });
            Assert.That(demand.Shapes("rig", "UQ_b"), Is.EqualTo(1));
        }

        [Test]
        public void Shapes_SelfAlreadyCounted_NotTwice()
        {
            var demand = new RigDemand<int>();
            demand.SetRigs("UQ_a", new[] { "rig" });
            demand.Assign(1, "UQ_a");
            demand.Assign(2, "UQ_a");
            Assert.That(demand.Shapes("rig", "UQ_a"), Is.EqualTo(1));
        }

        [Test]
        public void Shapes_OnlyBuildingIsExcluded_OldShapeOfADragDoesNotCount()
        {
            var demand = new RigDemand<int>();
            demand.SetRigs("UQ_step1", new[] { "rig" });
            demand.Assign(7, "UQ_step1");
            Assert.That(demand.Shapes("rig", "UQ_step2", new[] { 7 }), Is.EqualTo(1));
        }

        [Test]
        public void Shapes_ExcludedBuildingSharesVariant_OthersStillCount()
        {
            var demand = new RigDemand<int>();
            demand.SetRigs("UQ_a", new[] { "rig" });
            demand.Assign(7, "UQ_a");
            demand.Assign(8, "UQ_a");
            Assert.That(demand.Shapes("rig", "UQ_b", new[] { 7 }), Is.EqualTo(2));
        }

        [Test]
        public void Assign_MovesBuildingOffItsOldVariant()
        {
            var demand = new RigDemand<int>();
            demand.SetRigs("UQ_a", new[] { "rig" });
            demand.Assign(1, "UQ_a");
            demand.Assign(1, null);
            Assert.That(demand.Shapes("rig", "UQ_b"), Is.EqualTo(1));
        }

        [Test]
        public void SetRigs_Replan_LeavesTheOldRig()
        {
            var demand = new RigDemand<int>();
            demand.SetRigs("UQ_a", new[] { "rig3" });
            demand.Assign(1, "UQ_a");
            demand.SetRigs("UQ_a", new[] { "rig6" });
            Assert.That(demand.Shapes("rig3", "UQ_b"), Is.EqualTo(1));
            Assert.That(demand.Shapes("rig6", "UQ_b"), Is.EqualTo(2));
        }

        [Test]
        public void SetRigs_DuplicateRigs_CountOnce()
        {
            var demand = new RigDemand<int>();
            demand.SetRigs("UQ_a", new[] { "rig", "rig" });
            demand.Assign(1, "UQ_a");
            Assert.That(demand.Shapes("rig", "UQ_b"), Is.EqualTo(2));
        }

        [Test]
        public void ClearBuildings_KeepsRigsOfVariants()
        {
            var demand = new RigDemand<int>();
            demand.SetRigs("UQ_a", new[] { "rig" });
            demand.Assign(1, "UQ_a");
            demand.ClearBuildings();
            Assert.That(demand.Shapes("rig", "UQ_b"), Is.EqualTo(1));
            demand.Assign(2, "UQ_a");
            Assert.That(demand.Shapes("rig", "UQ_b"), Is.EqualTo(2));
        }
    }
}
