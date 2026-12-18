#if UNSQUARE_AUTOMATION
using System.Collections.Generic;
using Colossal.Entities;
using Game;
using Game.Buildings;
using Game.Prefabs;
using Game.Rendering;
using Newtonsoft.Json.Linq;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine.Profiling;
using Unsquare.Core.Automation;
using Unsquare.Core.Naming;
using Unsquare.Integration.Systems;

namespace Unsquare.Automation.Commands
{
    /// <summary>Costs of drawing the city (memory, batches, frame times) for the runs in <c>IngameTests/perf</c>.</summary>
    internal sealed class PerfCommands
    {
        private readonly BridgeContext _context;
        private EntityQuery _skeletons;

        public PerfCommands(BridgeContext context) => _context = context;

        private EntityManager Entities => _context.EntityManager;

        public void Register(RouteTable<BridgeHandler> routes)
        {
            routes.Add("GET stats/render", RenderStats);
            routes.Add("POST stats/frames", FrameStats);
            routes.Add("POST view/tour", Tour);
        }

        /// <summary>
        /// For comparing bones with bakes: mesh data the game holds for drawing (vertex and index bytes of loaded
        /// meshes), batch groups, skeleton heap, buildings on variants, memory and frame time.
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
            _context.World.GetOrCreateSystemManaged<ProceduralSkeletonSystem>().GetMemoryStats(out var heapAllocated,
                out var heapBuffer, out _, out _, out _);
            return CommandRun.Done(new JObject
            {
                ["meshMemoryBytes"] = batchMeshes.totalSizeInMemory,
                ["loadedMeshes"] = batchMeshes.loadedMeshCount,
                ["batchGroups"] = _context.World.GetOrCreateSystemManaged<ManagedBatchSystem>().groupCount,
                ["skeletonHeap"] = new JObject { ["allocatedBytes"] = heapAllocated, ["bufferBytes"] = heapBuffer },
                ["buildingsWithBones"] = _skeletons.CalculateEntityCount(),
                ["bones"] = bones,
                ["variants"] = VariantCounts(),
                ["allocatedBytes"] = Profiler.GetTotalAllocatedMemoryLong(),
                ["smoothFrameMs"] = UnityEngine.Time.smoothDeltaTime * 1000f,
            });
        }

        // Buildings on Unsquare variants, their distinct prefabs, and how many of them draw with bones.
        private JObject VariantCounts()
        {
            var poses = _context.World.GetOrCreateSystemManaged<BonePoseSystem>();
            // Per prefab: 0 not a variant, 1 baked variant, 2 boned variant.
            var kinds = new Dictionary<Entity, int>();
            int buildings = 0, boned = 0;
            using (var all = _context.AllBuildings(Allocator.Temp))
                foreach (var building in all)
                {
                    var prefab = Entities.GetComponentData<PrefabRef>(building).m_Prefab;
                    if (!kinds.TryGetValue(prefab, out var kind))
                    {
                        kind = !VariantNaming.IsVariantName(_context.PrefabName(building) ?? "") ? 0
                            : poses.TryGetPose(prefab, out _) ? 2 : 1;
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

        private static JObject Json(FrameTimeSummary summary) => new()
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
        /// Flies the camera through waypoints ({point, yaw, pitch, distance}) over a fixed number of frames (default
        /// 1200) and returns the frame times on the way; the same frames are drawn on every run.
        /// </summary>
        private static CommandRun Tour(BridgeArgs args)
        {
            if (!BridgeContext.InGame || !ViewCommands.TryController(out var controller))
                return CommandRun.Fail(409, "Not in a loaded city.");
            var waypoints = new List<CameraWaypoint>();
            foreach (var point in args.Objects("waypoints"))
                waypoints.Add(new CameraWaypoint(point.Float3("point"), point.Float("yaw", 0f),
                    point.Float("pitch", 45f), point.Float("distance", 500f)));
            if (waypoints.Count < 2)
                return CommandRun.Fail(400, "A tour needs at least two waypoints.");
            var tour = new CameraTour(waypoints);
            int frames = math.max(1, args.Int("frames", 1200));
            var times = new FrameTimes(frames);
            int frame = -1;
            return CommandRun.Pending(() =>
            {
                if (frame >= 0)
                    times.Add(UnityEngine.Time.unscaledDeltaTime * 1000f);
                frame++;
                if (times.IsFull)
                {
                    var json = Json(times.Summarize());
                    json["camera"] = ViewCommands.CameraJson(controller);
                    return CommandRun.Done(json);
                }
                var view = tour.At(frame / (float)frames);
                controller.pivot = view.Pivot;
                controller.angle = new float2(ViewCommands.Wrap(view.Yaw), view.Pitch);
                controller.zoom = math.clamp(view.Distance, controller.zoomRange.min, controller.zoomRange.max);
                return null;
            });
        }
    }
}
#endif
