namespace Unsquare.Core.Cage
{
    /// <summary>
    /// How a building's meshes follow its cage: Auto bends with bones where a tier fits the bone accuracy and bakes
    /// otherwise; Bake always bakes; Bones always bends with bones and refuses shapes no tier can pose.
    /// </summary>
    public enum MeshMethod
    {
        Auto,
        Bake,
        Bones,
    }
}
