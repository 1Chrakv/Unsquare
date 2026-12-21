using System;
using System.Collections.Generic;
using Unity.Mathematics;

namespace Unsquare.Core.Bones
{
    /// <summary>
    /// Cuts triangles along a plan's piece borders so each lies in one piece. The game's raycasts drop triangles
    /// whose vertices name different bones; rendering alone would not need the cuts.
    /// </summary>
    public sealed class TriangleCutter
    {
        private const float Epsilon = 1e-5f;

        private readonly BonePlan _plan;
        private readonly float3[] _lines;
        private readonly float2[] _gridPoints;
        private readonly int[] _pieces;
        private readonly Dictionary<long, int> _originals = new();
        private List<List<Point>> _polygons = new();
        private List<List<Point>> _next = new();

        /// <param name="planPoints">Each source vertex's building-space plan position (x, z).</param>
        public TriangleCutter(BonePlan plan, float2[] planPoints)
        {
            _plan = plan ?? throw new ArgumentNullException(nameof(plan));
            if (planPoints == null)
                throw new ArgumentNullException(nameof(planPoints));
            _lines = plan.Grid?.CutLines() ?? Array.Empty<float3>();
            _gridPoints = new float2[planPoints.Length];
            _pieces = new int[planPoints.Length];
            for (int v = 0; v < planPoints.Length; v++)
            {
                _gridPoints[v] = plan.Grid?.GridCoordinates(planPoints[v]) ?? float2.zero;
                _pieces[v] = plan.PieceAt(planPoints[v]);
            }
        }

        /// <summary>The output vertices of every <see cref="Cut"/> so far; source vertices appear once per piece.</summary>
        public List<CutVertex> Vertices { get; } = new();

        /// <summary>Cuts one triangle list (source vertex indices) into one over <see cref="Vertices"/>.</summary>
        public int[] Cut(int[] triangles)
        {
            if (triangles == null || triangles.Length % 3 != 0)
                throw new ArgumentException("Triangles come in threes.", nameof(triangles));
            var output = new List<int>(triangles.Length);
            for (int t = 0; t < triangles.Length; t += 3)
                CutTriangle(new int3(triangles[t], triangles[t + 1], triangles[t + 2]), output);
            return output.ToArray();
        }

        private void CutTriangle(int3 corners, List<int> output)
        {
            if (_pieces[corners.x] == _pieces[corners.y] && _pieces[corners.x] == _pieces[corners.z])
            {
                int piece = _pieces[corners.x];
                output.Add(Original(corners.x, piece));
                output.Add(Original(corners.y, piece));
                output.Add(Original(corners.z, piece));
                return;
            }

            _polygons.Clear();
            _polygons.Add(new List<Point>
            {
                new(new float3(1f, 0f, 0f), _gridPoints[corners.x], corners.x),
                new(new float3(0f, 1f, 0f), _gridPoints[corners.y], corners.y),
                new(new float3(0f, 0f, 1f), _gridPoints[corners.z], corners.z),
            });
            foreach (var line in _lines)
            {
                float a = Side(line, _gridPoints[corners.x]);
                float b = Side(line, _gridPoints[corners.y]);
                float c = Side(line, _gridPoints[corners.z]);
                if (math.max(a, math.max(b, c)) <= Epsilon || math.min(a, math.min(b, c)) >= -Epsilon)
                    continue;
                _next.Clear();
                foreach (var polygon in _polygons)
                    Split(polygon, line, _next);
                (_polygons, _next) = (_next, _polygons);
            }

            foreach (var polygon in _polygons)
            {
                if (polygon.Count < 3)
                    continue;
                float2 centre = float2.zero;
                foreach (var point in polygon)
                    centre += point.Grid;
                int piece = _plan.Grid.PieceAt(centre / polygon.Count);
                int first = Emit(polygon[0], corners, piece);
                int previous = Emit(polygon[1], corners, piece);
                for (int k = 2; k < polygon.Count; k++)
                {
                    int current = Emit(polygon[k], corners, piece);
                    output.Add(first);
                    output.Add(previous);
                    output.Add(current);
                    previous = current;
                }
            }
        }

        private int Emit(in Point point, int3 corners, int piece)
        {
            if (point.Original >= 0)
                return Original(point.Original, piece);
            Vertices.Add(new CutVertex(corners, point.Bary, piece));
            return Vertices.Count - 1;
        }

        private int Original(int vertex, int piece)
        {
            long key = (long)piece << 32 | (uint)vertex;
            if (_originals.TryGetValue(key, out int index))
                return index;
            Vertices.Add(CutVertex.Original(vertex, piece));
            _originals[key] = Vertices.Count - 1;
            return Vertices.Count - 1;
        }

        private static float Side(float3 line, float2 point) => line.x * point.x + line.y * point.y - line.z;

        // Sutherland–Hodgman against one line; points within Epsilon of it go to both halves.
        private static void Split(List<Point> polygon, float3 line, List<List<Point>> output)
        {
            int count = polygon.Count;
            bool positive = false, negative = false;
            for (int k = 0; k < count; k++)
            {
                float f = Side(line, polygon[k].Grid);
                positive |= f > Epsilon;
                negative |= f < -Epsilon;
            }
            if (!positive || !negative)
            {
                output.Add(polygon);
                return;
            }

            var above = new List<Point>(count + 1);
            var below = new List<Point>(count + 1);
            for (int k = 0; k < count; k++)
            {
                var p = polygon[k];
                var q = polygon[(k + 1) % count];
                float fp = Side(line, p.Grid), fq = Side(line, q.Grid);
                int sp = fp > Epsilon ? 1 : fp < -Epsilon ? -1 : 0;
                int sq = fq > Epsilon ? 1 : fq < -Epsilon ? -1 : 0;
                if (sp >= 0)
                    above.Add(p);
                if (sp <= 0)
                    below.Add(p);
                if (sp * sq < 0)
                {
                    var cut = Point.Lerp(p, q, fp / (fp - fq));
                    above.Add(cut);
                    below.Add(cut);
                }
            }
            output.Add(above);
            output.Add(below);
        }

        private readonly struct Point
        {
            public Point(float3 bary, float2 grid, int original)
            {
                Bary = bary;
                Grid = grid;
                Original = original;
            }

            public float3 Bary { get; }
            public float2 Grid { get; }
            public int Original { get; }

            public static Point Lerp(in Point a, in Point b, float t) =>
                new(math.lerp(a.Bary, b.Bary, t), math.lerp(a.Grid, b.Grid, t), -1);
        }
    }
}
