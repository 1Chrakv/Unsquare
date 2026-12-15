using System;
using NUnit.Framework;
using Unsquare.Core.Bones;

namespace Unsquare.Tests.Bones
{
    public class MeshChoicesTests
    {
        [Test]
        public void Of_BonesWithShareRule_Shared() =>
            Assert.That(MeshChoices.Of(true, MeshChoice.None, true, true, false), Is.EqualTo(MeshChoice.Shared));

        [Test]
        public void Of_BonesWithoutShareRule_Follows() =>
            Assert.That(MeshChoices.Of(true, MeshChoice.None, true, false, false), Is.EqualTo(MeshChoice.Follows));

        [Test]
        public void Of_OneMeshOnBonesOneNotShared_Shared() =>
            Assert.That(MeshChoices.Of(true, MeshChoice.None, true, true, true), Is.EqualTo(MeshChoice.Shared));

        [Test]
        public void Of_PlanButNoMeshShared_NotShared() =>
            Assert.That(MeshChoices.Of(true, MeshChoice.None, false, true, true), Is.EqualTo(MeshChoice.NotShared));

        [Test]
        public void Of_PlanButEveryPieceFolds_TooBent() =>
            Assert.That(MeshChoices.Of(true, MeshChoice.None, false, true, false), Is.EqualTo(MeshChoice.TooBent));

        [Test]
        public void Of_NoPlan_TakesItsReason()
        {
            foreach (var reason in new[] { MeshChoice.None, MeshChoice.BonesOff, MeshChoice.TooBent })
                Assert.That(MeshChoices.Of(false, reason, false, true, false), Is.EqualTo(reason), reason.ToString());
        }

        [Test]
        public void Of_NoPlanWithAShareReason_Throws() =>
            Assert.Throws<ArgumentException>(() => MeshChoices.Of(false, MeshChoice.Shared, false, true, false));
    }
}
