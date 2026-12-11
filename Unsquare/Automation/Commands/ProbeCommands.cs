#if UNSQUARE_AUTOMATION
using System.Collections.Generic;
using Colossal.Entities;
using Game.Buildings;
using Game.Common;
using Game.Net;
using Game.Prefabs;
using Game.Rendering;
using Game.Simulation;
using Game.UI;
using Newtonsoft.Json.Linq;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine.Profiling;
using Unsquare.Api;
using Unsquare.Core.Automation;
using Unsquare.Integration.Saves;
using Unsquare.UI.Overlay;
using AreaNode = Game.Areas.Node;
using AreaSubArea = Game.Areas.SubArea;
using NetSubNet = Game.Net.SubNet;
using Secondary = Game.Objects.Secondary;
using SubObject = Game.Objects.SubObject;
using Transform = Game.Objects.Transform;

namespace Unsquare.Automation.Commands
{
    /// <summary>
    /// Read-only views of what a deformation moved: props, ground areas, paths, terrain, the building's state. Positions
    /// are given in world space and in building space (x width, y up, z street side) so tests can compare with cages.
    /// </summary>
    internal sealed class ProbeCommands
    {
        private readonly BridgeContext _context;

        public ProbeCommands(BridgeContext context) => _context = context;

        private EntityManager Entities => _context.EntityManager;
        private EntityQuery _skeletons;

        public void Register(RouteTable<BridgeHandler> routes)
        {
            routes.Add("GET buildings/{ref}/info", Info);
            routes.Add("GET buildings/{ref}/subobjects", SubObjects);
            routes.Add("GET buildings/{ref}/areas", Areas);
            routes.Add("GET buildings/{ref}/nets", Nets);
            routes.Add("GET buildings/{ref}/lot", Lot);
            routes.Add("POST terrain/heights", TerrainHeights);
            routes.Add("GET buildings/{ref}/meshes", Meshes);
            routes.Add("GET overlay", Overlay);
            routes.Add("GET stats/render", RenderStats);
            routes.Add("POST stats/frames", FrameStats);
        }

        /// <summary>
        /// Frame times of the next frames (body: frames, default 600) as percentiles; the camera and simulation stay
        /// as they are, so set them first.
        /// </summary>
        private static CommandRun FrameStats(BridgeArgs args)
        {
            var times = new FrameTimes(math.max(1, args.Int("frames", 600)));
            var first = true;
            return CommandRun.Pending(() =>
            {
                // The first poll runs in the frame the request arrived: its time is not part of the run.
                if (!first)
                    times.Add(UnityEngine.Time.unscaledDeltaTime * 1000f);
                first = false;
                return times.IsFull ? CommandRun.Done(Json(times.Summarize())) : null;
            });
        }

        internal static JObject Json(FrameTimeSummary summary) => new()
        {
            ["frames"] = summary.Frames,
            ["seconds"] = BridgeContext.Round(summary.Seconds),
            ["meanMs"] = BridgeContext.Round(summary.Mean),
            ["medianMs"] = BridgeContext.Round(summary.Median),
            ["p95Ms"] = BridgeContext.Round(summary.P95),
            ["p99Ms"] = BridgeContext.Round(summary.P99),
            ["maxMs"] = BridgeContext.Round(summary.Max),
            ["over33"] = summary.Over33,
            ["over50"] = summary.Over50,
            ["over100"] = summary.Over100,
        };

        /// <summary>
        /// Costs of drawing the city, for comparing bones with bakes: mesh data the game holds for drawing (vertex and
        /// index bytes of loaded meshes), batches, skeleton heap, buildings on variants, memory and frame time.
        /// </summary>
        private CommandRun RenderStats(BridgeArgs args)
        {
            if (_skeletons == default)
                _skeletons = Entities.CreateEntityQuery(ComponentType.ReadOnly<Building>(),
                    ComponentType.ReadOnly<Skeleton>());
            int bones = 0;
            using (var entities = _skeletons.ToEntityArray(Allocator.Temp))
            {
                foreach (var entity in entities)
                {
                    if (Entities.TryGetBuffer<Bone>(entity, true, out var buffer))
                        bones += buffer.Length;
                }
            }
            var batchMeshes = _context.World.GetOrCreateSystemManaged<BatchMeshSystem>();
            var batches = _context.World.GetOrCreateSystemManaged<ManagedBatchSystem>();
            _context.World.GetOrCreateSystemManaged<ProceduralSkeletonSystem>().GetMemoryStats(out var heapAllocated,
                out var heapBuffer, out var heapCurrentUpload, out var heapUploadSize, out var heapAllocations);
            _gfxUsed ??= Recorder("Gfx Used Memory");
            _systemUsed ??= Recorder("System Used Memory");
            return CommandRun.Done(new JObject
            {
                ["meshMemoryBytes"] = batchMeshes.totalSizeInMemory,
                ["meshMemoryBudgetBytes"] = batchMeshes.memoryBudget,
                ["loadedMeshes"] = batchMeshes.loadedMeshCount,
                ["meshesLoading"] = batchMeshes.loadingRemaining,
                ["batchGroups"] = batches.groupCount,
                ["batches"] = batches.batchCount,
                ["motionVectors"] = _context.World.GetOrCreateSystemManaged<RenderingSystem>().motionVectors,
                ["skeletonHeap"] = new JObject
                {
                    ["allocatedBytes"] = heapAllocated,
                    ["bufferBytes"] = heapBuffer,
                    ["currentUploadBytes"] = heapCurrentUpload,
                    ["uploadBytes"] = heapUploadSize,
                    ["allocations"] = heapAllocations,
                },
                ["buildingsWithBones"] = _skeletons.CalculateEntityCount(),
                ["bones"] = bones,
                ["variants"] = VariantCounts(),
                ["gfxUsedBytes"] = Value(_gfxUsed.Value),
                ["systemUsedBytes"] = Value(_systemUsed.Value),
                ["graphicsDriverBytes"] = Profiler.GetAllocatedMemoryForGraphicsDriver(),
                ["allocatedBytes"] = Profiler.GetTotalAllocatedMemoryLong(),
                ["reservedBytes"] = Profiler.GetTotalReservedMemoryLong(),
                ["monoUsedBytes"] = Profiler.GetMonoUsedSizeLong(),
                ["frameMs"] = UnityEngine.Time.unscaledDeltaTime * 1000f,
                ["smoothFrameMs"] = UnityEngine.Time.smoothDeltaTime * 1000f,
            });
        }

        private ProfilerRecorder? _gfxUsed;
        private ProfilerRecorder? _systemUsed;

        // Release-player memory counters; they read 0 until a frame has passed and -1 where the build lacks them.
        private static ProfilerRecorder Recorder(string counter) =>
            ProfilerRecorder.StartNew(ProfilerCategory.Memory, counter);

        private static long Value(ProfilerRecorder recorder) => recorder.Valid ? recorder.CurrentValue : -1;

        // Buildings on Unsquare variants, their distinct prefabs, and how many of them draw with bones.
        private JObject VariantCounts()
        {
            var poses = _context.World.GetOrCreateSystemManaged<Integration.Systems.BonePoseSystem>();
            // Per prefab: 0 not a variant, 1 baked variant, 2 boned variant.
            var kinds = new Dictionary<Entity, int>();
            int buildings = 0, boned = 0;
            using (var all = _context.AllBuildings(Allocator.Temp))
                foreach (var building in all)
                {
                    var prefab = Entities.GetComponentData<PrefabRef>(building).m_Prefab;
                    if (!kinds.TryGetValue(prefab, out var kind))
                    {
                        kind = !Core.Naming.VariantNaming.IsVariantName(_context.PrefabName(building) ?? "") ? 0
                            : poses.TryGetRegistration(prefab, out _) ? 2 : 1;
                        kinds[prefab] = kind;
                    }
                    buildings += kind > 0 ? 1 : 0;
                    boned += kind == 2 ? 1 : 0;
                }
            int variantPrefabs = 0, bonedPrefabs = 0;
            foreach (var kind in kinds.Values)
            {
                variantPrefabs += kind > 0 ? 1 : 0;
                bonedPrefabs += kind == 2 ? 1 : 0;
            }
            return new JObject
            {
                ["buildings"] = buildings,
                ["bonedBuildings"] = boned,
                ["prefabs"] = variantPrefabs,
                ["bonedPrefabs"] = bonedPrefabs,
            };
        }

        /// <summary>
        /// The render meshes of the building's prefab with their bounds and those of every LOD, so tests can tell
        /// deformed meshes (baked clones with other bounds) from the base's.
        /// </summary>
        private CommandRun Meshes(BridgeArgs args) => WithBuilding(args, building =>
        {
            var list = new JArray();
            if (_context.Prefabs.TryGetPrefab(Entities.GetComponentData<PrefabRef>(building),
                    out ObjectGeometryPrefab prefab) && prefab != null && prefab.m_Meshes != null)
                foreach (var info in prefab.m_Meshes)
                {
                    if (info == null || !(info.m_Mesh is RenderPrefab render))
                        continue;
                    var lods = new JArray();
                    var lod = render.GetComponent<LodProperties>();
                    if (lod != null && lod.m_LodMeshes != null)
                        foreach (var level in lod.m_LodMeshes)
                            if (level != null)
                                lods.Add(MeshJson(level));
                    var json = MeshJson(render);
                    json["lods"] = lods;
                    list.Add(json);
                }
            var prefabEntity = Entities.GetComponentData<PrefabRef>(building).m_Prefab;
            var result = new JObject
            {
                ["prefab"] = _context.PrefabName(building),
                ["meshes"] = list,
                ["boneBuffer"] = Entities.TryGetBuffer<Bone>(building, true, out var bones) ? bones.Length : -1,
                ["skeletons"] = Entities.TryGetBuffer<Skeleton>(building, true, out var skeletons) ? skeletons.Length : -1,
                ["pose"] = PoseJson(building, prefabEntity),
            };
            if (Entities.TryGetComponent(prefabEntity, out ObjectGeometryData geometry))
                result["geometry"] = new JObject
                {
                    ["min"] = BridgeContext.Json(geometry.m_Bounds.min),
                    ["max"] = BridgeContext.Json(geometry.m_Bounds.max),
                    ["size"] = BridgeContext.Json(geometry.m_Size),
                };
            if (Entities.TryGetComponent(prefabEntity, out BuildingTerraformData terraform))
                result["terraformFlat"] = new JObject
                {
                    ["x0"] = BridgeContext.Json(terraform.m_FlatX0), ["z0"] = BridgeContext.Json(terraform.m_FlatZ0),
                    ["x1"] = BridgeContext.Json(terraform.m_FlatX1), ["z1"] = BridgeContext.Json(terraform.m_FlatZ1),
                };
            return result;
        });

        // Whether the building's bones hold the pose registered for its prefab (BonePoseSystem); null without one.
        private JToken PoseJson(Entity building, Entity prefab)
        {
            var poses = _context.World.GetOrCreateSystemManaged<Integration.Systems.BonePoseSystem>();
            if (!poses.TryGetPoses(prefab, out int boneCount, out var values, out var indices, Allocator.Temp))
                return JValue.CreateNull();
            using (values)
            using (indices)
            {
                if (!Entities.TryGetBuffer<Bone>(building, true, out var bones) || bones.Length != boneCount)
                    return new JObject { ["registered"] = boneCount, ["matches"] = false };
                float worst = 0f;
                for (int i = 0; i < values.Length; i++)
                {
                    var have = bones[indices[i]];
                    var want = values[i];
                    worst = math.max(worst, math.cmax(math.abs(have.m_Position - want.m_Position)));
                    worst = math.max(worst, math.cmax(math.abs(have.m_Scale - want.m_Scale)));
                    worst = math.max(worst, 1f - math.abs(math.dot(have.m_Rotation.value, want.m_Rotation.value)));
                }
                float skinWorst = SkinWorst(poses, building, prefab, bones);
                return new JObject
                {
                    ["registered"] = boneCount, ["matches"] = worst < 1e-4f && skinWorst < 1e-3f, ["worst"] = worst,
                    ["skinWorst"] = skinWorst,
                };
            }
        }

        // Chains the building's bones through the game's hierarchy, as its skinning does, and compares each bone's
        // map with the one the layout intends for its bind index: catches bones written in the wrong order.
        private float SkinWorst(Integration.Systems.BonePoseSystem poses, Entity building, Entity prefab,
            DynamicBuffer<Bone> bones)
        {
            if (!poses.TryGetRegistration(prefab, out var segments))
                return float.MaxValue;
            float worst = 0f;
            foreach (var segment in segments)
            {
                if (!Entities.TryGetBuffer<ProceduralBone>(segment.Mesh, true, out var meshBones) ||
                    segment.BoneOffset + meshBones.Length > bones.Length)
                    return float.MaxValue;
                var chain = new float4x4[meshBones.Length];
                for (int i = 0; i < meshBones.Length; i++)
                {
                    var bone = bones[segment.BoneOffset + i];
                    chain[i] = float4x4.TRS(bone.m_Position, bone.m_Rotation, bone.m_Scale);
                    if (meshBones[i].m_ParentIndex >= 0)
                        chain[i] = math.mul(chain[meshBones[i].m_ParentIndex], chain[i]);
                    var want = segment.SkinByBind[meshBones[i].m_BindIndex];
                    for (int c = 0; c < 4; c++)
                        worst = math.max(worst, math.cmax(math.abs(chain[i][c] - want[c])));
                }
            }
            return worst;
        }

        // Bone variants carry two bones per piece (RigMeshBuilder, BonedPrefab): 2 = affine, 18 = 3x3, 72 = 6x6.
        private static JObject MeshJson(RenderPrefab render)
        {
            var animation = render.GetComponent<ProceduralAnimationProperties>();
            int bones = animation != null && animation.m_Bones != null ? animation.m_Bones.Length : 0;
            return new JObject
            {
                ["name"] = render.name,
                ["asset"] = render.geometryAsset != null ? render.geometryAsset.name : null,
                ["min"] = BridgeContext.Json(render.bounds.min),
                ["max"] = BridgeContext.Json(render.bounds.max),
                ["vertices"] = render.vertexCount,
                ["bones"] = bones,
                ["pieces"] = bones / 2,
            };
        }

        /// <summary>Sizes the cage overlay draws with now (from the options).</summary>
        private CommandRun Overlay(BridgeArgs args)
        {
            var style = _context.World.GetOrCreateSystemManaged<CageOverlaySystem>().Style;
            return CommandRun.Done(new JObject
            {
                ["lineRadius"] = style.LineRadius,
                ["handleDiameter"] = style.HandleDiameter,
                ["selectedHandleDiameter"] = style.SelectedHandleDiameter,
                ["axisLength"] = style.AxisLength,
                ["gizmoScreenSize"] = style.GizmoScreenSize,
            });
        }

        private CommandRun Info(BridgeArgs args) => WithBuilding(args, building =>
        {
            var prefab = Entities.GetComponentData<PrefabRef>(building).m_Prefab;
            var upgrades = new JArray();
            if (Entities.TryGetBuffer<InstalledUpgrade>(building, true, out var installed))
                foreach (var upgrade in installed)
                    upgrades.Add(new JObject
                    {
                        ["id"] = BridgeContext.Id(upgrade.m_Upgrade),
                        ["prefab"] = _context.PrefabName(upgrade.m_Upgrade),
                    });
            // Upgrades the building's menu offers: a cloned upgrade must never show up here.
            var options = new JArray();
            if (Entities.TryGetBuffer<BuildingUpgradeElement>(prefab, true, out var offered))
                foreach (var option in offered)
                    options.Add(_context.Prefabs.TryGetPrefab(option.m_Upgrade, out PrefabBase upgradePrefab) &&
                                upgradePrefab != null
                        ? upgradePrefab.name
                        : BridgeContext.Id(option.m_Upgrade));
            return new JObject
            {
                ["prefab"] = _context.PrefabName(building),
                ["name"] = _context.World.GetOrCreateSystemManaged<NameSystem>().GetRenderedLabelName(building),
                ["upgradeOptions"] = options,
                ["level"] = Entities.TryGetComponent<SpawnableBuildingData>(prefab, out var spawnable)
                    ? spawnable.m_Level
                    : (int?)null,
                ["renters"] = Entities.TryGetBuffer<Renter>(building, true, out var renters) ? renters.Length : 0,
                ["condemned"] = Entities.HasComponent<Condemned>(building),
                ["abandoned"] = Entities.HasComponent<Abandoned>(building),
                ["underConstruction"] = Entities.HasComponent<Game.Objects.UnderConstruction>(building),
                ["savedCage"] = Entities.HasComponent<SavedCage>(building),
                ["upgrades"] = upgrades,
            };
        });

        /// <summary>Props and attached sub-buildings: prefab, position and the directions of their local axes.</summary>
        private CommandRun SubObjects(BridgeArgs args) => WithBuilding(args, building =>
        {
            var transform = Entities.GetComponentData<Transform>(building);
            var list = new JArray();
            if (Entities.TryGetBuffer<SubObject>(building, true, out var subObjects))
                foreach (var sub in subObjects)
                {
                    if (!Entities.TryGetComponent<Transform>(sub.m_SubObject, out var own))
                        continue;
                    list.Add(new JObject
                    {
                        ["id"] = BridgeContext.Id(sub.m_SubObject),
                        ["prefab"] = _context.PrefabName(sub.m_SubObject),
                        // Made by the game, not the prefab: e.g. road utility hook-ups at the building's origin.
                        ["secondary"] = Entities.HasComponent<Secondary>(sub.m_SubObject),
                        ["world"] = BridgeContext.Json(own.m_Position),
                        ["local"] = BridgeContext.Json(BuildingSpace.PointToBuilding(transform, own.m_Position)),
                        ["forward"] = BridgeContext.Json(BuildingSpace.DirectionToBuilding(transform,
                            math.rotate(own.m_Rotation, new float3(0, 0, 1)))),
                        ["up"] = BridgeContext.Json(BuildingSpace.DirectionToBuilding(transform,
                            math.rotate(own.m_Rotation, new float3(0, 1, 0)))),
                    });
                }
            return new JObject { ["count"] = list.Count, ["subObjects"] = list };
        });

        /// <summary>Ground areas (paving, grass, …) owned by the building, with their outline points.</summary>
        private CommandRun Areas(BridgeArgs args) => WithBuilding(args, building =>
        {
            var transform = Entities.GetComponentData<Transform>(building);
            var list = new JArray();
            if (Entities.TryGetBuffer<AreaSubArea>(building, true, out var areas))
                foreach (var area in areas)
                {
                    if (!Entities.TryGetBuffer<AreaNode>(area.m_Area, true, out var nodes))
                        continue;
                    var points = new JArray();
                    foreach (var node in nodes)
                        points.Add(BridgeContext.Json(BuildingSpace.PointToBuilding(transform, node.m_Position)));
                    list.Add(new JObject
                    {
                        ["id"] = BridgeContext.Id(area.m_Area),
                        ["prefab"] = _context.PrefabName(area.m_Area),
                        ["local"] = points,
                    });
                }
            return new JObject { ["count"] = list.Count, ["areas"] = list };
        });

        /// <summary>
        /// Paths and other nets owned by the building: nodes (with how many edges meet there, owned or not) and edges
        /// (their end nodes), so tests can check positions and that nothing came apart.
        /// </summary>
        private CommandRun Nets(BridgeArgs args) => WithBuilding(args, building =>
        {
            var transform = Entities.GetComponentData<Transform>(building);
            var nodes = new Dictionary<Entity, JObject>();
            var edges = new JArray();
            if (Entities.TryGetBuffer<NetSubNet>(building, true, out var subNets))
                foreach (var subNet in subNets)
                {
                    var net = subNet.m_SubNet;
                    if (Entities.TryGetComponent<Edge>(net, out var edge))
                    {
                        AddNode(edge.m_Start);
                        AddNode(edge.m_End);
                        edges.Add(new JObject
                        {
                            ["id"] = BridgeContext.Id(net),
                            ["prefab"] = _context.PrefabName(net),
                            ["start"] = BridgeContext.Id(edge.m_Start),
                            ["end"] = BridgeContext.Id(edge.m_End),
                            ["length"] = Entities.TryGetComponent<Curve>(net, out var curve)
                                ? BridgeContext.Round(curve.m_Length)
                                : (float?)null,
                        });
                    }
                    else if (Entities.HasComponent<Node>(net))
                        AddNode(net);
                }

            void AddNode(Entity node)
            {
                if (nodes.ContainsKey(node) || !Entities.TryGetComponent<Node>(node, out var data))
                    return;
                nodes[node] = new JObject
                {
                    ["id"] = BridgeContext.Id(node),
                    ["local"] = BridgeContext.Json(BuildingSpace.PointToBuilding(transform, data.m_Position)),
                    ["edges"] = Entities.TryGetBuffer<ConnectedEdge>(node, true, out var connected) ? connected.Length : 0,
                    ["deleted"] = Entities.HasComponent<Deleted>(node),
                };
            }

            return new JObject { ["nodes"] = new JArray(nodes.Values), ["edges"] = edges };
        });

        /// <summary>The lot's edge heights the game blends the terrain with (relative to the building).</summary>
        private CommandRun Lot(BridgeArgs args) => WithBuilding(args, building =>
            Entities.TryGetComponent<Lot>(building, out var lot)
                ? new JObject
                {
                    ["front"] = BridgeContext.Json(lot.m_FrontHeights),
                    ["right"] = BridgeContext.Json(lot.m_RightHeights),
                    ["back"] = BridgeContext.Json(lot.m_BackHeights),
                    ["left"] = BridgeContext.Json(lot.m_LeftHeights),
                }
                : new JObject());

        /// <summary>
        /// Current terrain heights (with lots and roads applied). Body: points [[x, z], …]; with building, points are
        /// in its space and heights are relative to its ground, otherwise world xz and world heights.
        /// </summary>
        private CommandRun TerrainHeights(BridgeArgs args)
        {
            Transform? transform = null;
            if (args.Has("building"))
            {
                if (!_context.TryResolve(args.String("building"), out var building, out var error))
                    return CommandRun.Fail(404, error);
                transform = Entities.GetComponentData<Transform>(building);
            }
            var points = args.Points("points");
            var terrain = _context.World.GetOrCreateSystemManaged<TerrainSystem>();
            var data = terrain.GetHeightData(true);
            var heights = new JArray();
            foreach (var point in points)
            {
                var world = transform.HasValue
                    ? BuildingSpace.PointToWorld(transform.Value, new float3(point.x, 0, point.y))
                    : new float3(point.x, 0, point.y);
                var height = TerrainUtils.SampleHeight(ref data, world);
                heights.Add(BridgeContext.Round(transform.HasValue ? height - transform.Value.m_Position.y : height));
            }
            return CommandRun.Done(new JObject { ["heights"] = heights });
        }

        private CommandRun WithBuilding(BridgeArgs args, System.Func<Entity, JToken> probe)
        {
            if (!BridgeContext.InGame)
                return CommandRun.Fail(409, "Not in a loaded city.");
            return _context.TryResolve(args.String("ref"), out var building, out var error)
                ? CommandRun.Done(probe(building))
                : CommandRun.Fail(404, error);
        }
    }
}
#endif
