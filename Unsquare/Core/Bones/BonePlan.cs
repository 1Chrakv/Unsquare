using System;
using Unity.Mathematics;

namespace Unsquare.Core.Bones
{
    /// <summary>The cage as affine pieces in building space, for one variant and all its meshes and LODs.</summary>
    public sealed class BonePlan
    {
        public BonePlan(BoneTier tier, float3 boxMin, float3 boxMax, float4x4[] pieces, float error)
        {
            if (pieces == null || pieces.Length == 0)
                throw new ArgumentException("A plan needs pieces.", nameof(pieces));
            Grid = tier == BoneTier.Affine ? null : new PlanGrid(boxMin, boxMax, (int)tier);
            if ((Grid?.PieceCount ?? 1) != pieces.Length)
                throw new ArgumentException($"{tier} needs {Grid?.PieceCount ?? 1} pieces.", nameof(pieces));
            Tier = tier;
            BoxMin = boxMin;
            BoxMax = boxMax;
            Pieces = pieces;
            Error = error;
        }

        private BonePlan(BonePlan plan, float error)
        {
            Grid = plan.Grid;
            Tier = plan.Tier;
            BoxMin = plan.BoxMin;
            BoxMax = plan.BoxMax;
            Pieces = plan.Pieces;
            Error = error;
        }

        public BoneTier Tier { get; }
        public float3 BoxMin { get; }
        public float3 BoxMax { get; }

        /// <summary>The plan grid; null for the affine tier.</summary>
        public PlanGrid Grid { get; }

        /// <summary>Building-space affine maps, one per piece.</summary>
        public float4x4[] Pieces { get; }

        /// <summary>The largest distance from the cage found at the sample points (m).</summary>
        public float Error { get; }

        public BonePlan WithError(float error) => new(this, error);

        /// <summary>The piece a building-space plan point (x, z) falls in.</summary>
        public int PieceAt(float2 plan) => Grid == null ? 0 : Grid.PieceAt(Grid.GridCoordinates(plan));

        public override string ToString() => Grid == null
            ? FormattableString.Invariant($"affine, error {Error:0.000} m")
            : FormattableString.Invariant($"{Grid.Size}x{Grid.Size} grid, {Pieces.Length} pieces, error {Error:0.000} m");
    }
}
