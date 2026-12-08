#if UNSQUARE_AUTOMATION
using System;
using Unity.Mathematics;
using Unsquare.Core.Deformation;

namespace Unsquare.Integration.Meshes
{
    /// <summary>
    /// Spike (BoneVariants.md, tiers 2 and 3): the cage as affine pieces in building space. Size 0 is one affine for
    /// the whole box; size N cuts the plan into N×N cells of two triangles each, one height layer.
    /// </summary>
    internal sealed class BoneGrid
    {
        /// <summary>Largest distance (m) between a piece and the cage allowed at the sample points.</summary>
        public const float Tolerance = 0.05f;

        private static readonly int[] Sizes = { 0, 3, 6 };

        private readonly float3 _min;
        private readonly float2 _cell;

        private BoneGrid(int size, float3 min, float3 max, float4x4[] pieces, float error)
        {
            Size = size;
            _min = min;
            Max = max;
            _cell = size == 0 ? new float2(1f) : (max.xz - min.xz) / size;
            Pieces = pieces;
            Error = error;
        }

        public int Size { get; }
        public float3 Min => _min;
        public float3 Max { get; }

        /// <summary>Building-space affine maps, one per piece.</summary>
        public float4x4[] Pieces { get; }

        /// <summary>The largest deviation from the cage found at the sample points (m).</summary>
        public float Error { get; }

        /// <summary>The cheapest grid within <see cref="Tolerance"/>; false for blends, folds and bent heights.</summary>
        public static bool TryPlan(IDeformation deformation, out BoneGrid grid, out string report)
        {
            grid = null;
            if (!CageKernel.TryFrom(deformation, out var kernel))
            {
                report = "no plain cage";
                return false;
            }
            float3 min = kernel.BoxMin, max = kernel.BoxMax;
            report = "";
            foreach (int size in Sizes)
            {
                var candidate = Build(size, min, max, kernel);
                report += $"{(size == 0 ? "affine" : $"{size}x{size}")} {candidate.Error:0.000} m; ";
                if (candidate.Error <= Tolerance && candidate.IsUnfolded())
                {
                    grid = candidate;
                    return true;
                }
            }
            return false;
        }

        /// <summary>The piece a plan point falls in; points outside the box take the nearest cell's triangle.</summary>
        public int PieceAt(float2 plan) => PieceInGrid(GridCoordinates(plan));

        /// <summary>The piece at a point given in cell units (<see cref="GridCoordinates"/>).</summary>
        public int PieceInGrid(float2 g)
        {
            if (Size == 0)
                return 0;
            int i = math.clamp((int)math.floor(g.x), 0, Size - 1);
            int j = math.clamp((int)math.floor(g.y), 0, Size - 1);
            return 2 * (j * Size + i) + (g.x - i >= g.y - j ? 0 : 1);
        }

        /// <summary>Plan point in cell units from the box's lower corner.</summary>
        public float2 GridCoordinates(float2 plan) => (plan - _min.xz) / _cell;

        /// <summary>Lines (a, b, c) with a·u + b·w = c in grid units that bound the pieces.</summary>
        public float3[] CutLines()
        {
            if (Size == 0)
                return Array.Empty<float3>();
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

        private static BoneGrid Build(int size, float3 min, float3 max, in CageKernel kernel)
        {
            float4x4[] pieces = size == 0 ? new[] { CentreAffine(min, max, kernel) } : Triangles(size, min, max, kernel);
            var grid = new BoneGrid(size, min, max, pieces, 0f);
            return new BoneGrid(size, min, max, pieces, grid.MeasureError(kernel));
        }

        private static float4x4 CentreAffine(float3 min, float3 max, in CageKernel kernel)
        {
            float3 centre = (min + max) * 0.5f;
            float3 moved = kernel.Apply(centre, out var jacobian);
            return new float4x4(jacobian, moved - math.mul(jacobian, centre));
        }

        // Each triangle interpolates the cage at its three bottom nodes; heights follow the nodes' mean column.
        private static float4x4[] Triangles(int size, float3 min, float3 max, in CageKernel kernel)
        {
            float2 cell = (max.xz - min.xz) / size;
            float height = max.y - min.y;
            var bottom = new float3[size + 1, size + 1];
            var column = new float3[size + 1, size + 1];
            for (int j = 0; j <= size; j++)
            for (int i = 0; i <= size; i++)
            {
                var plan = min.xz + cell * new float2(i, j);
                bottom[i, j] = kernel.Apply(new float3(plan.x, min.y, plan.y), out _);
                column[i, j] = (kernel.Apply(new float3(plan.x, max.y, plan.y), out _) - bottom[i, j]) / height;
            }

            var pieces = new float4x4[2 * size * size];
            for (int j = 0; j < size; j++)
            for (int i = 0; i < size; i++)
            {
                var origin = new float3(min.x + cell.x * i, min.y, min.z + cell.y * j);
                float3 a = bottom[i, j], b = bottom[i + 1, j], c = bottom[i + 1, j + 1], d = bottom[i, j + 1];
                var lower = new float3x3((b - a) / cell.x,
                    (column[i, j] + column[i + 1, j] + column[i + 1, j + 1]) / 3f, (c - b) / cell.y);
                var upper = new float3x3((c - d) / cell.x,
                    (column[i, j] + column[i + 1, j + 1] + column[i, j + 1]) / 3f, (d - a) / cell.y);
                pieces[2 * (j * size + i)] = new float4x4(lower, a - math.mul(lower, origin));
                pieces[2 * (j * size + i) + 1] = new float4x4(upper, a - math.mul(upper, origin));
            }
            return pieces;
        }

        // Nodes, edge midpoints and centroids of a 6×6 triangle grid at three heights.
        private float MeasureError(in CageKernel kernel)
        {
            const int samples = 12;
            float2 step = (Max.xz - _min.xz) / samples;
            float worst = 0f;
            for (int layer = 0; layer <= 2; layer++)
            {
                float y = math.lerp(_min.y, Max.y, layer * 0.5f);
                for (int j = 0; j <= samples; j++)
                for (int i = 0; i <= samples; i++)
                {
                    var plan = _min.xz + step * new float2(i, j);
                    var p = new float3(plan.x, y, plan.y);
                    var exact = kernel.Apply(p, out _);
                    var piece = math.transform(Pieces[PieceAt(plan)], p);
                    worst = math.max(worst, math.distance(exact, piece));
                }
            }
            return worst;
        }

        private bool IsUnfolded()
        {
            foreach (var piece in Pieces)
            {
                if (math.determinant(new float3x3(piece.c0.xyz, piece.c1.xyz, piece.c2.xyz)) <= 1e-6f)
                    return false;
            }
            return true;
        }
    }
}
#endif
