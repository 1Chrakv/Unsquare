#if UNSQUARE_AUTOMATION
using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using Unsquare.Core.Deformation;
using Object = UnityEngine.Object;

namespace Unsquare.Integration.Meshes
{
    /// <summary>
    /// Spike (BoneVariants.md, tier 3): cuts a mesh along a <see cref="BoneGrid"/>'s lines so every triangle lies in
    /// one piece; the game's raycasts drop triangles whose vertices name different bones.
    /// </summary>
    internal static class BoneMeshCutter
    {
        private const int MaxStreams = 4;
        private const float Epsilon = 1e-5f;

        /// <summary>The caller owns the returned mesh; vertices are weighted fully to their piece's child bone.</summary>
        public static Mesh Cut(Mesh source, in SubmeshTransform transform, BoneGrid grid)
        {
            if (source == null)
                throw new ArgumentException("Render prefab returned a null mesh.");
            if (source.HasVertexAttribute(VertexAttribute.BlendIndices) ||
                source.HasVertexAttribute(VertexAttribute.BlendWeight))
                throw new InvalidOperationException($"Mesh {source.name} already has bone weights.");

            var attributes = source.GetVertexAttributes();
            var streams = ReadStreams(source, out var strides);
            if (streams.Length >= MaxStreams)
                throw new InvalidOperationException($"Mesh {source.name} has no free vertex stream.");

            Vector3[] positions = source.vertices;
            var gridPoints = new float2[positions.Length];
            var pieces = new int[positions.Length];
            for (int v = 0; v < positions.Length; v++)
            {
                gridPoints[v] = grid.GridCoordinates(transform.PointToBuilding(positions[v]).xz);
                pieces[v] = grid.PieceInGrid(gridPoints[v]);
            }

            var cutter = new Cutter(grid, gridPoints, pieces);
            var indices = new List<int[]>(source.subMeshCount);
            for (int s = 0; s < source.subMeshCount; s++)
            {
                if (source.GetTopology(s) != MeshTopology.Triangles)
                    throw new InvalidOperationException($"Mesh {source.name} has a submesh that is not triangles.");
                indices.Add(cutter.CutTriangles(source.GetIndices(s)));
            }
            return Write(source, attributes, streams, strides, cutter.Vertices, indices, grid.Pieces.Length);
        }

        private static byte[][] ReadStreams(Mesh source, out int[] strides)
        {
            using var meshes = Mesh.AcquireReadOnlyMeshData(source);
            var data = meshes[0];
            var streams = new byte[data.vertexBufferCount][];
            strides = new int[streams.Length];
            for (int s = 0; s < streams.Length; s++)
            {
                streams[s] = data.GetVertexData<byte>(s).ToArray();
                strides[s] = data.GetVertexBufferStride(s);
            }
            return streams;
        }

        private static Mesh Write(Mesh source, VertexAttributeDescriptor[] attributes, byte[][] streams, int[] strides,
            List<CutVertex> vertices, List<int[]> indices, int pieceCount)
        {
            var mesh = new Mesh { name = source.name };
            try
            {
                int count = vertices.Count;
                var layout = new List<VertexAttributeDescriptor>(attributes)
                {
                    new(VertexAttribute.BlendWeight, VertexAttributeFormat.Float32, 4, streams.Length),
                    new(VertexAttribute.BlendIndices, VertexAttributeFormat.UInt8, 4, streams.Length),
                };
                mesh.SetVertexBufferParams(count, layout.ToArray());
                foreach (var attribute in attributes)
                {
                    if (mesh.GetVertexAttributeOffset(attribute.attribute) != source.GetVertexAttributeOffset(attribute.attribute))
                        throw new InvalidOperationException($"Mesh {source.name}: vertex layout changed on copy.");
                }

                for (int s = 0; s < streams.Length; s++)
                {
                    if (mesh.GetVertexBufferStride(s) != strides[s])
                        throw new InvalidOperationException($"Mesh {source.name}: stream {s} stride changed on copy.");
                    var output = new byte[count * strides[s]];
                    for (int v = 0; v < count; v++)
                        WriteVertex(source, attributes, s, streams[s], strides[s], output, v, vertices[v]);
                    mesh.SetVertexBufferData(output, 0, 0, output.Length, s, BoneSpike.WriteFlags);
                }

                var bones = new BoneSpike.BoneVertex[count];
                for (int v = 0; v < count; v++)
                    bones[v] = new BoneSpike.BoneVertex
                    {
                        Weights = new float4(1f, 0f, 0f, 0f), Indices = (uint)(pieceCount + vertices[v].Piece),
                    };
                mesh.SetVertexBufferData(bones, 0, 0, count, streams.Length, BoneSpike.WriteFlags);

                mesh.indexFormat = count > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16;
                mesh.subMeshCount = indices.Count;
                for (int s = 0; s < indices.Count; s++)
                    mesh.SetIndices(indices[s], MeshTopology.Triangles, s, false);
                mesh.bounds = source.bounds;
                return mesh;
            }
            catch
            {
                Object.Destroy(mesh);
                throw;
            }
        }

        // Copies the nearest corner's record, then blends the attributes that interpolate.
        private static void WriteVertex(Mesh source, VertexAttributeDescriptor[] attributes, int stream, byte[] input,
            int stride, byte[] output, int index, in CutVertex vertex)
        {
            Buffer.BlockCopy(input, vertex.Nearest * stride, output, index * stride, stride);
            if (vertex.IsOriginal)
                return;
            foreach (var attribute in attributes)
            {
                if (attribute.stream != stream)
                    continue;
                int offset = source.GetVertexAttributeOffset(attribute.attribute);
                Blend(attribute, input, stride, offset, vertex, output, index * stride + offset);
            }
        }

        private static void Blend(VertexAttributeDescriptor attribute, byte[] input, int stride, int offset,
            in CutVertex vertex, byte[] output, int at)
        {
            int3 corner = vertex.Corners * stride + offset;
            float3 w = vertex.Bary;
            if (attribute.attribute == VertexAttribute.Normal && attribute.format == VertexAttributeFormat.SNorm16
                && attribute.dimension == 2)
            {
                float3 n = w.x * OctahedralPacking.UnpackNormal(ReadWord(input, corner.x))
                           + w.y * OctahedralPacking.UnpackNormal(ReadWord(input, corner.y))
                           + w.z * OctahedralPacking.UnpackNormal(ReadWord(input, corner.z));
                WriteWord(output, at, OctahedralPacking.PackNormal(math.normalizesafe(n, new float3(0f, 1f, 0f))));
                return;
            }
            if (attribute.attribute == VertexAttribute.Tangent && attribute.format == VertexAttributeFormat.Float32
                && attribute.dimension == 1)
            {
                float4 a = OctahedralPacking.UnpackTangent(ReadWord(input, corner.x));
                float4 b = OctahedralPacking.UnpackTangent(ReadWord(input, corner.y));
                float4 c = OctahedralPacking.UnpackTangent(ReadWord(input, corner.z));
                float3 t = math.normalizesafe(w.x * a.xyz + w.y * b.xyz + w.z * c.xyz, new float3(1f, 0f, 0f));
                float sign = OctahedralPacking.UnpackTangent(ReadWord(input, vertex.Nearest * stride + offset)).w;
                WriteWord(output, at, OctahedralPacking.PackTangent(new float4(t, sign)));
                return;
            }
            int size = ComponentSize(attribute.format);
            if (size == 0)
                return; // integer data keeps the nearest corner's value
            for (int k = 0; k < attribute.dimension; k++)
            {
                float value = w.x * Decode(input, corner.x + k * size, attribute.format)
                              + w.y * Decode(input, corner.y + k * size, attribute.format)
                              + w.z * Decode(input, corner.z + k * size, attribute.format);
                Encode(output, at + k * size, attribute.format, value);
            }
        }

        // Byte size of a component that blends linearly; 0 for integer formats.
        private static int ComponentSize(VertexAttributeFormat format) => format switch
        {
            VertexAttributeFormat.Float32 => 4,
            VertexAttributeFormat.Float16 => 2,
            VertexAttributeFormat.UNorm16 => 2,
            VertexAttributeFormat.SNorm16 => 2,
            VertexAttributeFormat.UNorm8 => 1,
            VertexAttributeFormat.SNorm8 => 1,
            _ => 0,
        };

        private static float Decode(byte[] data, int at, VertexAttributeFormat format) => format switch
        {
            VertexAttributeFormat.Float32 => math.asfloat(ReadWord(data, at)),
            VertexAttributeFormat.Float16 => math.f16tof32(ReadShort(data, at)),
            VertexAttributeFormat.UNorm16 => ReadShort(data, at) / 65535f,
            VertexAttributeFormat.SNorm16 => math.max((short)ReadShort(data, at) / 32767f, -1f),
            VertexAttributeFormat.UNorm8 => data[at] / 255f,
            VertexAttributeFormat.SNorm8 => math.max((sbyte)data[at] / 127f, -1f),
            _ => 0f,
        };

        private static void Encode(byte[] data, int at, VertexAttributeFormat format, float value)
        {
            switch (format)
            {
                case VertexAttributeFormat.Float32:
                    WriteWord(data, at, math.asuint(value));
                    break;
                case VertexAttributeFormat.Float16:
                    WriteShort(data, at, math.f32tof16(value));
                    break;
                case VertexAttributeFormat.UNorm16:
                    WriteShort(data, at, (uint)math.round(math.saturate(value) * 65535f));
                    break;
                case VertexAttributeFormat.SNorm16:
                    WriteShort(data, at, (uint)(ushort)(short)math.round(math.clamp(value, -1f, 1f) * 32767f));
                    break;
                case VertexAttributeFormat.UNorm8:
                    data[at] = (byte)math.round(math.saturate(value) * 255f);
                    break;
                case VertexAttributeFormat.SNorm8:
                    data[at] = (byte)(sbyte)math.round(math.clamp(value, -1f, 1f) * 127f);
                    break;
            }
        }

        private static uint ReadWord(byte[] data, int at) =>
            data[at] | (uint)data[at + 1] << 8 | (uint)data[at + 2] << 16 | (uint)data[at + 3] << 24;

        private static uint ReadShort(byte[] data, int at) => data[at] | (uint)data[at + 1] << 8;

        private static void WriteWord(byte[] data, int at, uint value)
        {
            data[at] = (byte)value;
            data[at + 1] = (byte)(value >> 8);
            data[at + 2] = (byte)(value >> 16);
            data[at + 3] = (byte)(value >> 24);
        }

        private static void WriteShort(byte[] data, int at, uint value)
        {
            data[at] = (byte)value;
            data[at + 1] = (byte)(value >> 8);
        }

        private readonly struct CutVertex
        {
            public CutVertex(int3 corners, float3 bary, int piece)
            {
                Corners = corners;
                Bary = bary;
                Piece = piece;
            }

            public int3 Corners { get; }
            public float3 Bary { get; }
            public int Piece { get; }
            public bool IsOriginal => Bary.x >= 1f;

            public int Nearest => Bary.x >= Bary.y && Bary.x >= Bary.z ? Corners.x
                : Bary.y >= Bary.z ? Corners.y : Corners.z;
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

        private sealed class Cutter
        {
            private readonly BoneGrid _grid;
            private readonly float3[] _lines;
            private readonly float2[] _gridPoints;
            private readonly int[] _pieces;
            private readonly Dictionary<long, int> _originals = new();
            private List<List<Point>> _polygons = new();
            private List<List<Point>> _next = new();

            public Cutter(BoneGrid grid, float2[] gridPoints, int[] pieces)
            {
                _grid = grid;
                _lines = grid.CutLines();
                _gridPoints = gridPoints;
                _pieces = pieces;
            }

            public List<CutVertex> Vertices { get; } = new();

            public int[] CutTriangles(int[] triangles)
            {
                var output = new List<int>(triangles.Length);
                for (int t = 0; t + 2 < triangles.Length; t += 3)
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
                    int piece = _grid.PieceInGrid(centre / polygon.Count);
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
                Vertices.Add(new CutVertex(new int3(vertex), new float3(1f, 0f, 0f), piece));
                _originals[key] = Vertices.Count - 1;
                return Vertices.Count - 1;
            }

            private static float Side(float3 line, float2 point) => line.x * point.x + line.y * point.y - line.z;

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
        }
    }
}
#endif
