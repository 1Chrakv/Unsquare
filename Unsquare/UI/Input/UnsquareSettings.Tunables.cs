using System;
using System.Reflection;
using Game;
using Game.SceneFlow;
using Game.Settings;
using Game.UI;
using Unity.Mathematics;
using Unsquare.Core.Cage;
using Unsquare.Core.Deformation;
using Unsquare.Core.Editing;
using Unsquare.Core.Options;
using Unsquare.UI.Editing;
using Unsquare.UI.Overlay;

namespace Unsquare.UI.Input
{
    // Settings tab: tunables of editing, cage limits, attachments, lot sync, overlay and the geometry cache.
    // Defaults come from the option types; values are clamped to the slider ranges when mapped.
    public sealed partial class UnsquareSettings
    {
        public const string SettingsTab = "Settings";
        public const string InterfaceGroup = "Interface";
        public const string EditingGroup = "Editing";
        public const string LimitsGroup = "Limits";
        public const string AttachmentsGroup = "Attachments";
        public const string LotSyncGroup = "LotSync";
        public const string OverlayGroup = "Overlay";
        public const string PerformanceGroup = "Performance";
        public const string ResetGroup = "Reset";
        public const string FlexItGroup = "FlexIt";
        public const string OldSavesGroup = "OldSaves";

        private Func<string> _importFlexIt;
        private string _importFlexItStatus = "";
        private Func<string> _retireLegacy;
        private Func<string> _restoreLegacy;
        private string _legacySavesStatus = "";

        /// <summary>The last edit mode, so it survives a restart; set from the tool window, not shown here.</summary>
        [SettingsUIHidden]
        public CageTarget EditMode { get; set; }

        [SettingsUISection(SettingsTab, InterfaceGroup)]
        public ButtonPosition ButtonPosition { get; set; }

        [SettingsUISection(SettingsTab, EditingGroup)]
        [SettingsUISlider(min = 0.1f, max = 10f, step = 0.1f, unit = Unit.kFloatSingleFraction)]
        public float SmallStep { get; set; }

        [SettingsUISection(SettingsTab, EditingGroup)]
        [SettingsUISlider(min = 0.1f, max = 10f, step = 0.1f, unit = Unit.kFloatSingleFraction)]
        public float MediumStep { get; set; }

        [SettingsUISection(SettingsTab, EditingGroup)]
        [SettingsUISlider(min = 0.1f, max = 10f, step = 0.1f, unit = Unit.kFloatSingleFraction)]
        public float LargeStep { get; set; }

        [SettingsUISection(SettingsTab, EditingGroup)]
        [SettingsUISlider(min = 4f, max = 40f, step = 1f, unit = Unit.kInteger)]
        public float PickRadius { get; set; }

        [SettingsUISection(SettingsTab, EditingGroup)]
        [SettingsUISlider(min = 1f, max = 20f, step = 1f, unit = Unit.kInteger)]
        public float DragThreshold { get; set; }

        [SettingsUISection(SettingsTab, EditingGroup)]
        [SettingsUISlider(min = 0f, max = 50f, step = 1f, unit = Unit.kPercentage)]
        public float FarClickMargin { get; set; }

        [SettingsUISection(SettingsTab, EditingGroup)]
        [SettingsUISlider(min = 10f, max = 500f, step = 10f, unit = Unit.kInteger)]
        public int UndoSteps { get; set; }

        [SettingsUISection(SettingsTab, EditingGroup)]
        [SettingsUISlider(min = 2f, max = 400f, step = 2f, unit = Unit.kInteger)]
        public float AlignReach { get; set; }

        [SettingsUISection(SettingsTab, EditingGroup)]
        [SettingsUISlider(min = 5f, max = 85f, step = 5f, unit = Unit.kAngle)]
        public float AlignMaxAngle { get; set; }

        [SettingsUISection(SettingsTab, LimitsGroup)]
        [SettingsUISlider(min = 0.5f, max = 5f, step = 0.1f, unit = Unit.kFloatSingleFraction)]
        public float MaxOffsetFactor { get; set; }

        [SettingsUISection(SettingsTab, LimitsGroup)]
        [SettingsUISlider(min = 1f, max = 30f, step = 0.5f, unit = Unit.kFloatSingleFraction)]
        public float MinMovementRange { get; set; }

        [SettingsUISection(SettingsTab, LimitsGroup)]
        [SettingsUISlider(min = 1f, max = 50f, step = 1f, unit = Unit.kPercentage)]
        public float MinLocalVolume { get; set; }

        [SettingsUISection(SettingsTab, AttachmentsGroup)]
        public bool DeformProps { get; set; }

        [SettingsUISection(SettingsTab, AttachmentsGroup)]
        public bool DeformAreas { get; set; }

        [SettingsUISection(SettingsTab, AttachmentsGroup)]
        public bool DeformLanes { get; set; }

        [SettingsUISection(SettingsTab, AttachmentsGroup)]
        public bool DeformNets { get; set; }

        [SettingsUISection(SettingsTab, AttachmentsGroup)]
        public PlacementMode AttachedProps { get; set; }

        [SettingsUISection(SettingsTab, AttachmentsGroup)]
        [SettingsUISlider(min = 0f, max = 20f, step = 0.5f, unit = Unit.kFloatSingleFraction)]
        public float FacadeReach { get; set; }

        [SettingsUISection(SettingsTab, AttachmentsGroup)]
        public bool LotPropsFollowGround { get; set; }

        [SettingsUISection(SettingsTab, AttachmentsGroup)]
        public bool AlignLinearProps { get; set; }

        [SettingsUISection(SettingsTab, LotSyncGroup)]
        [SettingsUISlider(min = 0.25f, max = 5f, step = 0.25f, unit = Unit.kFloatTwoFractions)]
        public float AreaMatchDistance { get; set; }

        [SettingsUISection(SettingsTab, LotSyncGroup)]
        public bool KeepOnLevelUp { get; set; }

        [SettingsUISection(SettingsTab, OverlayGroup)]
        [SettingsUISlider(min = 0.02f, max = 0.5f, step = 0.02f, unit = Unit.kFloatTwoFractions)]
        public float LineRadius { get; set; }

        [SettingsUISection(SettingsTab, OverlayGroup)]
        [SettingsUISlider(min = 0.2f, max = 3f, step = 0.1f, unit = Unit.kFloatSingleFraction)]
        public float HandleSize { get; set; }

        [SettingsUISection(SettingsTab, OverlayGroup)]
        [SettingsUISlider(min = 0.2f, max = 5f, step = 0.1f, unit = Unit.kFloatSingleFraction)]
        public float SelectedHandleSize { get; set; }

        [SettingsUISection(SettingsTab, OverlayGroup)]
        [SettingsUISlider(min = 0f, max = 10f, step = 0.5f, unit = Unit.kFloatSingleFraction)]
        public float AxisLength { get; set; }

        [SettingsUISection(SettingsTab, OverlayGroup)]
        [SettingsUISlider(min = 2f, max = 30f, step = 1f, unit = Unit.kPercentage)]
        public float GizmoSize { get; set; }

        [SettingsUISection(SettingsTab, PerformanceGroup)]
        [SettingsUISlider(min = 0.1f, max = 2f, step = 0.1f, unit = Unit.kFloatSingleFraction)]
        public float RebakeDelay { get; set; }

        [SettingsUISection(SettingsTab, PerformanceGroup)]
        [SettingsUISlider(min = 0f, max = 5f, step = 0.1f, unit = Unit.kFloatSingleFraction)]
        public float CoarseLodTwist { get; set; }

        [SettingsUISection(SettingsTab, PerformanceGroup)]
        [SettingsUISlider(min = 0.5f, max = 20f, step = 0.5f, unit = Unit.kFloatSingleFraction)]
        public float GeometryCacheGigabytes { get; set; }

        [SettingsUISection(SettingsTab, PerformanceGroup)]
        public bool BendWithBones { get; set; }

        [SettingsUISection(SettingsTab, PerformanceGroup)]
        [SettingsUISlider(min = 0.01f, max = 1f, step = 0.01f, unit = Unit.kFloatTwoFractions)]
        public float BoneTolerance { get; set; }

        [SettingsUISection(SettingsTab, PerformanceGroup)]
        public bool BonesOnlyWhenShared { get; set; }

        /// <summary>Hides the popups that ask to convert old saves; the one offering to restore archived shapes stays.</summary>
        [SettingsUISection(SettingsTab, OldSavesGroup)]
        public bool HideLegacySavesPrompt { get; set; }

        [SettingsUISection(SettingsTab, OldSavesGroup)]
        [SettingsUIButton]
        [SettingsUIConfirmation]
        public bool RetireLegacyManifest
        {
            set
            {
                if (_retireLegacy != null)
                    _legacySavesStatus = _retireLegacy();
            }
        }

        [SettingsUISection(SettingsTab, OldSavesGroup)]
        [SettingsUIButton]
        [SettingsUIConfirmation]
        public bool RestoreLegacyShapes
        {
            set
            {
                if (_restoreLegacy != null)
                    _legacySavesStatus = _restoreLegacy();
            }
        }

        [SettingsUISection(SettingsTab, OldSavesGroup)]
        public string LegacySavesStatus => _legacySavesStatus;

        [SettingsUISection(SettingsTab, ResetGroup)]
        [SettingsUIButton]
        [SettingsUIConfirmation]
        public bool ResetSettings
        {
            set
            {
                SetSettingsDefaults();
                ApplyAndSave();
            }
        }

        [SettingsUISection(SettingsTab, FlexItGroup)]
        [SettingsUIButton]
        [SettingsUIConfirmation]
        [SettingsUIDisableByCondition(typeof(UnsquareSettings), nameof(IsNoCityLoaded))]
        public bool ImportFlexIt
        {
            set
            {
                if (_importFlexIt != null)
                    _importFlexItStatus = _importFlexIt();
            }
        }

        [SettingsUISection(SettingsTab, FlexItGroup)]
        public string ImportFlexItStatus => _importFlexItStatus;

        public bool IsNoCityLoaded()
        {
            var manager = GameManager.instance;
            return manager == null || (manager.gameMode & GameMode.Game) == 0;
        }

        /// <summary>Hooks up the FlexIt import button; the action returns the status line shown below it.</summary>
        internal void BindFlexItImport(Func<string> import) => _importFlexIt = import;

        /// <summary>Hooks up the old-saves buttons; each action returns the status line shown below them.</summary>
        internal void BindLegacySaves(Func<string> retire, Func<string> restore)
        {
            _retireLegacy = retire;
            _restoreLegacy = restore;
        }

        public PipelineOptions ToPipelineOptions()
        {
            var limits = new CageLimits(Clamped(MaxOffsetFactor, nameof(MaxOffsetFactor)),
                Clamped(MinMovementRange, nameof(MinMovementRange)),
                Clamped(MinLocalVolume, nameof(MinLocalVolume)) / 100f);
            var attachments = new AttachmentOptions(DeformProps, DeformAreas, DeformLanes, DeformNets,
                Defined(AttachedProps, AttachmentOptions.Default.AttachedPropMode),
                Clamped(FacadeReach, nameof(FacadeReach)), LotPropsFollowGround,
                AlignLinearProps);
            return new PipelineOptions(limits, attachments, Clamped(RebakeDelay, nameof(RebakeDelay)),
                Clamped(GeometryCacheGigabytes, nameof(GeometryCacheGigabytes)),
                Clamped(AreaMatchDistance, nameof(AreaMatchDistance)),
                Clamped(CoarseLodTwist, nameof(CoarseLodTwist)), KeepOnLevelUp,
                PipelineOptions.Default.SourceMeshBudgetVertices, BendWithBones,
                Clamped(BoneTolerance, nameof(BoneTolerance)), BonesOnlyWhenShared);
        }

        public CageEditOptions ToEditOptions() => new(Clamped(SmallStep, nameof(SmallStep)),
            Clamped(MediumStep, nameof(MediumStep)), Clamped(LargeStep, nameof(LargeStep)),
            Clamped(PickRadius, nameof(PickRadius)), Clamped(DragThreshold, nameof(DragThreshold)),
            Clamped(FarClickMargin, nameof(FarClickMargin)) / 100f,
            (int)Clamped(UndoSteps, nameof(UndoSteps)),
            new NeighbourAlignOptions(Clamped(AlignReach, nameof(AlignReach)),
                Clamped(AlignMaxAngle, nameof(AlignMaxAngle))));

        public CageTarget ToEditMode() => Defined(EditMode, CageTarget.Both);

        public ButtonPosition ToButtonPosition() => Defined(ButtonPosition, ButtonPosition.Bottom);

        public CageOverlayStyle ToOverlayStyle() => new(Clamped(LineRadius, nameof(LineRadius)),
            Clamped(HandleSize, nameof(HandleSize)), Clamped(SelectedHandleSize, nameof(SelectedHandleSize)),
            Clamped(AxisLength, nameof(AxisLength)), Clamped(GizmoSize, nameof(GizmoSize)) / 100f);

        private void SetSettingsDefaults()
        {
            var edit = CageEditOptions.Default;
            EditMode = CageTarget.Both;
            HideLegacySavesPrompt = false;
            ButtonPosition = ButtonPosition.Bottom;
            SmallStep = edit.SmallStep;
            MediumStep = edit.MediumStep;
            LargeStep = edit.LargeStep;
            PickRadius = edit.PickRadiusPixels;
            DragThreshold = edit.DragThresholdPixels;
            FarClickMargin = edit.FarClickMarginFraction * 100f;
            UndoSteps = edit.HistoryDepth;
            AlignReach = edit.Align.SearchMeters;
            AlignMaxAngle = edit.Align.MaxAngleDegrees;

            var pipeline = PipelineOptions.Default;
            MaxOffsetFactor = pipeline.Limits.MaxOffsetFactor;
            MinMovementRange = pipeline.Limits.MinOffsetLimitMeters;
            MinLocalVolume = pipeline.Limits.MinVolumeRatio * 100f;
            DeformProps = pipeline.Attachments.DeformProps;
            DeformAreas = pipeline.Attachments.DeformAreas;
            DeformLanes = pipeline.Attachments.DeformLanes;
            DeformNets = pipeline.Attachments.DeformNets;
            AttachedProps = pipeline.Attachments.AttachedPropMode;
            FacadeReach = pipeline.Attachments.FacadeReachMeters;
            LotPropsFollowGround = pipeline.Attachments.LotPropsFollowGround;
            AlignLinearProps = pipeline.Attachments.AlignLinearProps;
            AreaMatchDistance = pipeline.AreaMatchMeters;
            KeepOnLevelUp = pipeline.KeepOnLevelUp;
            RebakeDelay = (float)pipeline.RebakeDelaySeconds;
            CoarseLodTwist = pipeline.CoarseLodTwistMeters;
            GeometryCacheGigabytes = pipeline.GeometryCacheGigabytes;
            BendWithBones = pipeline.BendWithBones;
            BoneTolerance = pipeline.BoneToleranceMeters;
            BonesOnlyWhenShared = pipeline.BonesOnlyWhenShared;

            var style = CageOverlayStyle.Default;
            LineRadius = style.LineRadius;
            HandleSize = style.HandleDiameter;
            SelectedHandleSize = style.SelectedHandleDiameter;
            AxisLength = style.AxisLength;
            GizmoSize = style.GizmoScreenSize * 100f;
        }

        // Hand-edited settings files may hold anything; the slider attribute is the single source of the range.
        private static float Clamped(float value, string property)
        {
            var slider = typeof(UnsquareSettings).GetProperty(property)?.GetCustomAttribute<SettingsUISliderAttribute>();
            if (slider == null)
                throw new ArgumentException($"{property} has no slider.", nameof(property));
            return float.IsNaN(value) ? slider.min : math.clamp(value, slider.min, slider.max);
        }

        private static T Defined<T>(T value, T fallback) where T : Enum =>
            Enum.IsDefined(typeof(T), value) ? value : fallback;
    }
}
