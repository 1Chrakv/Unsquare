using System;
using Unity.Entities;
using Unity.Mathematics;
using Unsquare.Core.Cage;
using Unsquare.Core.Editing;
using Unsquare.Core.Options;
using Unsquare.Core.Persistence;
using Unsquare.Core.Terrain;

namespace Unsquare.Api
{
    /// <summary>
    /// UI entry point for deforming buildings via their two cages (building and lot, see <see cref="CageTarget"/>).
    /// All positions and deltas are in building space (see <see cref="BuildingSpace"/>). Main thread only; obtain it
    /// via <see cref="UnsquareApi"/>.
    /// </summary>
    public interface IBuildingDeformService
    {
        /// <summary>Raised when a building's cage state changed; query it with <see cref="TryGetCage"/>.</summary>
        event Action<Entity> CageChanged;

        /// <summary>A building's cage as the target sees it; false for objects without a lot (not deformable).</summary>
        bool TryGetCage(Entity building, CageTarget target, out CageState state);

        /// <summary>
        /// Like <see cref="TryGetCage"/>, but also for buildings on another mod's variant not taken over yet (e.g.
        /// Placemaker's): their cage as converting would give it. For hover previews only; they can't be edited.
        /// </summary>
        bool TryGetPreviewCage(Entity building, CageTarget target, out CageState state);

        /// <summary>
        /// Moves the start state's cage to <paramref name="view"/> (offsets on <see cref="CageState.Box"/>); bakes after
        /// the rebake delay unless <see cref="BakeNow"/> follows. Drags pass the state from drag start, so rounding never
        /// drifts; other edits pass the current state.
        /// </summary>
        DeformRequestResult SetOffsets(Entity building, in CageState start, CageOffsets view);

        /// <summary>Ends the rebake delay of the building's pending edit, e.g. on drag release; no-op if none.</summary>
        void BakeNow(Entity building);

        /// <summary>
        /// Sets what follows the building's walls on the ground (<see cref="BlendMode"/>). While the cages are linked it
        /// is kept for the next split (in memory only, since linked variants don't depend on it).
        /// </summary>
        DeformRequestResult SetBlendMode(Entity building, BlendMode mode);

        /// <summary>Switches whether the lot terrain follows the lot cage; LotUndeformed without a lot deformation.</summary>
        DeformRequestResult SetTerrainLift(Entity building, bool lift);

        /// <summary>
        /// Sets whether bones or a bake draw the building's meshes, or the planner picks; saved with the building.
        /// While its own meshes are undeformed the choice waits (unsaved) for their first deformation.
        /// </summary>
        DeformRequestResult SetMeshMethod(Entity building, MeshMethod method);

        /// <summary>
        /// Lot and Both: moves the bottom corners onto the original terrain, before lots and roads flattened it (see
        /// <see cref="GroundFitMode"/>). Building: seats the building on its lot's ground. <paramref name="done"/> gets
        /// the deformation before the fit and the result, possibly before this returns.
        /// </summary>
        /// <returns>False if the building is not deformable or the terrain cannot be read.</returns>
        bool TryFitToGround(Entity building, CageTarget target, GroundFitMode mode,
            Action<DeformSpec, DeformRequestResult> done);

        /// <summary>
        /// Aligns the target cage's left, back or right face to the nearest road or neighbour edge (see
        /// <see cref="AlignMode"/>): their building cages in Building mode, their lots otherwise. NoNeighbour when there
        /// is no neighbour within the options' reach.
        /// </summary>
        DeformRequestResult AlignToNeighbour(Entity building, CageTarget target, AlignSide side, AlignMode mode,
            NeighbourAlignOptions options);

        /// <summary>
        /// Moves the bottom of the target cage's left, back or right side up or down to the ground height of the
        /// neighbour that <see cref="AlignToNeighbour"/> would use; NoNeighbour when there is none.
        /// </summary>
        DeformRequestResult AlignGroundToNeighbour(Entity building, CageTarget target, AlignSide side,
            NeighbourAlignOptions options);

        /// <summary>Requests both cages and the terrain flag as given on the lot box, e.g. to replay an undo step.</summary>
        /// <param name="editView">Edit-cage offsets shown when the spec was made (undo history); kept for display when
        /// they convert to the spec on the lot box, so a raised cage shows the step the user saw.</param>
        DeformRequestResult Apply(Entity building, DeformSpec spec, CageOffsets editView = null);

        /// <summary>Nudges a handle of the target cage relative to its current view, e.g. for +/- buttons.</summary>
        DeformRequestResult MoveHandle(Entity building, CageTarget target, CageHandle handle, float3 delta);

        /// <summary>Reverts the target cage to its original shape; Both reverts the building to its original prefab.</summary>
        DeformRequestResult Reset(Entity building, CageTarget target);

        /// <summary>
        /// Links the cages again: <paramref name="follower"/> Building drops the building's own shape, Lot gives the
        /// lot the building's shape. AlreadyLinked while linked.
        /// </summary>
        DeformRequestResult Link(Entity building, CageTarget follower);

        /// <summary>Reverts every deformed building in the city (uninstall path); returns how many.</summary>
        int ResetAll();

        /// <summary>
        /// Converts the city's FlexIt buildings (FlexIt must be running): tapers and shears become Unsquare cages,
        /// corner fits become the closest cage, arches and bends go back to their original prefab. Same entity.
        /// </summary>
        FlexItImportResult ImportFlexIt();

        /// <summary>
        /// For players who resaved all their old saves: archives the variants that saves from before 1.2 need, so they
        /// are no longer restored at every start. Warns with the loaded city's buildings whose old shape failed to load.
        /// </summary>
        LegacySavesResult RetireLegacyManifest();

        /// <summary>Brings archived variants of old saves back; they load with the next save opened.</summary>
        LegacySavesResult RestoreLegacyShapes();

        /// <summary>Brings back only the archived variants the loaded city is missing; they load when it is loaded again.</summary>
        LegacySavesResult RestoreArchivedShapes();

        /// <summary>
        /// A city was loaded with deformed buildings in the format of saves from before 1.2: convertible ones (saving
        /// over the same file converts them) or ones missing because their variants are only archived.
        /// </summary>
        event Action<LegacySaveCounts> LegacySaveLoaded;

        /// <summary>Current tunables (limits, attachments, rebake delay, geometry cache size, lot sync).</summary>
        PipelineOptions Options { get; }

        /// <summary>Replaces the tunables; applies to later requests and new variants, not to existing ones.</summary>
        void Configure(PipelineOptions options);
    }
}
