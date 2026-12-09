using Unity.Mathematics;
using UnityEngine.Rendering;
using Unsquare.Core.Deformation;

namespace Unsquare.Integration.Meshes
{
    /// <summary>
    /// Blends one vertex attribute of three corner records by barycentric weights, in place in a vertex stream.
    /// Packed normals and tangents go through <see cref="OctahedralPacking"/>; integer data keeps the nearest corner.
    /// </summary>
    internal static class VertexAttributeBlend
    {
        /// <param name="corners">Byte offsets of the attribute in the three corner records of <paramref name="input"/>.</param>
        /// <param name="nearest">Byte offset of the attribute in the nearest corner's record (tangent handedness).</param>
        public static void Blend(VertexAttributeDescriptor attribute, byte[] input, int3 corners, int nearest,
            float3 weights, byte[] output, int at)
        {
            if (attribute.attribute == VertexAttribute.Normal && attribute.format == VertexAttributeFormat.SNorm16 &&
                attribute.dimension == 2)
            {
                float3 n = weights.x * OctahedralPacking.UnpackNormal(ReadWord(input, corners.x))
                           + weights.y * OctahedralPacking.UnpackNormal(ReadWord(input, corners.y))
                           + weights.z * OctahedralPacking.UnpackNormal(ReadWord(input, corners.z));
                WriteWord(output, at, OctahedralPacking.PackNormal(math.normalizesafe(n, new float3(0f, 1f, 0f))));
                return;
            }
            if (attribute.attribute == VertexAttribute.Tangent && attribute.format == VertexAttributeFormat.Float32 &&
                attribute.dimension == 1)
            {
                float4 a = OctahedralPacking.UnpackTangent(ReadWord(input, corners.x));
                float4 b = OctahedralPacking.UnpackTangent(ReadWord(input, corners.y));
                float4 c = OctahedralPacking.UnpackTangent(ReadWord(input, corners.z));
                float3 t = math.normalizesafe(weights.x * a.xyz + weights.y * b.xyz + weights.z * c.xyz,
                    new float3(1f, 0f, 0f));
                float sign = OctahedralPacking.UnpackTangent(ReadWord(input, nearest)).w;
                WriteWord(output, at, OctahedralPacking.PackTangent(new float4(t, sign)));
                return;
            }
            int size = ComponentSize(attribute.format);
            if (size == 0)
                return; // integer data keeps the nearest corner's value
            for (int k = 0; k < attribute.dimension; k++)
            {
                float value = weights.x * Decode(input, corners.x + k * size, attribute.format)
                              + weights.y * Decode(input, corners.y + k * size, attribute.format)
                              + weights.z * Decode(input, corners.z + k * size, attribute.format);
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
                    WriteShort(data, at, (ushort)(short)math.round(math.clamp(value, -1f, 1f) * 32767f));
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
    }
}
