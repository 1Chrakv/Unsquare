namespace Unsquare.Core.Bones
{
    /// <summary>Why Auto drew a building's meshes with bones or baked them; shown next to the method in the tool window.</summary>
    public enum MeshChoice
    {
        /// <summary>Nothing to explain: the meshes are as they were, or the method was forced.</summary>
        None,
        BonesOff,
        /// <summary>No bone tier within the tolerance, or every piece folds.</summary>
        TooBent,
        /// <summary>Bones would follow, but too few shapes share the rig to outweigh its memory.</summary>
        NotShared,
        Shared,
        /// <summary>Bones follow and the share rule is off.</summary>
        Follows,
    }
}
