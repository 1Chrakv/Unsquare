using System;

namespace Unsquare.Core.Bones
{
    /// <summary>Combines the per-mesh outcomes of an Auto variant into the one reason the tool window shows.</summary>
    public static class MeshChoices
    {
        /// <param name="noPlanReason">Why the planner gave no tier; null with a plan.</param>
        /// <param name="anyNotShared">A mesh had a rig but baked because too few shapes share it.</param>
        public static MeshChoice Of(MeshChoice? noPlanReason, bool usedBones, bool shareRuleOn, bool anyNotShared)
        {
            if (noPlanReason is MeshChoice reason)
                return usedBones ? throw new ArgumentException("Bones need a plan.", nameof(usedBones)) : reason;
            if (usedBones)
                return shareRuleOn ? MeshChoice.Shared : MeshChoice.Follows;
            return anyNotShared ? MeshChoice.NotShared : MeshChoice.TooBent;
        }
    }
}
