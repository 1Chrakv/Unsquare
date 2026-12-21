using NUnit.Framework;
using Unity.Mathematics;
using Unsquare.Core.Bones;

namespace Unsquare.Tests.Bones
{
    public class AffineSplitTests
    {
        private static void AssertReconstructs(float4x4 affine)
        {
            Assert.That(AffineSplit.TrySplit(affine, out var pose), Is.True);
            var back = pose.ToMatrix();
            for (int c = 0; c < 4; c++)
                Assert.That(math.distance(back[c], affine[c]), Is.LessThan(1e-4f), $"column {c}: {back} vs {affine}");
        }

        private static void AssertProperRotation(quaternion q)
        {
            var m = new float3x3(q);
            var product = math.mul(math.transpose(m), m);
            Assert.That(math.distance(product.c0, new float3(1, 0, 0)), Is.LessThan(1e-4f));
            Assert.That(math.distance(product.c1, new float3(0, 1, 0)), Is.LessThan(1e-4f));
            Assert.That(math.distance(product.c2, new float3(0, 0, 1)), Is.LessThan(1e-4f));
            Assert.That(math.determinant(m), Is.EqualTo(1f).Within(1e-4f));
        }

        [Test]
        public void TrySplit_Identity_IsIdentityPose()
        {
            Assert.That(AffineSplit.TrySplit(float4x4.identity, out var pose), Is.True);
            Assert.That(math.distance(pose.Scale, new float3(1f)), Is.LessThan(1e-5f));
            Assert.That(math.distance(pose.Translation, float3.zero), Is.LessThan(1e-6f));
            AssertReconstructs(float4x4.identity);
        }

        [Test]
        public void TrySplit_RotationAndTranslation_Reconstructs()
        {
            AssertReconstructs(float4x4.TRS(new float3(3f, -1f, 7f), quaternion.EulerXYZ(0.3f, -1.1f, 0.4f), new float3(1f)));
        }

        [Test]
        public void TrySplit_NonUniformScale_KeepsTheScales()
        {
            var affine = float4x4.Scale(2f, 0.5f, 3f);
            Assert.That(AffineSplit.TrySplit(affine, out var pose), Is.True);
            var sorted = new[] { pose.Scale.x, pose.Scale.y, pose.Scale.z };
            System.Array.Sort(sorted);
            Assert.That(sorted, Is.EqualTo(new[] { 0.5f, 2f, 3f }).Within(1e-4f));
            AssertReconstructs(affine);
        }

        [Test]
        public void TrySplit_Shear_ReconstructsWithProperRotations()
        {
            var shear = new float4x4(new float3x3(new float3(1, 0, 0), new float3(0.6f, 1, 0.2f), new float3(0, 0, 1)),
                new float3(1f, 2f, 3f));
            AssertReconstructs(shear);
            Assert.That(AffineSplit.TrySplit(shear, out var pose), Is.True);
            AssertProperRotation(pose.U);
            AssertProperRotation(pose.VTransposed);
        }

        [Test]
        public void TrySplit_RotationShearScale_Reconstructs()
        {
            var linear = math.mul(new float3x3(quaternion.RotateY(0.8f)),
                math.mul(new float3x3(new float3(1, 0, 0), new float3(0.4f, 1, 0), new float3(0, -0.3f, 1)),
                    float3x3.Scale(1.2f, 0.6f, 2.5f)));
            AssertReconstructs(new float4x4(linear, new float3(-4f, 0.5f, 9f)));
        }

        [Test]
        public void TrySplit_Mirror_IsRefused()
        {
            Assert.That(AffineSplit.TrySplit(float4x4.Scale(-1f, 1f, 1f), out _), Is.False);
        }

        [Test]
        public void TrySplit_Flat_IsRefused()
        {
            Assert.That(AffineSplit.TrySplit(float4x4.Scale(1f, 0f, 1f), out _), Is.False);
        }
    }
}
