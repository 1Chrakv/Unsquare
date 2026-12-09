using Unity.Mathematics;

namespace Unsquare.Core.Bones
{
    /// <summary>
    /// A vertex of a cut mesh: a barycentric point of one source triangle (or a source vertex) and its piece.
    /// Its attributes are blended from the three corners.
    /// </summary>
    public readonly struct CutVertex
    {
        public CutVertex(int3 corners, float3 bary, int piece)
        {
            Corners = corners;
            Bary = bary;
            Piece = piece;
        }

        /// <summary>A source vertex, copied as it is.</summary>
        public static CutVertex Original(int vertex, int piece) => new(new int3(vertex), new float3(1f, 0f, 0f), piece);

        public int3 Corners { get; }
        public float3 Bary { get; }
        public int Piece { get; }

        public bool IsOriginal => Bary.x >= 1f;

        /// <summary>The corner with the largest weight: integer attributes are taken from it.</summary>
        public int Nearest => Bary.x >= Bary.y && Bary.x >= Bary.z ? Corners.x
            : Bary.y >= Bary.z ? Corners.y : Corners.z;
    }
}
