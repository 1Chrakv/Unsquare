using System;
using NUnit.Framework;
using Unity.Mathematics;
using Unsquare.Core.Automation;

namespace Unsquare.Tests.Automation
{
    public class CameraTourTests
    {
        private static readonly CameraTour Tour = new(new[]
        {
            new CameraWaypoint(new float3(0, 0, 0), 170f, 30f, 100f),
            new CameraWaypoint(new float3(100, 0, 0), -170f, 50f, 300f),
            new CameraWaypoint(new float3(100, 0, 200), -170f, 50f, 300f),
        });

        [Test]
        public void At_MiddleOfFirstLeg_Interpolates()
        {
            var view = Tour.At(0.25f);
            Assert.That(view.Pivot.x, Is.EqualTo(50f).Within(1e-4f));
            Assert.That(view.Pitch, Is.EqualTo(40f).Within(1e-4f));
            Assert.That(view.Distance, Is.EqualTo(200f).Within(1e-4f));
        }

        [Test]
        public void At_YawAcrossSeam_TurnsShortWay() =>
            Assert.That(Tour.At(0.25f).Yaw, Is.EqualTo(180f).Within(1e-3f));

        [Test]
        public void At_Ends_AreTheWaypoints()
        {
            Assert.That(Tour.At(0f).Pivot.x, Is.EqualTo(0f));
            Assert.That(Tour.At(1f).Pivot.z, Is.EqualTo(200f).Within(1e-4f));
            Assert.That(Tour.At(2f).Pivot.z, Is.EqualTo(200f).Within(1e-4f));
        }

        [Test]
        public void Constructor_OneWaypoint_Throws() =>
            Assert.Throws<ArgumentException>(() => new CameraTour(new[] { new CameraWaypoint(float3.zero, 0, 0, 1) }));
    }
}
