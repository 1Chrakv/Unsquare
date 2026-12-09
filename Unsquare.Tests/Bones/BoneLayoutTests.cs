using NUnit.Framework;
using Unity.Mathematics;
using Unsquare.Core.Bones;
using Unsquare.Core.Deformation;

namespace Unsquare.Tests.Bones
{
    public class BoneLayoutTests
    {
        [Test]
        public void VertexBone_IsThePiecesChild()
        {
            Assert.That(BoneLayout.BoneCount(72), Is.EqualTo(144));
            Assert.That(BoneLayout.VertexBone(0, 1), Is.EqualTo(1));
            Assert.That(BoneLayout.VertexBone(71, 72), Is.EqualTo(143));
        }

        [Test]
        public void TryLocalPoses_MapLocalPointsLikeThePiecesDoInBuildingSpace()
        {
            BonePlanner.TryPlan(BonePlannerTests.Trapezoid(6f), 0.05f, out var plan, out _);
            var transform = new SubmeshTransform(new float3(1.5f, 0.2f, -3f), quaternion.RotateY(0.7f));
            Assert.That(BoneLayout.TryLocalPoses(plan, transform, out var poses), Is.True);
            Assert.That(poses.Length, Is.EqualTo(plan.Pieces.Length));

            var local = new float3(2f, 5f, 4f);
            var building = transform.PointToBuilding(local);
            int piece = plan.PieceAt(building.xz);
            var expected = transform.PointToLocal(math.transform(plan.Pieces[piece], building));
            Assert.That(math.distance(math.transform(poses[piece].ToMatrix(), local), expected), Is.LessThan(1e-3f));
        }
    }
}
