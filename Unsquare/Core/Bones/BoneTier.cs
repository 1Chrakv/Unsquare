namespace Unsquare.Core.Bones
{
    /// <summary>
    /// How a bone variant splits its cage: one affine piece, or a plan grid of N×N cells with two triangles each.
    /// The values are the grid sizes (0 for affine) and part of the rig asset names: never change them.
    /// </summary>
    public enum BoneTier
    {
        Affine = 0,
        Grid3 = 3,
        Grid6 = 6,
    }
}
