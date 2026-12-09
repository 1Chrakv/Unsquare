using NUnit.Framework;
using Unity.Mathematics;
using Unsquare.Core.Bones;
using Unsquare.Core.Cage;

namespace Unsquare.Tests.Bones
{
    public class PlanGridTests
    {
        private static readonly CageBox Box = BonePlannerTests.Box;

        private static PlanGrid Grid(int size) => new(Box.Min, Box.Max, size);

        [Test]
        public void FitPieces_InterpolateTheCageAtTheirBottomNodes()
        {
            var kernel = BonePlannerTests.Trapezoid(6f);
            var grid = Grid(3);
            var pieces = grid.FitPieces(kernel);
            var cell = (Box.Max.xz - Box.Min.xz) / 3f;
            for (int j = 0; j < 3; j++)
            for (int i = 0; i < 3; i++)
            {
                int lower = 2 * (j * 3 + i);
                int2[] lowerNodes = { new(i, j), new(i + 1, j), new(i + 1, j + 1) };
                int2[] upperNodes = { new(i, j), new(i + 1, j + 1), new(i, j + 1) };
                foreach (var (piece, nodes) in new[] { (lower, lowerNodes), (lower + 1, upperNodes) })
                {
                    foreach (var node in nodes)
                    {
                        var plan = Box.Min.xz + cell * node;
                        var p = new float3(plan.x, Box.Min.y, plan.y);
                        Assert.That(math.distance(math.transform(pieces[piece], p), kernel.Apply(p, out _)),
                            Is.LessThan(1e-3f), $"piece {piece} node {node}");
                    }
                }
            }
        }

        [Test]
        public void PieceAt_LowerAndUpperTriangle()
        {
            var grid = Grid(3);
            Assert.That(grid.PieceAt(new float2(0.8f, 0.2f)), Is.EqualTo(0));
            Assert.That(grid.PieceAt(new float2(0.2f, 0.8f)), Is.EqualTo(1));
            Assert.That(grid.PieceAt(new float2(2.5f, 1.2f)), Is.EqualTo(2 * (1 * 3 + 2)));
        }

        [Test]
        public void PieceAt_OutsideTheBox_TakesTheNearestCell()
        {
            var grid = Grid(3);
            Assert.That(grid.PieceAt(new float2(-2f, 0.5f)), Is.EqualTo(1));
            Assert.That(grid.PieceAt(new float2(5f, 2.5f)), Is.EqualTo(2 * (2 * 3 + 2)));
        }

        [Test]
        public void CutLines_PieceIsConstantBetweenThem()
        {
            var grid = Grid(3);
            var lines = grid.CutLines();
            Assert.That(lines.Length, Is.EqualTo(9));
            var random = new Random(7);
            for (int n = 0; n < 500; n++)
            {
                var a = random.NextFloat2(new float2(-0.5f), new float2(3.5f));
                var b = random.NextFloat2(new float2(-0.5f), new float2(3.5f));
                bool sameSide = true;
                foreach (var line in lines)
                {
                    float fa = math.dot(line.xy, a) - line.z, fb = math.dot(line.xy, b) - line.z;
                    sameSide &= fa * fb > 0f;
                }
                if (sameSide)
                    Assert.That(grid.PieceAt(b), Is.EqualTo(grid.PieceAt(a)), $"{a} and {b}");
            }
        }

        [Test]
        public void GridCoordinates_BoxCornersAreZeroAndSize()
        {
            var grid = Grid(6);
            Assert.That(math.distance(grid.GridCoordinates(Box.Min.xz), float2.zero), Is.LessThan(1e-5f));
            Assert.That(math.distance(grid.GridCoordinates(Box.Max.xz), new float2(6f)), Is.LessThan(1e-4f));
        }

        [Test]
        public void Constructor_InvalidValues_Throw()
        {
            Assert.Throws<System.ArgumentException>(() => new PlanGrid(Box.Min, Box.Max, 0));
            Assert.Throws<System.ArgumentException>(() => new PlanGrid(Box.Max, Box.Min, 3));
        }
    }
}
