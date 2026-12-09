using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using Unsquare.Core.Bones;
using Unsquare.Core.Deformation;
using Object = UnityEngine.Object;

namespace Unsquare.Integration.Meshes
{
    /// <summary>
    /// Builds rig meshes: copies of base meshes cut along a bone plan's piece borders, each vertex weighted fully to
    /// its piece's child bone (<see cref="BoneLayout"/>). One rig serves every shape with the same plan layout.
    /// </summary>
    internal static class RigMeshBuilder
    {
        private const int MaxStreams = 4;
        private const MeshUpdateFlags WriteFlags =
            MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds;

        /// <summary>The caller owns the returned meshes; throws for meshes that can't take bones.</summary>
        public static Mesh[] Build(Mesh[] sources, in SubmeshTransform transform, BonePlan plan)
        {
            var result = new Mesh[sources.Length];
            try
            {
                for (int i = 0; i < sources.Length; i++)
                    result[i] = Build(sources[i], transform, plan);
                return result;
            }
            catch
            {
                MeshDeformer.Destroy(result);
                throw;
            }
        }

        private static Mesh Build(Mesh source, in SubmeshTransform transform, BonePlan plan)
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
            var planPoints = new float2[positions.Length];
            for (int v = 0; v < positions.Length; v++)
                planPoints[v] = transform.PointToBuilding(positions[v]).xz;

            var cutter = new TriangleCutter(plan, planPoints);
            var indices = new List<int[]>(source.subMeshCount);
            for (int s = 0; s < source.subMeshCount; s++)
            {
                if (source.GetTopology(s) != MeshTopology.Triangles)
                    throw new InvalidOperationException($"Mesh {source.name} has a submesh that is not triangles.");
                indices.Add(cutter.Cut(source.GetIndices(s)));
            }
            return Write(source, attributes, streams, strides, cutter.Vertices, indices, plan.Pieces.Length);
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
                var offsets = new int[attributes.Length];
                for (int a = 0; a < attributes.Length; a++)
                {
                    offsets[a] = source.GetVertexAttributeOffset(attributes[a].attribute);
                    if (mesh.GetVertexAttributeOffset(attributes[a].attribute) != offsets[a])
                        throw new InvalidOperationException($"Mesh {source.name}: vertex layout changed on copy.");
                }

                for (int s = 0; s < streams.Length; s++)
                {
                    if (mesh.GetVertexBufferStride(s) != strides[s])
                        throw new InvalidOperationException($"Mesh {source.name}: stream {s} stride changed on copy.");
                    var output = new byte[count * strides[s]];
                    for (int v = 0; v < count; v++)
                        WriteVertex(attributes, offsets, s, streams[s], strides[s], output, v, vertices[v]);
                    mesh.SetVertexBufferData(output, 0, 0, output.Length, s, WriteFlags);
                }

                var bones = new BoneVertex[count];
                for (int v = 0; v < count; v++)
                {
                    bones[v] = new BoneVertex
                    {
                        Weights = new float4(1f, 0f, 0f, 0f),
                        Indices = (uint)BoneLayout.VertexBone(vertices[v].Piece, pieceCount),
                    };
                }
                mesh.SetVertexBufferData(bones, 0, 0, count, streams.Length, WriteFlags);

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
        private static void WriteVertex(VertexAttributeDescriptor[] attributes, int[] offsets, int stream,
            byte[] input, int stride, byte[] output, int index, in CutVertex vertex)
        {
            Buffer.BlockCopy(input, vertex.Nearest * stride, output, index * stride, stride);
            if (vertex.IsOriginal)
                return;
            for (int a = 0; a < attributes.Length; a++)
            {
                if (attributes[a].stream != stream)
                    continue;
                int offset = offsets[a];
                VertexAttributeBlend.Blend(attributes[a], input, vertex.Corners * stride + offset,
                    vertex.Nearest * stride + offset, vertex.Bary, output, index * stride + offset);
            }
        }

        private struct BoneVertex
        {
            public float4 Weights;
            public uint Indices; // four UInt8 bone indices, the first one used
        }
    }
}
