using System;

namespace Unsquare.Core.Bones
{
    /// <summary>Combines the per-mesh outcomes of an Auto variant into the one reason the tool window shows.</summary>
    public static class MeshChoices
    {
        /// <param name="noPlanReason">Why the planner gave no tier; read only without a plan.</param>
        /// <param name="anyNotShared">A mesh had a rig but baked because too few shapes share it.</param>
        public static MeshChoice Of(bool hasPlan, MeshChoice noPlanReason, bool usedBones, bool shareRuleOn,
            bool anyNotShared)
        {
            if (usedBones)
                return shareRuleOn ? MeshChoice.Shared : MeshChoice.Follows;
            if (hasPlan)
                return anyNotShared ? MeshChoice.NotShared : MeshChoice.TooBent;
            if (noPlanReason != MeshChoice.None && noPlanReason != MeshChoice.BonesOff &&
                noPlanReason != MeshChoice.TooBent)
                throw new ArgumentException($"{noPlanReason} is no reason for a missing plan.", nameof(noPlanReason));
            return noPlanReason;
        }
    }
}
