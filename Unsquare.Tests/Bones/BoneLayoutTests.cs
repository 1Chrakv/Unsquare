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

        [Test]
        public void Values_ParentTimesChildIsEachPiecesPose()
        {
            BonePlanner.TryPlan(BonePlannerTests.Trapezoid(6f), 0.05f, out var plan, out _);
            BoneLayout.TryLocalPoses(plan, new SubmeshTransform(float3.zero, quaternion.identity), out var poses);
            var values = BoneLayout.Values(poses);
            Assert.That(values.Length, Is.EqualTo(BoneLayout.BoneCount(poses.Length)));

            var p = new float3(2f, 5f, 4f);
            for (int k = 0; k < poses.Length; k++)
            {
                var chain = math.mul(values[k].ToMatrix(), values[poses.Length + k].ToMatrix());
                Assert.That(math.distance(math.transform(chain, p), math.transform(poses[k].ToMatrix(), p)),
                    Is.LessThan(1e-3f), $"piece {k}");
            }
        }

        [Test]
        public void SkinMatrices_VertexBonesMapLikeTheirPiece()
        {
            BonePlanner.TryPlan(BonePlannerTests.Trapezoid(6f), 0.05f, out var plan, out _);
            BoneLayout.TryLocalPoses(plan, new SubmeshTransform(float3.zero, quaternion.identity), out var poses);
            var skin = BoneLayout.SkinMatrices(BoneLayout.Values(poses));

            var p = new float3(2f, 5f, 4f);
            for (int k = 0; k < poses.Length; k++)
            {
                var bent = math.transform(skin[BoneLayout.VertexBone(k, poses.Length)], p);
                Assert.That(math.distance(bent, math.transform(poses[k].ToMatrix(), p)), Is.LessThan(1e-3f), $"piece {k}");
            }
        }

        [Test]
        public void SkinMatrices_ParentBone_IsItsOwnPose()
        {
            var parent = new BoneValue(new float3(1f, 2f, 3f), quaternion.RotateY(0.5f), new float3(2f, 1f, 1f));
            var child = new BoneValue(float3.zero, quaternion.RotateY(-0.5f), new float3(1f));
            var skin = BoneLayout.SkinMatrices(new[] { parent, child });
            Assert.That(skin[0], Is.EqualTo(parent.ToMatrix()));
        }
    }
}
