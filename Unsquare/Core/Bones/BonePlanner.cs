using System;
using System.Text;
using Unity.Mathematics;
using Unsquare.Core.Deformation;

namespace Unsquare.Core.Bones
{
    /// <summary>
    /// Picks the cheapest bone tier that stays within a tolerance of the cage. The choice depends only on the cage
    /// and the tolerance, so every machine bends a shape the same way.
    /// </summary>
    public static class BonePlanner
    {
        private static readonly BoneTier[] Tiers = { BoneTier.Affine, BoneTier.Grid3, BoneTier.Grid6 };

        // Sample spacing in twelfths of the box: hits the nodes and the diagonal midpoints of both grids.
        private const int Samples = 12;
        private const float MinDeterminant = 1e-6f;

        /// <summary>False if no tier is close enough or a piece folds; the report lists each tier's error.</summary>
        public static bool TryPlan(in CageKernel kernel, float tolerance, out BonePlan plan, out string report)
        {
            Validate(tolerance);
            return TryPick(kernel, tolerance, false, out plan, out report);
        }

        /// <summary>
        /// Forced bones: the plan <see cref="TryPlan"/> picks if a tier is close enough, else the unfolded tier closest
        /// to the cage however far off (the cheaper wins a tie). False only if every tier folds.
        /// </summary>
        public static bool TryPlanForced(in CageKernel kernel, float tolerance, out BonePlan plan, out string report)
        {
            Validate(tolerance);
            return TryPick(kernel, tolerance, true, out plan, out report);
        }

        private static void Validate(float tolerance)
        {
            if (!(tolerance > 0f))
                throw new ArgumentException("The tolerance must be positive.", nameof(tolerance));
        }

        // The first (cheapest) tier within the tolerance; with closestBeyond, else the lowest error of all tiers.
        private static bool TryPick(in CageKernel kernel, float tolerance, bool closestBeyond, out BonePlan plan,
            out string report)
        {
            var text = new StringBuilder();
            BonePlan closest = null;
            plan = null;
            foreach (var tier in Tiers)
            {
                var candidate = Fit(tier, kernel);
                if (text.Length > 0)
                    text.Append("; ");
                text.Append(FormattableString.Invariant($"{Name(tier)} {candidate.Error:0.000} m"));
                if (!IsUnfolded(candidate.Pieces))
                {
                    text.Append(" folded");
                    continue;
                }
                if (candidate.Error <= tolerance)
                {
                    plan = candidate;
                    break;
                }
                if (closestBeyond && (closest == null || candidate.Error < closest.Error))
                    closest = candidate;
            }
            plan ??= closest;
            report = text.ToString();
            return plan != null;
        }

        private static BonePlan Fit(BoneTier tier, in CageKernel kernel)
        {
            float3 min = kernel.BoxMin, max = kernel.BoxMax;
            var pieces = tier == BoneTier.Affine
                ? new[] { CentreAffine(min, max, kernel) }
                : new PlanGrid(min, max, (int)tier).FitPieces(kernel);
            var plan = new BonePlan(tier, min, max, pieces, 0f);
            return plan.WithError(MeasureError(plan, kernel));
        }

        /// <summary>The largest distance between plan and cage over a 13×13 plan grid at bottom, middle and top.</summary>
        public static float MeasureError(BonePlan plan, in CageKernel kernel)
        {
            float3 min = plan.BoxMin, max = plan.BoxMax;
            float2 step = (max.xz - min.xz) / Samples;
            float worst = 0f;
            for (int layer = 0; layer <= 2; layer++)
            {
                float y = math.lerp(min.y, max.y, layer * 0.5f);
                for (int j = 0; j <= Samples; j++)
                for (int i = 0; i <= Samples; i++)
                {
                    var planPoint = min.xz + step * new float2(i, j);
                    var p = new float3(planPoint.x, y, planPoint.y);
                    var exact = kernel.Apply(p, out _);
                    var bent = math.transform(plan.Pieces[plan.PieceAt(planPoint)], p);
                    worst = math.max(worst, math.distance(exact, bent));
                }
            }
            return worst;
        }

        private static string Name(BoneTier tier) => tier == BoneTier.Affine ? "affine" : $"{(int)tier}x{(int)tier}";

        private static float4x4 CentreAffine(float3 min, float3 max, in CageKernel kernel)
        {
            float3 centre = (min + max) * 0.5f;
            float3 moved = kernel.Apply(centre, out var jacobian);
            return new float4x4(jacobian, moved - math.mul(jacobian, centre));
        }

        private static bool IsUnfolded(float4x4[] pieces)
        {
            foreach (var piece in pieces)
            {
                if (!(math.determinant(new float3x3(piece.c0.xyz, piece.c1.xyz, piece.c2.xyz)) > MinDeterminant))
                    return false;
            }
            return true;
        }
    }
}
