using System;
using System.Collections.Generic;

namespace Unsquare.Core.Matching
{
    /// <summary>
    /// Pairs existing instances (e.g. a lot's area entities) with expected prefab items by lowest cost first.
    /// Instances without an acceptable partner stay unmatched and are left untouched.
    /// </summary>
    public static class GreedyMatcher
    {
        /// <param name="cost">Cost of pairing instance i with expected item j; NaN or infinity means "never".</param>
        /// <returns>For each instance the matched expected index, or -1.</returns>
        public static int[] Match(int instanceCount, int expectedCount, Func<int, int, float> cost, float maxCost)
        {
            if (cost == null)
                throw new ArgumentNullException(nameof(cost));
            var pairs = new List<(float Cost, int Instance, int Expected)>();
            for (int i = 0; i < instanceCount; i++)
            for (int j = 0; j < expectedCount; j++)
            {
                float c = cost(i, j);
                if (!float.IsNaN(c) && !float.IsInfinity(c) && c <= maxCost)
                    pairs.Add((c, i, j));
            }
            pairs.Sort((x, y) => x.Cost.CompareTo(y.Cost));

            var result = new int[instanceCount];
            for (int i = 0; i < result.Length; i++)
                result[i] = -1;
            var taken = new bool[expectedCount];
            foreach (var (_, instance, expected) in pairs)
            {
                if (result[instance] >= 0 || taken[expected])
                    continue;
                result[instance] = expected;
                taken[expected] = true;
            }
            return result;
        }

        /// <summary>
        /// Second pass: pairs instances still unmatched in <paramref name="match"/> with expected items nobody took,
        /// e.g. with a looser cost. Returns the merged result; <paramref name="match"/> stays unchanged.
        /// </summary>
        public static int[] MatchRemaining(int[] match, int expectedCount, Func<int, int, float> cost, float maxCost)
        {
            if (match == null)
                throw new ArgumentNullException(nameof(match));
            if (cost == null)
                throw new ArgumentNullException(nameof(cost));
            var taken = new bool[expectedCount];
            foreach (int expected in match)
            {
                if (expected >= expectedCount)
                    throw new ArgumentException("Match refers to an expected item out of range.", nameof(match));
                if (expected >= 0)
                    taken[expected] = true;
            }
            int[] second = Match(match.Length, expectedCount,
                (i, j) => match[i] >= 0 || taken[j] ? float.PositiveInfinity : cost(i, j), maxCost);
            var result = (int[])match.Clone();
            for (int i = 0; i < result.Length; i++)
                if (result[i] < 0)
                    result[i] = second[i];
            return result;
        }
    }
}
