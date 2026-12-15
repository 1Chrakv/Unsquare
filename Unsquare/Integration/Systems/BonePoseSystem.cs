using System.Collections.Generic;
using Game;
using Game.Prefabs;
using Game.Rendering;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unsquare.Integration.Entities;

namespace Unsquare.Integration.Systems
{
    /// <summary>
    /// Writes the shape of buildings drawn with bones into their bones. Every shape of a rig shares one render prefab
    /// at rest, and the game refills a building's bones from it whenever the building enters view or changes, so this
    /// runs right after that refill (before bone histories are taken) on the entries the game just updated.
    /// </summary>
    public partial class BonePoseSystem : GameSystemBase
    {
        private PreCullingSystem _preCulling;
        private NativeParallelHashMap<Entity, PoseRange> _ranges;
        private NativeList<PoseSegment> _segments;
        private NativeList<Bone> _values;
        private JobHandle _lastJob;
        private readonly Dictionary<Entity, BuildingPose> _poses = new();

        protected override void OnCreate()
        {
            base.OnCreate();
            _preCulling = World.GetOrCreateSystemManaged<PreCullingSystem>();
            _ranges = new NativeParallelHashMap<Entity, PoseRange>(64, Allocator.Persistent);
            _segments = new NativeList<PoseSegment>(64, Allocator.Persistent);
            _values = new NativeList<Bone>(1024, Allocator.Persistent);
            Enabled = false;
        }

        protected override void OnDestroy()
        {
            _lastJob.Complete();
            _ranges.Dispose();
            _segments.Dispose();
            _values.Dispose();
            base.OnDestroy();
        }

        /// <summary>
        /// Sets the pose of <paramref name="prefab"/>'s buildings, once per variant: its prefab and shape stay for the
        /// session.
        /// </summary>
        internal void Register(Entity prefab, BuildingPose pose)
        {
            _lastJob.Complete();
            int firstSegment = _segments.Length;
            foreach (var mesh in pose.Meshes)
            {
                _segments.Add(new PoseSegment
                {
                    BoneOffset = mesh.BoneOffset, ValueStart = _values.Length, Count = mesh.Layout.Length,
                });
                // The game sorts a mesh's bones by depth (unstably); their bind index keeps the authored order.
                var bones = EntityManager.GetBuffer<ProceduralBone>(mesh.Mesh, true);
                for (int i = 0; i < mesh.Layout.Length; i++)
                {
                    var value = mesh.Layout[bones[i].m_BindIndex];
                    _values.Add(new Bone { m_Position = value.Position, m_Rotation = value.Rotation, m_Scale = value.Scale });
                }
            }
            _ranges[prefab] = new PoseRange
            {
                SegmentStart = firstSegment, SegmentCount = pose.Meshes.Count, BoneCount = pose.BoneCount,
            };
            _poses[prefab] = pose;
            Enabled = true;
        }

        /// <summary>Variant prefabs (buildings and extensions) drawn with bones.</summary>
        internal IReadOnlyCollection<Entity> PosedPrefabs => _poses.Keys;

        /// <summary>The pose registered for <paramref name="prefab"/>; false if it isn't drawn with bones.</summary>
        internal bool TryGetPose(Entity prefab, out BuildingPose pose) => _poses.TryGetValue(prefab, out pose);

        protected override void OnUpdate()
        {
            var updated = _preCulling.GetUpdatedData(readOnly: true, out var cullingDependencies);
            var job = new WritePosesJob
            {
                CullingData = updated.AsDeferredJobArray(),
                PrefabRefs = GetComponentLookup<PrefabRef>(true),
                Ranges = _ranges,
                Segments = _segments.AsArray(),
                Values = _values.AsArray(),
                Bones = GetBufferLookup<Bone>(),
                Skeletons = GetBufferLookup<Skeleton>(),
            }.Schedule(updated, 16, JobHandle.CombineDependencies(Dependency, cullingDependencies));
            _preCulling.AddCullingDataReader(job);
            _lastJob = job;
            Dependency = job;
        }

        private struct PoseRange
        {
            public int SegmentStart;
            public int SegmentCount;
            public int BoneCount;
        }

        private struct PoseSegment
        {
            public int BoneOffset;
            public int ValueStart;
            public int Count;
        }

        [BurstCompile]
        private struct WritePosesJob : IJobParallelForDefer
        {
            private const PreCullingFlags Refilled = PreCullingFlags.NearCameraUpdated | PreCullingFlags.Updated;

            [ReadOnly] public NativeArray<PreCullingData> CullingData;
            [ReadOnly] public ComponentLookup<PrefabRef> PrefabRefs;
            [ReadOnly] public NativeParallelHashMap<Entity, PoseRange> Ranges;
            [ReadOnly] public NativeArray<PoseSegment> Segments;
            [ReadOnly] public NativeArray<Bone> Values;
            // Each culling entry is a different entity, so the writes never collide.
            [NativeDisableParallelForRestriction] public BufferLookup<Bone> Bones;
            [NativeDisableParallelForRestriction] public BufferLookup<Skeleton> Skeletons;

            public void Execute(int index)
            {
                var data = CullingData[index];
                if ((data.m_Flags & PreCullingFlags.Skeleton) == 0 || (data.m_Flags & PreCullingFlags.NearCamera) == 0 ||
                    (data.m_Flags & Refilled) == 0)
                    return;
                if (!PrefabRefs.TryGetComponent(data.m_Entity, out var prefabRef) ||
                    !Ranges.TryGetValue(prefabRef.m_Prefab, out var range) ||
                    !Bones.TryGetBuffer(data.m_Entity, out var bones) || bones.Length != range.BoneCount)
                    return;
                for (int s = 0; s < range.SegmentCount; s++)
                {
                    var segment = Segments[range.SegmentStart + s];
                    for (int i = 0; i < segment.Count; i++)
                        bones[segment.BoneOffset + i] = Values[segment.ValueStart + i];
                }
                if (!Skeletons.TryGetBuffer(data.m_Entity, out var skeletons))
                    return;
                for (int i = 0; i < skeletons.Length; i++)
                {
                    var skeleton = skeletons[i];
                    skeleton.m_CurrentUpdated = true;
                    skeleton.m_HistoryUpdated = true;
                    skeletons[i] = skeleton;
                }
            }
        }
    }
}
