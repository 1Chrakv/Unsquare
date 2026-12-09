using System.Collections.Generic;
using Game;
using Game.Prefabs;
using Game.Rendering;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;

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
        private readonly Dictionary<Entity, PoseSegmentData[]> _registered = new();

        /// <summary>Variant prefabs whose buildings get poses.</summary>
        public int RegisteredCount => _ranges.Count();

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
        /// Sets the poses of <paramref name="prefab"/>'s buildings: <paramref name="boneCount"/> bones in all, and per
        /// segment the bones from its offset on. Variant prefabs live for the session, so registrations are kept.
        /// </summary>
        internal void Register(Entity prefab, int boneCount, PoseSegmentData[] segments)
        {
            _lastJob.Complete();
            var range = new PoseRange { SegmentStart = _segments.Length, SegmentCount = segments.Length, BoneCount = boneCount };
            foreach (var segment in segments)
            {
                _segments.Add(new PoseSegment
                {
                    BoneOffset = segment.BoneOffset, ValueStart = _values.Length, Count = segment.Values.Length,
                });
                foreach (var value in segment.Values)
                    _values.Add(new Bone { m_Position = value.Position, m_Rotation = value.Rotation, m_Scale = value.Scale });
            }
            _ranges[prefab] = range; // a repeated registration leaves its old values unused
            _registered[prefab] = segments;
            Enabled = true;
        }

        /// <summary>The registered poses of <paramref name="prefab"/> in bone order; false if it has none.</summary>
        internal bool TryGetPoses(Entity prefab, out int boneCount, out NativeArray<Bone> values,
            out NativeArray<int> boneIndices, Allocator allocator)
        {
            _lastJob.Complete();
            values = default;
            boneIndices = default;
            boneCount = 0;
            if (!_ranges.TryGetValue(prefab, out var range))
                return false;
            boneCount = range.BoneCount;
            int total = 0;
            for (int s = 0; s < range.SegmentCount; s++)
                total += _segments[range.SegmentStart + s].Count;
            values = new NativeArray<Bone>(total, allocator);
            boneIndices = new NativeArray<int>(total, allocator);
            int n = 0;
            for (int s = 0; s < range.SegmentCount; s++)
            {
                var segment = _segments[range.SegmentStart + s];
                for (int i = 0; i < segment.Count; i++, n++)
                {
                    values[n] = _values[segment.ValueStart + i];
                    boneIndices[n] = segment.BoneOffset + i;
                }
            }
            return true;
        }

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

        /// <summary>What was registered for <paramref name="prefab"/>, for checks; false if nothing.</summary>
        internal bool TryGetRegistration(Entity prefab, out PoseSegmentData[] segments) =>
            _registered.TryGetValue(prefab, out segments);

        /// <summary>
        /// One mesh's bones from <see cref="BoneOffset"/> on, in the game's bone order; <see cref="SkinByBind"/> is
        /// the map each bone should end up with (by bind index), worked out from the layout, for checks.
        /// </summary>
        internal readonly struct PoseSegmentData
        {
            public PoseSegmentData(int boneOffset, Entity mesh, Core.Bones.BoneValue[] values, float4x4[] skinByBind)
            {
                BoneOffset = boneOffset;
                Mesh = mesh;
                Values = values;
                SkinByBind = skinByBind;
            }

            public int BoneOffset { get; }
            public Entity Mesh { get; }
            public Core.Bones.BoneValue[] Values { get; }
            public float4x4[] SkinByBind { get; }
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
