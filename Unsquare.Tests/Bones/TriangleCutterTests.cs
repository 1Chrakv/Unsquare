using System.Collections.Generic;
using NUnit.Framework;
using Unity.Mathematics;
using Unsquare.Core.Bones;

namespace Unsquare.Tests.Bones
{
    public class TriangleCutterTests
    {
        private static BonePlan Grid3() =>
            BonePlanner.TryPlan(BonePlannerTests.Trapezoid(1.5f), 0.05f, out var plan, out _) ? plan : null;

        private static float2 PlanOf(CutVertex v, float2[] points) =>
            v.Bary.x * points[v.Corners.x] + v.Bary.y * points[v.Corners.y] + v.Bary.z * points[v.Corners.z];

        private static float SignedArea(float2 a, float2 b, float2 c) =>
            0.5f * ((b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y));

        [Test]
        public void Cut_TriangleInsideOnePiece_IsKept()
        {
            var plan = Grid3();
            var points = new[] { new float2(-11f, -23f), new float2(-9f, -23f), new float2(-9f, -21f) };
            var cutter = new TriangleCutter(plan, points);
            var indices = cutter.Cut(new[] { 0, 1, 2 });
            Assert.That(indices, Is.EqualTo(new[] { 0, 1, 2 }));
            Assert.That(cutter.Vertices.TrueForAll(v => v.IsOriginal), Is.True);
        }

        [Test]
        public void Cut_LargeTriangle_EveryPartLiesInItsPieceAndAreaIsKept()
        {
            var plan = Grid3();
            var points = new[] { new float2(-11f, -23f), new float2(11f, -20f), new float2(-2f, 23f) };
            var cutter = new TriangleCutter(plan, points);
            var indices = cutter.Cut(new[] { 0, 1, 2 });
            Assert.That(indices.Length, Is.GreaterThan(3));

            float area = 0f;
            for (int t = 0; t < indices.Length; t += 3)
            {
                var a = cutter.Vertices[indices[t]];
                var b = cutter.Vertices[indices[t + 1]];
                var c = cutter.Vertices[indices[t + 2]];
                Assert.That(b.Piece, Is.EqualTo(a.Piece));
                Assert.That(c.Piece, Is.EqualTo(a.Piece));
                float2 pa = PlanOf(a, points), pb = PlanOf(b, points), pc = PlanOf(c, points);
                float part = SignedArea(pa, pb, pc);
                Assert.That(part, Is.GreaterThanOrEqualTo(-1e-3f), "winding kept");
                area += part;
                Assert.That(plan.PieceAt((pa + pb + pc) / 3f), Is.EqualTo(a.Piece), "centroid in its piece");
            }
            Assert.That(area, Is.EqualTo(SignedArea(points[0], points[1], points[2])).Within(0.01f));
        }

        [Test]
        public void Cut_SharedVertex_IsReusedWithinAPiece()
        {
            var plan = Grid3();
            var points = new[]
            {
                new float2(-6f, -23f), new float2(-5f, -23f), new float2(-5f, -22f), new float2(-6f, -22f),
            };
            var cutter = new TriangleCutter(plan, points);
            cutter.Cut(new[] { 0, 1, 2, 0, 2, 3 });
            Assert.That(cutter.Vertices.Count, Is.EqualTo(4));
        }

        [Test]
        public void Cut_EdgeOnAGridLine_MakesNoSlivers()
        {
            var plan = Grid3();
            // x = -4 is the first vertical grid line of the 24 m wide box.
            var points = new[] { new float2(-4f, -23f), new float2(-4f, -21f), new float2(-6f, -22f) };
            var cutter = new TriangleCutter(plan, points);
            var indices = cutter.Cut(new[] { 0, 1, 2 });
            Assert.That(indices.Length, Is.EqualTo(3));
        }

        [Test]
        public void Cut_AffinePlan_KeepsEveryTriangle()
        {
            BonePlanner.TryPlan(BonePlannerTests.Trapezoid(0f), 0.05f, out var plan, out _);
            Assert.That(plan.Tier, Is.EqualTo(BoneTier.Affine));
            var points = new[] { new float2(-11f, -23f), new float2(11f, -20f), new float2(-2f, 23f) };
            var cutter = new TriangleCutter(plan, points);
            Assert.That(cutter.Cut(new[] { 0, 1, 2 }), Is.EqualTo(new[] { 0, 1, 2 }));
            Assert.That(new List<CutVertex>(cutter.Vertices).TrueForAll(v => v.Piece == 0), Is.True);
        }

        [Test]
        public void Cut_NotTriples_Throws()
        {
            var cutter = new TriangleCutter(Grid3(), new[] { float2.zero, float2.zero });
            Assert.Throws<System.ArgumentException>(() => cutter.Cut(new[] { 0, 1 }));
        }
    }
}
