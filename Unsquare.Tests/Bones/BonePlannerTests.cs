using NUnit.Framework;
using Unity.Mathematics;
using Unsquare.Core.Bones;
using Unsquare.Core.Cage;
using Unsquare.Core.Deformation;

namespace Unsquare.Tests.Bones
{
    public class BonePlannerTests
    {
        // The fixture row house's lot box.
        internal static readonly CageBox Box = new(new float3(-12f, -2.9f, -24f), new float3(12f, 20.3f, 24f));

        // One vertical edge (+x, +z) moved outward: a plan trapezoid.
        internal static CageKernel Trapezoid(float meters) => new(Box, CageOffsets.Identity
            .Move(CageHandle.Corner(5), new float3(meters, 0f, 0f))
            .Move(CageHandle.Corner(7), new float3(meters, 0f, 0f)));

        private const float Tolerance = 0.05f;

        [Test]
        public void TryPlan_AffineCage_PicksAffineWithoutError()
        {
            // A whole face moved by one vector, and a stretch with shear on the 0.1 m grid: both affine.
            var offsets = CageOffsets.Identity.Move(CageHandle.Face(1), new float3(4f, 0f, 0f));
            var stretchAndShear = CageOffsets.Identity;
            for (int corner = 0; corner < 8; corner++)
            {
                var u = Box.Corner(corner) - Box.Min;
                stretchAndShear = stretchAndShear.Move(CageHandle.Corner(corner),
                    new float3(0.25f * u.x + 0.5f * u.y, -0.25f * u.y, 0.125f * u.x));
            }
            Assert.That(BonePlanner.TryPlan(new CageKernel(Box, stretchAndShear), Tolerance, out var plan, out _), Is.True);
            Assert.That(plan.Tier, Is.EqualTo(BoneTier.Affine));
            Assert.That(plan.Error, Is.LessThan(0.01f));
            Assert.That(BonePlanner.TryPlan(new CageKernel(Box, offsets), Tolerance, out plan, out _), Is.True);
            Assert.That(plan.Tier, Is.EqualTo(BoneTier.Affine));
        }

        [Test]
        public void TryPlan_Trapezoid6m_PicksSixBySix()
        {
            Assert.That(BonePlanner.TryPlan(Trapezoid(6f), Tolerance, out var plan, out string report), Is.True, report);
            Assert.That(plan.Tier, Is.EqualTo(BoneTier.Grid6));
            Assert.That(plan.Error, Is.EqualTo(0.042f).Within(0.002f));
            Assert.That(plan.Pieces.Length, Is.EqualTo(72));
            StringAssert.StartsWith("affine 1.500 m; 3x3 0.167 m; 6x6 0.042 m", report);
        }

        [Test]
        public void TryPlan_Trapezoid1Point5m_PicksThreeByThree()
        {
            Assert.That(BonePlanner.TryPlan(Trapezoid(1.5f), Tolerance, out var plan, out _), Is.True);
            Assert.That(plan.Tier, Is.EqualTo(BoneTier.Grid3));
        }

        [Test]
        public void TryPlan_LooserTolerance_PicksCheaperTier()
        {
            Assert.That(BonePlanner.TryPlan(Trapezoid(6f), 0.2f, out var plan, out _), Is.True);
            Assert.That(plan.Tier, Is.EqualTo(BoneTier.Grid3));
        }

        [Test]
        public void TryPlan_ColumnsOfDifferentHeight_IsRefused()
        {
            var raisedCorner = new CageKernel(Box, CageOffsets.Identity.Move(CageHandle.Corner(7), new float3(0f, 6f, 0f)));
            Assert.That(BonePlanner.TryPlan(raisedCorner, Tolerance, out var plan, out string report), Is.False);
            Assert.That(plan, Is.Null);
            StringAssert.Contains("6x6", report);
        }

        [Test]
        public void TryPlan_TopEdgeMoved_IsRefused()
        {
            var lean = new CageKernel(Box, CageOffsets.Identity
                .Move(CageHandle.Corner(3), new float3(3f, 0f, 0f))
                .Move(CageHandle.Corner(7), new float3(3f, 0f, 0f)));
            Assert.That(BonePlanner.TryPlan(lean, Tolerance, out _, out _), Is.False);
        }

        [Test]
        public void TryPlan_Folded_IsRefused()
        {
            // The +x,+z column crosses the -x side: the corner cells fold.
            var folded = new CageKernel(Box, CageOffsets.Identity
                .Move(CageHandle.Corner(5), new float3(-40f, 0f, 0f))
                .Move(CageHandle.Corner(7), new float3(-40f, 0f, 0f)));
            Assert.That(BonePlanner.TryPlan(folded, Tolerance, out _, out _), Is.False);
        }

        [Test]
        public void TryPlan_SameInputs_SamePlan()
        {
            BonePlanner.TryPlan(Trapezoid(6f), Tolerance, out var a, out _);
            BonePlanner.TryPlan(Trapezoid(6f), Tolerance, out var b, out _);
            Assert.That(b.Tier, Is.EqualTo(a.Tier));
            Assert.That(b.Pieces, Is.EqualTo(a.Pieces));
        }

        [Test]
        public void TryPlan_TranslatedKernel_PlansInItsFrame()
        {
            var shifted = Trapezoid(6f).Shifted(new float3(5f, 0f, -3f));
            Assert.That(BonePlanner.TryPlan(shifted, Tolerance, out var plan, out _), Is.True);
            Assert.That(math.distance(plan.BoxMin, Box.Min - new float3(5f, 0f, -3f)), Is.LessThan(1e-4f));
        }

        [Test]
        public void TryPlanForced_TopEdgeMoved_PicksLowestErrorBeyondTolerance()
        {
            var lean = new CageKernel(Box, CageOffsets.Identity
                .Move(CageHandle.Corner(3), new float3(3f, 0f, 0f))
                .Move(CageHandle.Corner(7), new float3(3f, 0f, 0f)));
            Assert.That(BonePlanner.TryPlanForced(lean, Tolerance, out var plan, out string report), Is.True);
            Assert.That(plan.Error, Is.GreaterThan(Tolerance));
            foreach (var tier in new[] { BoneTier.Affine, BoneTier.Grid3, BoneTier.Grid6 })
            {
                var pieces = tier == BoneTier.Affine ? null : new PlanGrid(Box.Min, Box.Max, (int)tier).FitPieces(lean);
                if (pieces == null)
                    continue;
                float error = BonePlanner.MeasureError(new BonePlan(tier, Box.Min, Box.Max, pieces, 0f), lean);
                Assert.That(plan.Error, Is.LessThanOrEqualTo(error + 1e-5f), report);
            }
        }

        [Test]
        public void TryPlanForced_WithinTolerance_PicksTheSameTierAsTryPlan()
        {
            BonePlanner.TryPlan(Trapezoid(1.5f), Tolerance, out var auto, out _);
            Assert.That(BonePlanner.TryPlanForced(Trapezoid(1.5f), Tolerance, out var forced, out _), Is.True);
            Assert.That(forced.Tier, Is.EqualTo(auto.Tier));
            Assert.That(forced.Tier, Is.EqualTo(BoneTier.Grid3));
        }

        [Test]
        public void TryPlanForced_AffineCage_PicksAffine()
        {
            var stretch = new CageKernel(Box, CageOffsets.Identity
                .Move(CageHandle.Corner(1), new float3(4f, 0f, 0f))
                .Move(CageHandle.Corner(3), new float3(4f, 0f, 0f))
                .Move(CageHandle.Corner(5), new float3(4f, 0f, 0f))
                .Move(CageHandle.Corner(7), new float3(4f, 0f, 0f)));
            Assert.That(BonePlanner.TryPlanForced(stretch, Tolerance, out var plan, out _), Is.True);
            Assert.That(plan.Tier, Is.EqualTo(BoneTier.Affine));
        }

        [Test]
        public void TryPlanForced_Mirrored_IsRefused()
        {
            // The whole +x side crosses the -x side: every piece of every tier folds.
            float width = Box.Max.x - Box.Min.x;
            var mirrored = new CageKernel(Box, CageOffsets.Identity
                .Move(CageHandle.Corner(1), new float3(-2f * width, 0f, 0f))
                .Move(CageHandle.Corner(3), new float3(-2f * width, 0f, 0f))
                .Move(CageHandle.Corner(5), new float3(-2f * width, 0f, 0f))
                .Move(CageHandle.Corner(7), new float3(-2f * width, 0f, 0f)));
            Assert.That(BonePlanner.TryPlanForced(mirrored, Tolerance, out var plan, out string report), Is.False);
            Assert.That(plan, Is.Null);
            StringAssert.Contains("folded", report);
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(float.NaN)]
        public void TryPlan_InvalidTolerance_Throws(float tolerance)
        {
            Assert.Throws<System.ArgumentException>(() => BonePlanner.TryPlan(Trapezoid(1f), tolerance, out _, out _));
        }
    }
}
