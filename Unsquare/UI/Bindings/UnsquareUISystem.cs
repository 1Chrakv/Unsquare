using System;
using Colossal.UI.Binding;
using Game.UI;
using Unity.Mathematics;
using Unsquare.Core.Bones;
using Unsquare.Api;
using Unsquare.Core.Cage;
using Unsquare.Core.Editing;
using Unsquare.Core.Terrain;
using Unsquare.UI.Editing;
using Unsquare.UI.Input;
using Unsquare.UI.Tool;

namespace Unsquare.UI.Bindings
{
    /// <summary>
    /// Bindings for the UI module (UiModule/): the mode toggle behind the toolbar button and the floating tool
    /// window above the edited building. Group and names must match unsquare-toggle.tsx and tool-window.tsx.
    /// </summary>
    public partial class UnsquareUISystem : UISystemBase
    {
        private const string Group = "Unsquare";

        // Keeps the window's anchor this far from the screen border (share of the screen size).
        private const float ScreenMargin = 0.04f;

        // How long the hint under the tool window names a failure.
        private const float ProblemSeconds = 4f;

        private readonly float3[] _cornerViewports = new float3[CageTopology.CornerCount];
        private UnsquareToolSystem _tool;
        private CageEditorSystem _editor;
        private UnsquareSettings _settings;
        private bool _loggedAnchorFailure;
        private int _shownProblemCount;
        private float _problemShownAt = float.NegativeInfinity;

        protected override void OnCreate()
        {
            base.OnCreate();
            _tool = World.GetOrCreateSystemManaged<UnsquareToolSystem>();
            _editor = World.GetOrCreateSystemManaged<CageEditorSystem>();
            AddUpdateBinding(new GetterValueBinding<bool>(Group, "modeActive", () => _tool.IsActive));
            AddBinding(new TriggerBinding(Group, "toggleMode", () => _tool.Toggle()));
            AddUpdateBinding(new GetterValueBinding<string>(Group, "buttonPosition",
                () => (_settings?.ToButtonPosition() ?? ButtonPosition.Bottom).ToString()));

            AddUpdateBinding(new GetterValueBinding<ToolWindowAnchor>(Group, "toolWindow", GetToolWindowAnchor,
                new ValueWriter<ToolWindowAnchor>()));
            AddUpdateBinding(new GetterValueBinding<string>(Group, "pickKind",
                () => _editor.Session.Selection.PickKind.ToString()));
            AddUpdateBinding(new GetterValueBinding<bool>(Group, "hasHandle",
                () => _editor.Session.Selection.HasHandle));
            AddBinding(new TriggerBinding<string>(Group, "selectPickKind", SelectPickKind));
            AddUpdateBinding(new GetterValueBinding<string>(Group, "gizmoMode",
                () => _editor.Session.GizmoMode.ToString()));
            AddBinding(new TriggerBinding<string>(Group, "selectGizmoMode", SelectGizmoMode));
            AddBinding(new TriggerBinding(Group, "resetHandle", () => _editor.Session.ResetHandle()));
            AddBinding(new TriggerBinding(Group, "resetBuilding", () => _editor.Session.Reset()));
            AddUpdateBinding(new GetterValueBinding<bool>(Group, "canUndo", () => _editor.Session.CanUndo));
            AddUpdateBinding(new GetterValueBinding<bool>(Group, "canRedo", () => _editor.Session.CanRedo));
            AddBinding(new TriggerBinding(Group, "undo", () => _editor.Session.Undo()));
            AddBinding(new TriggerBinding(Group, "redo", () => _editor.Session.Redo()));
            AddUpdateBinding(new GetterValueBinding<string>(Group, "editMode",
                () => _editor.Session.EditMode.ToString()));
            AddBinding(new TriggerBinding<string>(Group, "selectEditMode", SelectEditMode));
            AddUpdateBinding(new GetterValueBinding<bool>(Group, "isSplit",
                () => _editor.Session.TryGetCage(out var cage) && cage.IsSplit));
            AddBinding(new TriggerBinding(Group, "linkBuilding", () => _editor.Session.LinkBuildingToLot()));
            AddBinding(new TriggerBinding(Group, "linkLot", () => _editor.Session.LinkLotToBuilding()));
            AddUpdateBinding(new GetterValueBinding<string>(Group, "blendMode",
                () => _editor.Session.TryGetCage(out var cage) ? cage.BlendMode.ToString() : nameof(BlendMode.None)));
            AddBinding(new TriggerBinding<string>(Group, "selectBlendMode", SelectBlendMode));
            AddUpdateBinding(new GetterValueBinding<string>(Group, "problem", GetProblem));
            AddUpdateBinding(new GetterValueBinding<bool>(Group, "offGround",
                () => _editor.Session.TryGetCage(out var cage) && cage.IsOffGround));
            AddUpdateBinding(new GetterValueBinding<bool>(Group, "terrainLift",
                () => _editor.Session.TryGetCage(out var cage) && cage.TerrainLift));
            AddUpdateBinding(new GetterValueBinding<bool>(Group, "canLiftTerrain",
                () => _editor.Session.EditMode != CageTarget.Building &&
                      _editor.Session.TryGetCage(out var cage) && cage.LotDeformed));
            AddUpdateBinding(new GetterValueBinding<bool>(Group, "canSelectGroundFitMode",
                () => _editor.Session.EditMode != CageTarget.Building));
            AddBinding(new TriggerBinding(Group, "toggleTerrainLift", () => _editor.Session.ToggleTerrainLift()));
            AddUpdateBinding(new GetterValueBinding<string>(Group, "meshMethod",
                () => _editor.Session.TryGetCage(out var cage) ? cage.Method.ToString() : nameof(MeshMethod.Auto)));
            AddUpdateBinding(new GetterValueBinding<bool>(Group, "canChooseMesh",
                () => _editor.Session.TryGetCage(out var cage) && cage.BuildingDeformed));
            AddUpdateBinding(new GetterValueBinding<string>(Group, "autoBones", GetAutoBones));
            AddUpdateBinding(new GetterValueBinding<string>(Group, "meshRendering",
                () => _editor.Session.TryGetCage(out var cage) ? cage.Rendering.ToString() : nameof(MeshRendering.Plain)));
            AddUpdateBinding(new GetterValueBinding<string>(Group, "meshChoice",
                () => _editor.Session.TryGetCage(out var cage) ? cage.Choice.ToString() : nameof(MeshChoice.None)));
            AddBinding(new TriggerBinding<string>(Group, "selectMeshMethod", SelectMeshMethod));
            AddBinding(new TriggerBinding(Group, "fitToGround", () => _editor.Session.FitToGround()));
            AddUpdateBinding(new GetterValueBinding<string>(Group, "groundFitMode",
                () => _editor.Session.GroundFitMode.ToString()));
            AddBinding(new TriggerBinding<string>(Group, "selectGroundFitMode", SelectGroundFitMode));
            AddUpdateBinding(new GetterValueBinding<string>(Group, "alignMode",
                () => _editor.Session.AlignMode.ToString()));
            AddBinding(new TriggerBinding<string>(Group, "selectAlignMode", SelectAlignMode));
            AddBinding(new TriggerBinding<string>(Group, "alignToNeighbour", side =>
            {
                if (TryParseSide(side, out var parsed))
                    _editor.Session.AlignToNeighbour(parsed);
            }));
            AddBinding(new TriggerBinding<string>(Group, "alignGroundToNeighbour", side =>
            {
                if (TryParseSide(side, out var parsed))
                    _editor.Session.AlignGroundToNeighbour(parsed);
            }));
        }

        /// <summary>Hooks up the options read by the UI module (button position).</summary>
        internal void Bind(UnsquareSettings settings) => _settings = settings;

        // What Auto does with bones under the current options: Off, Shared (only shared rigs) or Always.
        private string GetAutoBones() =>
            _settings == null ? "Shared"
            : !_settings.BendWithBones ? "Off"
            : _settings.BonesOnlyWhenShared ? "Shared"
            : "Always";

        // The latest failure for a few seconds (as long as a drag keeps pushing into it), else a failed or refused bake.
        private string GetProblem()
        {
            var session = _editor.Session;
            float now = UnityEngine.Time.realtimeSinceStartup;
            if (session.ProblemCount != _shownProblemCount || (session.ActiveDrag != null && session.Problem != null))
            {
                _shownProblemCount = session.ProblemCount;
                _problemShownAt = now;
            }
            if (session.Problem is { } problem && now - _problemShownAt < ProblemSeconds)
                return problem.ToString();
            if (!session.TryGetCage(out var cage))
                return string.Empty;
            return cage.Status switch
            {
                DeformStatus.Failed => "BakeFailed",
                DeformStatus.BonesRefused => "BonesRefused",
                _ => string.Empty,
            };
        }

        private void SelectEditMode(string mode)
        {
            if (Enum.TryParse(mode, out CageTarget parsed) && Enum.IsDefined(typeof(CageTarget), parsed))
                _editor.Session.SetEditMode(parsed);
            else
                Mod.Log.Warn($"[UI] Unknown edit mode '{mode}'.");
        }

        private void SelectBlendMode(string mode)
        {
            if (Enum.TryParse(mode, out BlendMode parsed) && Enum.IsDefined(typeof(BlendMode), parsed))
                _editor.Session.SetBlendMode(parsed);
            else
                Mod.Log.Warn($"[UI] Unknown blend mode '{mode}'.");
        }

        private void SelectMeshMethod(string method)
        {
            if (Enum.TryParse(method, out MeshMethod parsed) && Enum.IsDefined(typeof(MeshMethod), parsed))
                _editor.Session.SelectMeshMethod(parsed);
            else
                Mod.Log.Warn($"[UI] Unknown mesh method '{method}'.");
        }

        private void SelectGroundFitMode(string mode)
        {
            if (Enum.TryParse(mode, out GroundFitMode parsed) && Enum.IsDefined(typeof(GroundFitMode), parsed))
                _editor.Session.SetGroundFitMode(parsed);
            else
                Mod.Log.Warn($"[UI] Unknown ground fit mode '{mode}'.");
        }

        private void SelectGizmoMode(string mode)
        {
            if (Enum.TryParse(mode, out GizmoMode parsed) && Enum.IsDefined(typeof(GizmoMode), parsed))
                _editor.Session.SetGizmoMode(parsed);
            else
                Mod.Log.Warn($"[UI] Unknown gizmo mode '{mode}'.");
        }

        private void SelectAlignMode(string mode)
        {
            if (Enum.TryParse(mode, out AlignMode parsed) && Enum.IsDefined(typeof(AlignMode), parsed))
                _editor.Session.SetAlignMode(parsed);
            else
                Mod.Log.Warn($"[UI] Unknown align mode '{mode}'.");
        }

        private static bool TryParseSide(string side, out AlignSide parsed)
        {
            if (Enum.TryParse(side, out parsed) && Enum.IsDefined(typeof(AlignSide), parsed))
                return true;
            Mod.Log.Warn($"[UI] Unknown align side '{side}'.");
            return false;
        }

        private void SelectPickKind(string kind)
        {
            if (Enum.TryParse(kind, out CageHandleKind parsed) && Enum.IsDefined(typeof(CageHandleKind), parsed))
                _editor.Session.SelectKind(parsed);
            else
                Mod.Log.Warn($"[UI] Unknown pick kind '{kind}'.");
        }

        // Over the roof and above the cage's highest point on screen; hidden without a target or behind the camera.
        private ToolWindowAnchor GetToolWindowAnchor()
        {
            var session = _editor.Session;
            if (!_tool.IsActive || !session.TryGetCage(out var cage))
                return ToolWindowAnchor.Hidden;
            try
            {
                if (!BuildingSpace.TryGetTransform(EntityManager, session.Target, out var transform) ||
                    !CameraView.TryCapture(out var view))
                    return ToolWindowAnchor.Hidden;
                float3 world = BuildingSpace.PointToWorld(transform, CageAnchor.Top(cage.Box, cage.TargetOffsets));
                float3 viewport = view.Camera.WorldToViewportPoint(world);
                for (int corner = 0; corner < _cornerViewports.Length; corner++)
                {
                    float3 local = DeformedCage.CornerPosition(cage.Box, cage.TargetOffsets, corner);
                    _cornerViewports[corner] =
                        view.Camera.WorldToViewportPoint(BuildingSpace.PointToWorld(transform, local));
                }
                return ToolWindowPlacement.TryPlaceAbove(viewport, _cornerViewports, ScreenMargin, out var position)
                    ? new ToolWindowAnchor(position.x, position.y)
                    : ToolWindowAnchor.Hidden;
            }
            catch (Exception e)
            {
                if (!_loggedAnchorFailure)
                    Mod.Log.Error(e, "Placing the Unsquare tool window failed");
                _loggedAnchorFailure = true;
                return ToolWindowAnchor.Hidden;
            }
        }
    }
}
