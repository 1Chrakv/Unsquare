#if UNSQUARE_AUTOMATION
using System;
using System.IO;
using Colossal.Mathematics;
using Game.Prefabs;
using Game.Rendering;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using Unsquare.Core.Deformation;
using Object = UnityEngine.Object;

namespace Unsquare.Integration.Meshes
{
    /// <summary>
    /// Research spike for BoneVariants.md (debug builds only): variants render the base mesh with two bones whose
    /// default pose carries the cage's affine part; bind poses stay identity. On while <c>automation\bonespike</c> exists.
    /// </summary>
    internal static class BoneSpike
    {
        public const string RigKey = "bonespike-rig-v2";
        public const string CloneSuffix = "-bones";

        private const int MaxStreams = 4;
        private const MeshUpdateFlags WriteFlags =
            MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds;

        public static bool Enabled => File.Exists(Path.Combine(ModPaths.DataDirectory, "automation", "bonespike"));

        /// <summary>Meshes with their own bones keep the bake.</summary>
        public static bool CanRig(RenderPrefab source) => !source.Has<ProceduralAnimationProperties>();

        /// <summary>Copies of the meshes with bone 1 (the child, weight 1) on every vertex; the caller owns them.</summary>
        public static Mesh[] RigCopies(Mesh[] sources)
        {
            var result = new Mesh[sources.Length];
            try
            {
                for (int i = 0; i < sources.Length; i++)
                    result[i] = RigCopy(sources[i]);
                return result;
            }
            catch
            {
                MeshDeformer.Destroy(result);
                throw;
            }
        }

        /// <summary>The cage's linearisation at the mesh centre, in mesh-local space; exact for affine cages.</summary>
        public static float4x4 FitAffine(Bounds3 local, in SubmeshTransform transform, IDeformation deformation,
            out MinMaxBounds bounds)
        {
            float3 centre = (local.min + local.max) * 0.5f;
            float3 moved = transform.PointToLocal(deformation.Apply(transform.PointToBuilding(centre), out var jacobian));
            var rotation = new float3x3(transform.Rotation);
            float3x3 linear = math.mul(math.transpose(rotation), math.mul(jacobian, rotation));
            var affine = new float4x4(linear, moved - math.mul(linear, centre));

            bounds = MinMaxBounds.Empty;
            for (int corner = 0; corner < 8; corner++)
            {
                var p = math.select(local.min, local.max, new bool3((corner & 1) != 0, (corner & 2) != 0, (corner & 4) != 0));
                bounds = bounds.Encapsulate(math.transform(affine, p));
            }
            return affine;
        }

        /// <summary>
        /// Bone 0 holds translation, rotation U and scale Σ, bone 1 the rotation Vᵀ: the chain is U Σ Vᵀ + t. Identity
        /// bind poses keep the LOD caches that render prefabs share right for every shape (raycasts read them).
        /// </summary>
        public static void AddBones(RenderPrefab clone, float4x4 affine)
        {
            SplitAffine(affine, out var translation, out var u, out var sigma, out var vTransposed);
            var properties = clone.AddComponent<ProceduralAnimationProperties>();
            properties.m_Animations = Array.Empty<ProceduralAnimationProperties.AnimationInfo>();
            properties.m_Bones = new[]
            {
                BoneInfo("UnsquareStretch", translation, u, sigma, -1),
                BoneInfo("UnsquareTurn", float3.zero, vTransposed, new float3(1f), 0),
            };
        }

        /// <summary>SVD of the linear part from the eigenvectors of LᵀL; refuses cages that fold or flatten.</summary>
        public static void SplitAffine(float4x4 affine, out float3 translation, out quaternion u, out float3 sigma,
            out quaternion vTransposed)
        {
            var linear = new float3x3(affine.c0.xyz, affine.c1.xyz, affine.c2.xyz);
            if (math.determinant(linear) <= 1e-6f)
                throw new InvalidOperationException("The cage folds or flattens the mesh.");
            var normal = math.mul(math.transpose(linear), linear);
            var a = new double[3, 3];
            for (int r = 0; r < 3; r++)
            for (int c = 0; c < 3; c++)
                a[r, c] = normal[c][r];
            var v = Jacobi(a);
            var vm = new float3x3(
                new float3((float)v[0, 0], (float)v[1, 0], (float)v[2, 0]),
                new float3((float)v[0, 1], (float)v[1, 1], (float)v[2, 1]),
                new float3((float)v[0, 2], (float)v[1, 2], (float)v[2, 2]));
            if (math.determinant(vm) < 0f)
                vm.c2 = -vm.c2;
            sigma = math.sqrt(math.max(new float3((float)a[0, 0], (float)a[1, 1], (float)a[2, 2]), 1e-12f));
            var lv = math.mul(linear, vm);
            var um = Orthonormal(new float3x3(lv.c0 / sigma.x, lv.c1 / sigma.y, lv.c2 / sigma.z));
            vm = Orthonormal(vm);
            translation = affine.c3.xyz;
            u = new quaternion(um);
            vTransposed = new quaternion(math.transpose(vm));
        }

        private static ProceduralAnimationProperties.BoneInfo BoneInfo(string name, float3 position,
            quaternion rotation, float3 scale, int parent) => new()
        {
            name = name,
            position = position,
            rotation = rotation,
            scale = scale,
            bindPose = Matrix4x4.identity,
            parentId = parent,
            m_Type = BoneType.None,
        };

        // Cyclic Jacobi on a symmetric matrix: leaves the eigenvalues on the diagonal, returns the eigenvectors.
        private static double[,] Jacobi(double[,] a)
        {
            var v = new double[3, 3] { { 1, 0, 0 }, { 0, 1, 0 }, { 0, 0, 1 } };
            for (int sweep = 0; sweep < 32; sweep++)
            {
                if (a[0, 1] * a[0, 1] + a[0, 2] * a[0, 2] + a[1, 2] * a[1, 2] < 1e-18)
                    break;
                for (int pair = 0; pair < 3; pair++)
                {
                    int p = pair == 2 ? 1 : 0, q = pair == 0 ? 1 : 2;
                    if (Math.Abs(a[p, q]) < 1e-15)
                        continue;
                    double theta = (a[q, q] - a[p, p]) / (2 * a[p, q]);
                    double t = (theta >= 0 ? 1 : -1) / (Math.Abs(theta) + Math.Sqrt(theta * theta + 1));
                    double c = 1 / Math.Sqrt(t * t + 1), s = t * c;
                    for (int k = 0; k < 3; k++)
                    {
                        double kp = a[k, p], kq = a[k, q];
                        a[k, p] = c * kp - s * kq;
                        a[k, q] = s * kp + c * kq;
                    }
                    for (int k = 0; k < 3; k++)
                    {
                        double pk = a[p, k], qk = a[q, k];
                        a[p, k] = c * pk - s * qk;
                        a[q, k] = s * pk + c * qk;
                    }
                    for (int k = 0; k < 3; k++)
                    {
                        double kp = v[k, p], kq = v[k, q];
                        v[k, p] = c * kp - s * kq;
                        v[k, q] = s * kp + c * kq;
                    }
                }
            }
            return v;
        }

        private static float3x3 Orthonormal(float3x3 m)
        {
            var x = math.normalize(m.c0);
            var y = math.normalize(m.c1 - math.dot(m.c1, x) * x);
            return new float3x3(x, y, math.cross(x, y));
        }

        /// <summary>
        /// Instances only get bone buffers at creation; a swap onto a boned prefab must add them. With buffers of the
        /// same size the game keeps the old bones, so existing ones get the new prefab's pose and an upload.
        /// </summary>
        public static void AddSkeleton(EntityManager entityManager, Entity building, Entity targetPrefab)
        {
            if (entityManager.HasBuffer<Skeleton>(building))
            {
                int rewritten = RewriteBones(entityManager, building, targetPrefab);
                var skeletons = entityManager.GetBuffer<Skeleton>(building);
                for (int i = 0; i < skeletons.Length; i++)
                {
                    ref var skeleton = ref skeletons.ElementAt(i);
                    skeleton.m_CurrentUpdated = true;
                    skeleton.m_HistoryUpdated = true;
                }
                Mod.Log.Info($"Bone spike: building {building.Index}: {rewritten} bones set to the new pose, " +
                             $"{skeletons.Length} skeletons flagged for upload.");
                return;
            }
            if (!entityManager.HasComponent<ObjectData>(targetPrefab))
                return;
            var archetype = entityManager.GetComponentData<ObjectData>(targetPrefab).m_Archetype;
            if (!archetype.Valid)
                return;
            using var types = archetype.GetComponentTypes(Allocator.Temp);
            if (!types.Contains(ComponentType.ReadWrite<Skeleton>()))
                return;
            entityManager.AddBuffer<Skeleton>(building);
            entityManager.AddBuffer<Bone>(building);
            entityManager.AddBuffer<BoneHistory>(building);
            Mod.Log.Info($"Bone spike: added skeleton buffers to building {building.Index}.");
        }

        // Same layout as the game's bone init: the sub-meshes' bones one after another. Other sizes reinitialise anyway.
        private static int RewriteBones(EntityManager entityManager, Entity building, Entity targetPrefab)
        {
            if (!entityManager.HasBuffer<Bone>(building) || !entityManager.HasBuffer<SubMesh>(targetPrefab))
                return 0;
            var subMeshes = entityManager.GetBuffer<SubMesh>(targetPrefab, true);
            int total = 0;
            for (int i = 0; i < subMeshes.Length; i++)
            {
                if (entityManager.HasBuffer<ProceduralBone>(subMeshes[i].m_SubMesh))
                    total += entityManager.GetBuffer<ProceduralBone>(subMeshes[i].m_SubMesh, true).Length;
            }
            var bones = entityManager.GetBuffer<Bone>(building);
            if (bones.Length != total)
                return 0;
            int offset = 0;
            for (int i = 0; i < subMeshes.Length; i++)
            {
                if (!entityManager.HasBuffer<ProceduralBone>(subMeshes[i].m_SubMesh))
                    continue;
                var prefabBones = entityManager.GetBuffer<ProceduralBone>(subMeshes[i].m_SubMesh, true);
                for (int b = 0; b < prefabBones.Length; b++)
                {
                    var bone = prefabBones[b];
                    bones[offset++] = new Bone
                    {
                        m_Position = bone.m_Position, m_Rotation = bone.m_Rotation, m_Scale = bone.m_Scale,
                    };
                }
            }
            return total;
        }

        private static Mesh RigCopy(Mesh source)
        {
            if (source == null)
                throw new ArgumentException("Render prefab returned a null mesh.");
            if (source.HasVertexAttribute(VertexAttribute.BlendIndices) ||
                source.HasVertexAttribute(VertexAttribute.BlendWeight))
                throw new InvalidOperationException($"Mesh {source.name} already has bone weights.");

            Mesh mesh = Object.Instantiate(source);
            mesh.name = source.name;
            var streams = new NativeArray<byte>[MaxStreams];
            try
            {
                int streamCount;
                using (var meshes = Mesh.AcquireReadOnlyMeshData(mesh))
                {
                    streamCount = meshes[0].vertexBufferCount;
                    if (streamCount >= MaxStreams)
                        throw new InvalidOperationException($"Mesh {source.name} has no free vertex stream.");
                    for (int s = 0; s < streamCount; s++)
                        streams[s] = new NativeArray<byte>(meshes[0].GetVertexData<byte>(s), Allocator.Temp);
                }

                var layout = new System.Collections.Generic.List<VertexAttributeDescriptor>(mesh.GetVertexAttributes())
                {
                    new(VertexAttribute.BlendWeight, VertexAttributeFormat.Float32, 4, streamCount),
                    new(VertexAttribute.BlendIndices, VertexAttributeFormat.UInt8, 4, streamCount),
                };
                var bounds = mesh.bounds;
                int vertexCount = mesh.vertexCount;
                mesh.SetVertexBufferParams(vertexCount, layout.ToArray());
                for (int s = 0; s < streamCount; s++)
                    mesh.SetVertexBufferData(streams[s], 0, 0, streams[s].Length, s, WriteFlags);

                using (var bones = new NativeArray<BoneVertex>(vertexCount, Allocator.Temp))
                {
                    var one = new BoneVertex { Weights = new float4(1f, 0f, 0f, 0f), Indices = 1u };
                    var writable = bones;
                    for (int i = 0; i < vertexCount; i++)
                        writable[i] = one;
                    mesh.SetVertexBufferData(bones, 0, 0, vertexCount, streamCount, WriteFlags);
                }
                mesh.bounds = bounds;
                return mesh;
            }
            catch
            {
                Object.Destroy(mesh);
                throw;
            }
            finally
            {
                foreach (var stream in streams)
                {
                    if (stream.IsCreated)
                        stream.Dispose();
                }
            }
        }

        private struct BoneVertex
        {
            public float4 Weights;
            public uint Indices;
        }
    }
}
#endif
