using System;
using Unity.Mathematics;
using Unsquare.Core.Deformation;

namespace Unsquare.Core.Bones
{
    /// <summary>
    /// An N×N grid over a box's plan, each cell split into two triangles along its (0,0)–(1,1) diagonal. Piece
    /// 2·(j·N + i) is the cell's lower triangle (u ≥ w inside the cell), the next one its upper triangle.
    /// </summary>
    public sealed class PlanGrid
    {
        private readonly float2 _cell;

        public PlanGrid(float3 min, float3 max, int size)
        {
            if (size < 1)
                throw new ArgumentException("A grid needs at least one cell per side.", nameof(size));
            if (!math.all(max > min))
                throw new ArgumentException("The box must have a positive size.", nameof(max));
            Min = min;
            Max = max;
            Size = size;
            _cell = (max.xz - min.xz) / size;
        }

        public float3 Min { get; }
        public float3 Max { get; }
        public int Size { get; }
        public int PieceCount => 2 * Size * Size;

        /// <summary>A plan point (building x, z) in cell units from the box's lower corner.</summary>
        public float2 GridCoordinates(float2 plan) => (plan - Min.xz) / _cell;

        /// <summary>The piece at a point in cell units; points outside the box take the nearest cell's triangle.</summary>
        public int PieceAt(float2 grid)
        {
            int i = math.clamp((int)math.floor(grid.x), 0, Size - 1);
            int j = math.clamp((int)math.floor(grid.y), 0, Size - 1);
            return 2 * (j * Size + i) + (grid.x - i >= grid.y - j ? 0 : 1);
        }

        /// <summary>Lines (a, b, c) with a·u + b·w = c in cell units; between them the piece doesn't change.</summary>
        public float3[] CutLines()
        {
            var lines = new float3[4 * Size - 3];
            int n = 0;
            for (int k = 1; k < Size; k++)
            {
                lines[n++] = new float3(1f, 0f, k);
                lines[n++] = new float3(0f, 1f, k);
            }
            for (int c = 1 - Size; c < Size; c++)
                lines[n++] = new float3(1f, -1f, c);
            return lines;
        }

        /// <summary>
        /// Building-space affine maps, one per piece: each interpolates the cage at its triangle's three bottom
        /// nodes, and its height column is the mean of theirs (exact while all columns match).
        /// </summary>
        public float4x4[] FitPieces(in CageKernel kernel)
        {
            float height = Max.y - Min.y;
            var bottom = new float3[Size + 1, Size + 1];
            var column = new float3[Size + 1, Size + 1];
            for (int j = 0; j <= Size; j++)
            for (int i = 0; i <= Size; i++)
            {
                var plan = Min.xz + _cell * new float2(i, j);
                bottom[i, j] = kernel.Apply(new float3(plan.x, Min.y, plan.y), out _);
                column[i, j] = (kernel.Apply(new float3(plan.x, Max.y, plan.y), out _) - bottom[i, j]) / height;
            }

            var pieces = new float4x4[PieceCount];
            for (int j = 0; j < Size; j++)
            for (int i = 0; i < Size; i++)
            {
                var origin = new float3(Min.x + _cell.x * i, Min.y, Min.z + _cell.y * j);
                float3 a = bottom[i, j], b = bottom[i + 1, j], c = bottom[i + 1, j + 1], d = bottom[i, j + 1];
                var lower = new float3x3((b - a) / _cell.x,
                    (column[i, j] + column[i + 1, j] + column[i + 1, j + 1]) / 3f, (c - b) / _cell.y);
                var upper = new float3x3((c - d) / _cell.x,
                    (column[i, j] + column[i + 1, j + 1] + column[i, j + 1]) / 3f, (d - a) / _cell.y);
                pieces[2 * (j * Size + i)] = new float4x4(lower, a - math.mul(lower, origin));
                pieces[2 * (j * Size + i) + 1] = new float4x4(upper, a - math.mul(upper, origin));
            }
            return pieces;
        }
    }
}
