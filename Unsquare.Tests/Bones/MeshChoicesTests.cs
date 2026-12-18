using System;
using NUnit.Framework;
using Unsquare.Core.Bones;

namespace Unsquare.Tests.Bones
{
    public class MeshChoicesTests
    {
        [Test]
        public void Of_BonesWithShareRule_Shared() =>
            Assert.That(MeshChoices.Of(null, true, true, false), Is.EqualTo(MeshChoice.Shared));

        [Test]
        public void Of_BonesWithoutShareRule_Follows() =>
            Assert.That(MeshChoices.Of(null, true, false, false), Is.EqualTo(MeshChoice.Follows));

        [Test]
        public void Of_OneMeshOnBonesOneNotShared_Shared() =>
            Assert.That(MeshChoices.Of(null, true, true, true), Is.EqualTo(MeshChoice.Shared));

        [Test]
        public void Of_PlanButNoMeshShared_NotShared() =>
            Assert.That(MeshChoices.Of(null, false, true, true), Is.EqualTo(MeshChoice.NotShared));

        [Test]
        public void Of_PlanButEveryPieceFolds_TooBent() =>
            Assert.That(MeshChoices.Of(null, false, true, false), Is.EqualTo(MeshChoice.TooBent));

        [Test]
        public void Of_NoPlan_TakesItsReason()
        {
            foreach (var reason in new[] { MeshChoice.BonesOff, MeshChoice.TooBent })
                Assert.That(MeshChoices.Of(reason, false, true, false), Is.EqualTo(reason), reason.ToString());
        }

        [Test]
        public void Of_BonesWithoutPlan_Throws() =>
            Assert.Throws<ArgumentException>(() => MeshChoices.Of(MeshChoice.TooBent, true, true, false));
    }
}
