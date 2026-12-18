using UnityEngine;
using UnityEngine.Rendering;

namespace Unsquare.Integration.Meshes
{
    /// <summary>Size of meshes' vertex and index buffers, the bytes a mesh takes on the GPU once loaded.</summary>
    internal static class MeshBytes
    {
        public static long Of(Mesh[] meshes)
        {
            long bytes = 0;
            foreach (var mesh in meshes)
            {
                if (mesh == null)
                    continue;
                for (int stream = 0; stream < mesh.vertexBufferCount; stream++)
                    bytes += (long)mesh.GetVertexBufferStride(stream) * mesh.vertexCount;
                int indexSize = mesh.indexFormat == IndexFormat.UInt16 ? 2 : 4;
                for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
                    bytes += (long)mesh.GetIndexCount(submesh) * indexSize;
            }
            return bytes;
        }
    }
}
