param(
    [Parameter(Mandatory = $true)]
    [string] $OutputRoot,
    [switch] $SkipBuild,
    # Runs one class shard. Test-BrowserShardCoverage.ps1 proves the shards together.
    [ValidateRange(1, 16)]
    [int] $ShardIndex = 1,
    [ValidateRange(1, 16)]
    [int] $ShardCount = 1,
    # Runs only the opt-in browser timing budgets (Category=Performance) instead of the contracts.
    [switch] $Performance
)

$ErrorActionPreference = 'Stop'
if ($Performance -and $ShardCount -gt 1) { throw 'Performance runs select a single browser timing check; run them unsharded.' }
if (-not [IO.Path]::IsPathRooted($OutputRoot)) { throw 'OutputRoot must be an explicit absolute task-owned path.' }
$repository = Split-Path -Parent $PSScriptRoot
$output = [IO.Path]::GetFullPath($OutputRoot)
$gallery = Join-Path $output 'gallery'
$captures = Join-Path $output 'captures'
$results = Join-Path $output 'results'
New-Item -ItemType Directory -Path $output, $captures, $results -Force | Out-Null
node --test (Join-Path $PSScriptRoot 'Serve-BrowserGallery.test.cjs')
if ($LASTEXITCODE) { throw 'Browser gallery server contracts failed.' }
$project = Join-Path $repository 'ChartForgeX.Tests/ChartForgeX.Tests.csproj'
if (-not $SkipBuild) {
    dotnet build $project -c Release
    if ($LASTEXITCODE) { throw 'Browser test project build failed.' }
}
dotnet run --project (Join-Path $repository 'ChartForgeX.Examples/ChartForgeX.Examples.csproj') -c Release --no-build -- --v2-only --output $gallery
if ($LASTEXITCODE) { throw 'Fresh browser gallery generation failed.' }
if (-not (Test-Path -LiteralPath (Join-Path $gallery 'manifest.json'))) { throw 'The generated gallery has no manifest.' }

. (Join-Path $PSScriptRoot 'Invoke-BrowserTestHost.ps1')
. (Join-Path $PSScriptRoot 'Select-BrowserTestShard.ps1')
$filter = if ($Performance) { 'Category=Browser&Category=Performance' } else { 'Category=Browser&Category!=Performance' }
$selection = $null
if ($ShardCount -gt 1) {
    $selection = Select-BrowserTestShard -Project $project -Configuration Release -Filter $filter -ShardIndex $ShardIndex -ShardCount $ShardCount -Suite chromium-required -ResultsDirectory $results
    if (-not $selection.Filter) { throw "Browser shard $ShardIndex/$ShardCount owns no test classes." }
    $filter = $selection.Filter
}
$variables = @('HFX_TEST_ENABLE_PLAYWRIGHT', 'CFX_TEST_REQUIRE_BROWSER', 'CFX_TEST_BROWSER', 'CFX_V2_GALLERY_URL', 'CFX_V2_CAPTURE_ROOT', 'CFX_BROWSER_CAPTURE_DIRECTORY', 'NODE_USE_SYSTEM_CA')
$saved = @{}
foreach ($name in $variables) { $saved[$name] = [Environment]::GetEnvironmentVariable($name) }
try {
    Invoke-BrowserTestHost -Root $gallery -OutputRoot $output -Action {
        param($galleryUri)
    $env:HFX_TEST_ENABLE_PLAYWRIGHT = '1'
    $env:CFX_TEST_REQUIRE_BROWSER = '1'
    $env:CFX_TEST_BROWSER = 'chromium'
    $env:CFX_V2_GALLERY_URL = $galleryUri.AbsoluteUri
    $env:CFX_V2_CAPTURE_ROOT = $captures
    $env:CFX_BROWSER_CAPTURE_DIRECTORY = $captures
    # With keychain or store certificates enabled, Node waits for all of them to be evaluated whenever a browser driver exits.
    $env:NODE_USE_SYSTEM_CA = '0'
    Invoke-WebRequest -Uri $env:CFX_V2_GALLERY_URL -TimeoutSec 10 | Out-Null
    # HtmlTinkerX installs and opens Chromium through the shared test session when it is first needed.
    dotnet test $project -c Release --no-build --no-restore --filter $filter `
        --settings (Join-Path $PSScriptRoot 'browser.runsettings') --logger 'trx;LogFileName=browser.trx' --results-directory $results
    if ($LASTEXITCODE) { throw 'Required browser contracts failed. See the retained TRX, captures and console evidence.' }
    [xml] $report = Get-Content -LiteralPath (Join-Path $results 'browser.trx') -Raw
    $counters = $report.TestRun.ResultSummary.Counters
    if ([int]$counters.total -eq 0 -or [int]$counters.notExecuted -ne 0 -or [int]$counters.executed -ne [int]$counters.total) {
        throw 'Required browser proof must discover and execute tests without skips.'
    }
    if ($selection) { Assert-BrowserShardExecution -Selection $selection -Report $report }
    # The timing budgets are a separate opt-in selection; the contract inventory and evidence belong to the normal run.
    if (-not $Performance) {
    $requiredContracts = @(
        'SvgRasterTurbulenceAffineBrowserTests.NativeAffineSheetKeepsActualSourceCoverageAndCompleteDownloadAtBothWidths',
        'StaticExportNativeFontBrowserTests.ActualNativeNumericFallbackSuffixesRemainVisibleAndExportAcceptedValuesThroughTheExistingLifetime',
        'ManagedNativeConnectionBrowserTests.LatestWindowCausalKeepsOneIgnoredAbortProducerAndTheLatestAcceptedNativeSource',
        'ManagedNativeConnectionBrowserTests.NativeProducerAdmissionKeepsLatestTypedFactsBusyInputsResetSelectionAndFinalDownloads',
        'ManagedNativeConnectionBrowserTests.RepeatedNumericAndTypedProducerBurstsKeepOneConfiguredFlightAcrossThreeOwnedLifetimes',
        'ManagedProgressMotionBrowserTests.AllCapturedFramesUsePreparedSectionValidationBeforeAnyNativeAcceptance',
        'NativeTransitionBrowserTests.ActualRetainedNativePointAndGroupLegendUsesTypedAbsoluteIntentAndExistingReset',
        'NativeTransitionBrowserTests.CapturedInitialFlashAndMultiSeriesValuePlaybackRetainAcceptedFactsAndUseExistingExportReducedAndDisposalLifetime',
        'NativeTransitionBrowserTests.RealGeneratedNativeFilterAndMaskResourcesUseTheExistingInitialLifetimeAndExactEndpointExport',
        'NativeTransitionBrowserTests.RealGeneratedPngResourcesRejectMalformedCandidatesBeforeInitialPresentationOrAcceptance',
        'NativeTransitionBrowserTests.RealNativeLegendUsesOnePlotCaptionCompositeAndExistingAxisResetChannel',
        'NativeTransitionBrowserTests.RealNativeLineAndBarValuesUseOneAcceptedSceneLifetimeAndCapturedMidpoint',
        'NativeTransitionBrowserTests.ActualNativeHierarchyMembershipAndRootShareTheExistingTransportAndAbsoluteReset',
        'NativeTransitionBrowserTests.RealNativeTreemapEllipsisKeepsCapturedCaptionInkExportAndLifetime',
        'NativeTransitionBrowserTests.RealNativeHierarchyValueFramesKeepAcceptedIdentityExportAndInitialLifetime',
        'NativeTransitionBrowserTests.RealNativeRadialFramesKeepAcceptedExportAndInitialPresentationLifetime',
        'NativeTransitionBrowserTests.ActualJointValuesAndPreserveVisibilityUseOneManagedAcceptanceAndNativeGeometryOpacityLifetime',
        'NativeTransitionBrowserTests.ActualEnabledLabelsShareTheNativeJointSeriesCompositeAndAcceptedLifetime',
        'NativeTransitionBrowserTests.ActualJointStackFramesKeepNativeFullSourceTotalsGlobalAcrossTheSingleAcceptedLifetime',
        'NativeTransitionBrowserTests.ActualRetainedRootAppearanceJointFramesKeepOneNativeEffectOrderAndAcceptedExport',
        'NativeTransitionBrowserTests.ActualNativeScatterValueFramesKeepAuthoredMarkersAcceptedExportsAndExistingInitialLifetime',
        'NativeTransitionBrowserTests.ActualTypedBubbleComponentsKeepNativeSizeInkAcceptedExportAndOneExistingPresentationLifetime',
        'NativeTransitionBrowserTests.ActualTypedBubbleMalformedCandidateRejectsBeforeRevisionAcceptedSourceOrEvents',
        'NativeTransitionBrowserTests.ActualTypedRangeComponentsKeepNativeBoundaryInkAcceptedExportAndOneExistingPresentationLifetime',
        'NativeTransitionBrowserTests.ActualTypedRangeMalformedTupleRejectsBeforeRevisionAcceptedSourceOrEvents',
        'NativeTransitionBrowserTests.ActualRangeFlashUsesCapturedEnvelopeAndTupleInkWithAcceptedValuesExportsAndExistingLifetime',
        'NativeTransitionBrowserTests.ActualRangeFlashMalformedFactsStillRejectBeforeAcceptedSourceRevisionAndEvents',
        'NativeTransitionBrowserTests.ActualNativeErrorMembersKeepWhiskerInkAcceptedRawValuesExportsAndExistingLifetime',
        'NativeTransitionBrowserTests.ActualNativeErrorMalformedIntervalRejectsBeforeAcceptedSourceRevisionAndEvents',
        'NativeTransitionBrowserTests.ActualFinancialTupleFramesKeepNativeInkAcceptedPricesExportsAndExistingLifetime',
        'NativeTransitionBrowserTests.ActualFinancialMalformedTupleRejectsBeforeAcceptedSourceRevisionAndEvents',
        'NativeTransitionBrowserTests.ActualFixedTimeComponentsRetainNativeTimeAxesMidpointInkAcceptedValuesAndExports',
        'NativeTransitionBrowserTests.ActualTemporalComponentCandidateCannotForgeFixedNativeXOrInstantFacts',
        'NativeTransitionBrowserTests.ActualRawComponentClipEntryKeepsNativeInkCatalogRegionsAcceptedSourceAndExports',
        'NativeTransitionBrowserTests.ActualClippedLogComponentsKeepIntrinsicPolicyAndRejectForgedZeroBeforeAcceptance',
        'NativeTransitionBrowserTests.ActualCompleteCartesianValueFramesKeepNativeAreaStacksLabelsAndExistingLifetime',
        'NativeTransitionBrowserTests.ActualOwnedFlashPaintKeepsAcceptedValuesAndUsesTheExistingExportReducedDisposalLifetime',
        'NativeTransitionBrowserTests.RealRawNativeValuesKeepZeroOtherIdentityAndAcceptedExportsThroughTheExistingLifetime',
        'NativeTransitionBrowserTests.RealSourceReflowChangesRawValuesAndOtherMembershipOnTheExistingManagedLegendChannel',
        'NativeTransitionBrowserTests.RealNativeRadialBandsKeepScopedValuesAcceptedExportAndInitialLifetime',
        'NativeTransitionBrowserTests.RealNativeBandOtherLegendRetainsItsOwnContributorsAndUsesTheExistingAbsoluteReset',
        'NativeTransitionBrowserTests.RealNativeReflowDisplaysCapturedSourceThenDestinationWithoutChangingAcceptedExport',
        'NativeTransitionBrowserTests.RealRadialOtherLegendUsesItsCapturedAbsoluteMembershipAndExistingReset',
        'NativeTransitionBrowserTests.WholeVisualNativeInitialFadeKeepsAcceptedDataRevisionHistoryExportAndOneExistingLifetime',
        'StaticExportNativeFontBrowserTests.ActualNativeNumberCulturesAndCompositeCaseKeepCapturedGlyphExportsAndOneSceneLifetime',
        'StaticExportNativeFontBrowserTests.CapturedFallbackMotionKeepsNativeGlyphExportsAndAcceptedInitialLifetime',
        'TopologyHierarchyNativeBrowserTests.ActualNativeHierarchyResetWaitsForIgnoredAbortWithoutInventingViewportAxes',
        'MermaidUseCaseSourceDepthBrowserTests.WholeUseCaseSourceShowsActualStereotypesNoteAndNamedAssociationPaint',
        'MermaidUseCaseAdvancedActorBrowserTests.WholeFiniteActorFamilyShowsVisibleContoursStereotypesRoutesAndDetachedStaticExports',
        'MermaidCynefinNativeDepthBrowserTests.CynefinAndOrdinaryBoundaryUseStaticNativePathsAtEachHostSize',
        'MermaidCynefinNativeDepthBrowserTests.SavedCynefinInkAndAuthoredFontPaintUseTheSameNativeSceneAtEachHostSize',
        'MermaidUseCaseJsonTableBrowserTests.RealLinkedTableHasVisibleScalarCellsInsideItsNativeNodeAndRetainedNote',
        'MermaidQuadrantSourceDepthBrowserTests.SharedSourceStylesAndIndependentCaptionsReachNativeSvgAndPng',
        'TopologyHierarchyNativeBrowserTests.RejectedOrganizationReplyRestoresOwnedControlButAcceptedReplyDoesNotStealNewOutsideFocus',
        'LocalizedHeatmapTooltipBrowserTests.ShippedRuntimeReadsTheAuthoredLevelCaptionAndCapturedValue',
        'PictorialArtworkBrowserTests.CapturedArtworkAndPartialDirectionSurviveNativeReplacementSelectionAndExports',
        'PictorialImagePaintBrowserTests.CapturedImagePaintOwnsRealKeyboardSelectionRectangularCuesAndCurrentReplacement',
        'PictorialImagePaintBrowserTests.TransparentClippedOrHostHiddenImageDoesNotBorrowVisibleCaptionAsDataPaint',
        'PictorialImagePaintBrowserTests.OrdinaryContourPictorialPaintRemainsAKeyboardSelectionControl',
        'GitGraphDepthBrowserTests.NativeGitDirectionsRetainAncestryAndScaledStaticSvgPngAtBothHostWidths',
        'MermaidSankeyPaintBrowserTests.SourceGradientAndOutlinedLabelsKeepExactNodeAndParallelFlowFactsInBothStaticConsumers',
        'MermaidArchitectureAlignmentTests.AuthoredRowsColumnsAndNestedBodiesRemainVisibleAndScrollableInBothConsumers',
        'TopologyPreparedSceneRestorationBrowserTests.ImportedSceneBoundsAndCompleteTitleStayVisibleThroughOrdinaryArtifactHtml',
        'NativeDropShadowBrowserTests.WholeNativeChartAndFiniteSourceShadowStayVisibleWithActualAlphaCoverage',
        'NativeMaskBlendBrowserTests.NativeMasksAdditiveCompositionAndStandardsSourceMasksStayVisible',
        'NativeStandardBlendBrowserTests.ExplicitNativeAndFiniteSourceModesKeepTheirInputsVisibleAndCompletePrograms',
        'SvgRasterColorPrimitiveBrowserTests.FiniteColorSourcesKeepTheirChannelsCoverageAndCompleteCoreDownloadVisible',
        'MixedScheduleBrowserTests.MixedReversalKeepsRealTypedTargetsReadoutsResponsiveSelectionAndDownloads',
        'TopologyHierarchyNativeBrowserTests.NativeOrganizationCollapseOrderDirectionBookmarksAndExportsUseRealSourceIdentity',
        'TopologyHierarchyNativeBrowserTests.WrongAlternateStaleAndDisconnectedRepliesCannotChangeOrganizationSourceViewOrBasis',
        'MermaidRepeatedSubgraphTests.MergedSubgraphsPaintOnlyCanonicalCaptionsAndActualParentShells',
        'MermaidNestedSwimlaneTests.NestedResponsibilityShellsAndCompleteCaptionsSurviveDirectAndFencedScrollableHosts',
        'MermaidFlowchartMembershipTests.LaterEdgeReferencesPaintUpdatedLabelsWhileKeepingTheOriginalNestedNativeParent',
        'MultiRingCalloutBrowserTests.InnerCalloutsAndExplosionKeepRingSelectionThroughResponsiveUpdateAndNativeExports',
        'MermaidArchitectureCaptionTests.OptionalCaptionsAndNativeBuiltinsStayVisibleAsAuthoredInDirectAndFencedHosts',
        'AlignedDifferenceBrowserTests.RealignedSourcesRetainBothProvenancesSelectionAndAcceptedNativeExports',
        'SlopeStagesBrowserTests.HorizontalStagesUseNativePhysicalWindowsAndKeepMiddleIdentityInCurrentExports',
        'StagePresentationBrowserTests.NativeStageComponentsKeepResponsiveSelectionSourceIdentityAndCurrentExports',
        'ProgressEditingBrowserTests.KeyboardAndPointerEditsUseTheRowDomainAndNativeIdentityThroughReorder',
        'ProgressEditingBrowserTests.EditingIsOptInAndWrongNativeRepliesDoNotCommit',
        'ManagedProgressMotionBrowserTests.CapturedNativeFramesKeepFinalFactsSelectionAndExportsWhileResetResizeAndDisposalReleasePresentation',
        'ManagedProgressMotionBrowserTests.ReducedMotionRejectAndStaleRepliesKeepTheCanonicalAcceptedBasisAndNeverLeaveFrameWork',
        'ManagedProgressMotionBrowserTests.TwoRowProducerPacingPreservesBothTypedFactsAndIgnoredAbortAdmitsOnlyOneUnsettledCallback',
        'NativeLayeredValueMotionBrowserTests.TypedLayerCurrentValueFramesPreserveNativeGeometrySelectionAndFinalExportsAcrossSupersession',
        'NativeLayeredValueMotionBrowserTests.DirectNativeRepliesRejectMissingStaleOrMalformedSourceObservationsBeforeBasisMutationAndCannotCommitAfterDisposal',
        'NativeCircleValueMotionBrowserTests.TypedCircleCurrentValueFramesKeepNativeStatusPaintSelectionAndFinalExportsAcrossSupersession',
        'NativeRemainingValueMotionBrowserTests.RingGaugeAndBulletNativeFramesPaintRealMidpointInkAndRetainAcceptedIdentityExportsAndLifetime',
        'NativeCircleValueMotionBrowserTests.RejectedCancelledStaleAndDisposedCirclePreparationsKeepTheAcceptedSourceAndReducedMotionCommitsWithoutFrames',
        'TopologyInterchangeRestorationBrowserTests.LoadedAndEditedEventDataKeepsSourceIdentityVisibleInScriptFreeNativeHtml',
        'HeatmapGroupedAxisBrowserTests.NativeMatrixParentsStayPassiveWhilePointerKeyboardSelectionAndReplacementKeepRealCellIdentity',
        'MermaidFlowchartCompoundTests.NestedCompoundCaptionsShareNativeAndBrowserEvidence',
        'MermaidSequenceLifecycleTests.LifetimeHeadersGroupRangesAndMessagesRemainVisibleInScrollableHosts',
        'MermaidCommonNotationFidelityTests.NativeNotationRemainsVisibleInCompactAndWideScrollableHosts',
        'InteractiveSunburstBranchHighlightBrowserTests.PendingPointerExitRestoresTheExistingKeyboardReadoutWithoutWaitingForPointerDelay',
        'V2GalleryBrowserMatrixTests.EveryFamilyKeepsReadableNativeSvgAndHealthyPairedPng',
        'GraphReadabilityBrowserTests.CompactFitUsesScreenSpaceAndResizePreservesTouchedCamera',
        'GraphResizeLifecycleBrowserTests.ImmediateSearchAfterRemountDoesNotTurnInitialResizeNotificationIntoFit',
        'GraphResizeLifecycleBrowserTests.HiddenRemountRefitsOnRevealAndActualResizePreservesTouchedCamera',
        'GraphResizeLifecycleBrowserTests.PrintingAnUntouchedFitDoesNotRefitTheRestoredScreenFrame',
        'GraphReadabilityBrowserTests.TallCompactFitKeepsPaintClearOfFloatingControls',
        'GraphReadabilityBrowserTests.PreparedAndLiveCaptionsUseClearSpaceAlongTheirRoute',
        'GraphReadabilityBrowserTests.ShortRelationshipUsesEmptySpaceBetweenPaintedNodeDetails',
        'GraphReadabilityBrowserTests.ShortCurvedCardsKeepTheCaptionInTheirPaintedGap',
        'GraphReadabilityBrowserTests.FitMeasuresUntruncatedPrimaryAndSecondaryCaptionsInPhysicalAndVirtualScenes',
        'GraphReadabilityBrowserTests.NativeStaticFitIncludesTheSameCompletePrimaryAndSecondaryCaptions',
        'InteractiveChartLifecycleBrowserTests.HostAccentSurvivesReplacementAndAdaptiveDrawingsWhileDefaultsFollowTheNewTheme',
        'InteractiveChartLifecycleBrowserTests.AdaptiveUpdateCommitsItsActiveDrawingBeforeHostNotificationAndKeepsFocusAndExportControlsUntilResize',
        'InteractiveChartLifecycleBrowserTests.AdaptiveUpdateUsesTheCurrentPositiveHostWidthAndNewBreakpointWhileHiddenHostsKeepTheirActiveDrawing',
        'InteractiveChartLifecycleBrowserTests.PreciseHalfOpenTimeIntervalsRoundTripWithoutAliasingAdjacentInstants',
        'InteractiveChartLifecycleBrowserTests.PreciseTimePointMatchesKeepDistinctInstantsAndNormalizeOffsets',
        'InteractiveChartLifecycleBrowserTests.AdjacentCadenceBucketsRoundTripWithoutSharingBoundaryObservations',
        'InteractiveChartLifecycleBrowserTests.StateIntervalClosedDateRangeExcludesItsExclusiveEndAcrossTheUnixEpoch',
        'SupportedCombinationBrowserTests.ReplacementRetainsSelectedSourceAndLegendStateAcrossSupportedCompositions',
        'GaugeScalePrecisionBrowserTests.NeedleAtScaleEdgesClearsMeasuredSummaryInRenderedSvg',
        'GaugeScalePrecisionBrowserTests.CloseGaugeBoundsRemainDistinctAndContainedInNativeSvgAndPairedPng',
        'InteractiveTopologyPresentationTests.PointerReleaseOutsideViewportDoesNotResumePanningOnReentry',
        'BrowserColorComparisonTests.EquivalentPaintKeepsExactRgbaAndDifferentOrInvalidPaintStillFails',
        'InteractiveChartLifecycleBrowserTests.DefaultResetAndLoopingPlaybackReleaseResourcesAfterUpdateAndDisposalOrRemoval',
        'InteractiveChartLifecycleBrowserTests.PointLegendMuteAndIsolationFollowAuthoredIdentityAcrossNativeReordering',
        'InteractiveChartLifecycleBrowserTests.DisposalClearsComparisonBrushAndResetPresentationBeforeFreshMount',
        'InteractiveChartLifecycleBrowserTests.DeclinedWheelLeavesTheDrawingAndCanceledTouchBrushReleasesUncommittedPresentation',
        'InteractiveChartLifecycleBrowserTests.KeyedPointTransactionsRetainSelectedFactsAndCanceledUpdatesLeaveCommittedBrushUntouched',
        'SvgHostProjectionBrowserTests.HostZoomKeepsPartialPointerReadoutsFocusAndGuidesOnActualSvgMarks',
        'SvgHostProjectionBrowserTests.HostZoomKeepsBrushDataAndNativeViewportAnchorsInTheRenderedPlot',
        'InteractiveNativeXViewportBrowserTests.ConnectedXWindowRepreparesNativeTicksRetainsIdentityAndExportsCommittedScene',
        'InteractiveNativeXViewportBrowserTests.ConnectedNativePanConfinesTheRequestedSpanAndPointerCancellationDoesNotCommit',
        'InteractiveNativeXViewportBrowserTests.NativeWindowWithoutObservationsKeepsCrossingPaintWithoutInventingTargets',
        'InteractiveNativeXViewportBrowserTests.NativeRepliesCommitOnlyTheLatestRequestForTheMatchingSceneRevision',
        'InteractiveNativeXViewportBrowserTests.PendingNativeRepliesAbortOnSceneConnectionAndLifetimeChanges',
        'InteractiveNativeXViewportBrowserTests.FailedNativeRepliesLeaveTheCommittedSceneAndExportWorking',
        'InteractiveNativeXViewportBrowserTests.UnsupportedAndEmptyConnectedScenesDisableNativeControlsUntilSupportedReplacement',
        'InteractiveNativeXViewportBrowserTests.StandaloneControlsRetickDataAndResetToTheSceneCapturedAtDisconnect',
        'InteractiveNativeXViewportBrowserTests.NativeSourceWindowsReprepareSmoothAreaAndBubbleOnLinearAndTimeAxes',
        'InteractiveNativeXViewportBrowserTests.NativeWheelKeepsThePointerSourceAnchorWhileButtonsUseThePlotCentre',
        'InteractiveNativeXViewportBrowserTests.NativeRangeControlsCarryTheCompleteWorkflowAcrossTupleFamilies',
        'InteractiveNativeXViewportBrowserTests.NativeRangeKeyboardUsesConsistentSourceStepsAndKeepsFocusAcrossCommittedScenes',
        'InteractiveNativeXViewportBrowserTests.NavigatorDragSelectsNativeSourceRangeAndSynchronizesAReversedPeer',
        'InteractiveNativeXViewportBrowserTests.IncludedTimeNavigationPreservesWeekendBoundsAndMovesByIncludedDuration',
        'InteractiveNativeXViewportBrowserTests.NativePrimaryYAndXYWindowsKeepGesturesBookmarksAndExportsOnTheCommittedScene',
        'InteractiveNativeXViewportBrowserTests.NativeLogarithmicYConfinementAndReversedPeerSynchronizationShareOneSourceWindow',
        'InteractiveNativeXViewportBrowserTests.AdaptiveAutomaticMarkerPaddingKeepsNarrowEdgeWindowsPortableThroughLinkedWideResetAndExport',
        'InteractiveNativeXViewportBrowserTests.NativeBookmarksCannotPartiallyApplyWhenTheirCompleteWindowCannotStart',
        'InteractiveNativeXViewportBrowserTests.LinkedCartesianPeersKeepCompatibleXWhenYIsMissingOrUsesAnotherScale',
        'InteractiveNativeXViewportBrowserTests.ResetAfterLosingSecondaryYStillPreparesFullNativeAxesAndCommitsOnlyAfterAcceptance',
        'SourceAnnotationBrowserTests.SourceEditorDraftsAreTransientAndOnlyNativeAcceptedEditsEnterUndoHistory',
        'SourceAnnotationBrowserTests.SourceEditorPointerControlsCreateNativeDrawingsAndCancelRetainsTheCommittedScene',
        'SourceAnnotationBrowserTests.SourceEditorRejectedCanceledAndExternalUpdatesCannotManufactureAcceptedHistory',
        'SourceAnnotationBrowserTests.NativeReferenceChangesCannotInventSourceDrawingUndoHistory',
        'SourceAnnotationBrowserTests.AdaptiveAnnotationReplyRejectsStaleAlternateBeforeHistoryBasisOrExportChanges',
        'NativePhysicalViewportBrowserTests.AdaptivePhysicalAndLegacyRepliesRequireEveryAlternateProjectionBeforeAcceptance',
        'InteractiveChartLifecycleBrowserTests.UpdateMotionKeepsAcceptedFactsAndExportFinalWhileReplacementAndDisposalReleaseItsWork',
        'InteractiveChartLifecycleBrowserTests.ReducedMotionAndInvalidMotionOptionsCannotLeavePresentationWorkOrMutateTheCommittedScene',
        'NativePhysicalViewportBrowserTests.SecondaryPhysicalWindowsKeepPrimaryAxesBookmarksExportsAndAcceptedBasis',
        'NativePhysicalViewportBrowserTests.DiscreteTimeSpacingKeepsCalendarAndOrdinalFactsThroughBrushNavigationExportsAndReset',
        'NativePhysicalViewportBrowserTests.CalendarExclusiveEdgeSurvivesNativeBookmarkReplayAndKeyboardNavigation',
        'SourceAnnotationBrowserTests.NativeSourceDrawingsKeepPaintedCaptionsAndAuthoredStateAcrossReplacement',
        'SourceAnnotationBrowserTests.ConnectedSourceCommandsCommitNativeFactsKeepReaderStateAndExportTheCommittedDrawing',
        'SourceAnnotationBrowserTests.SourceCommandsRejectInvalidRepliesAndShareCancellationWithViewportUpdateAndDisposal',
        'SourceAnnotationBrowserTests.ExplicitSecondarySourceCommandsDoNotRequireAnAmbiguousPrimaryYInverse',
        'ManagedNativeConnectionBrowserTests.ManagedConnectionCarriesOnlyCommittedBasisAcrossDeferredViewportAndAnnotationCommands',
        'ManagedNativeConnectionBrowserTests.RepeatedNativeSupersessionKeepsAcceptedBasisFocusAndExportsAcrossFiveHostLifetimes',
        'ManagedNativeConnectionBrowserTests.ManagedConnectionRejectsUncommittedRepliesAndOwnsCrossChannelUpdateReconnectAndDisposal',
        'ChartContextMenuBrowserTests.ExistingActionsKeepTranslationsKeyboardFocusExportsAndOwnedLifetime',
        'HierarchyCompleteCaptionBrowserTests.CompleteCaptionsStayInsideTheirMarksWithTheNativeFont',
        'InteractiveHierarchyViewBrowserTests.NativeHierarchyActivationUpHomeBookmarksAndExportsUseOneAcceptedView',
        'InteractiveHierarchyViewBrowserTests.SupersededInvalidAndDisconnectedRepliesCannotAdvanceHierarchyOrItsBasis',
        'InteractiveHierarchyViewBrowserTests.SunburstSectorGapsHaveNoPointerTargetAndExportsKeepCommittedInsets',
        'GeographicMapCompositionBrowserTests.IndependentMapKeysReadoutsAndSelectionSurviveTypedReplacementAndDatasetOrder',
        'InteractiveChartExportBrowserTests.StandaloneSvgAndBrowserPngRetainPersistentPaintWithoutHoverOrKeyboardChrome',
        'RuntimeSelectionCueBrowserTests.PersistentSelectionAndHostHighlightsPaintWithoutFiltersAndFollowCurrentNativeGeometry',
        'RuntimeSelectionCueBrowserTests.CollapsedFilledMarksHaveNoCueWhileNativeStrokesAndConnectedPointCuesRemainAvailable',
        'RuntimeSelectionCueBrowserTests.BranchSelectionAndHostHighlightKeepIndependentNativeCuesAcrossPeerHover',
        'InteractiveChordColorBrowserTests.IndependentFlowColorRetainsNativeReadoutsIdentityAndCurrentExportAcrossReplacement',
        'RadialAreaEncodingBrowserTests.FreshNativeAreaSectionsRetainSelectionRawValuesAndIdentityAcrossStackingReorderAndRefill',
        'ChordOrderingBrowserTests.DisplayOrderAndTensionKeepSourceKeyboardSelectionAndCurrentNativeExports',
        'MapPeriodicRouteCopyBrowserTests.NearWorldPeerClustersKeepTwoPaintedFragmentsAndOneSourceIdentityInBrowserAndDownloads',
        'MermaidSequenceParticipantTests.ConfiguredParticipantGlyphsAndSafeLinksRemainVisibleInDirectAndFencedScrollableHosts',
        'MermaidSequenceLayoutTypographyBrowserTests.IndependentRoleTypographyAndNativeSpacingStayVisibleInDirectAndFenceHosts',
        'MermaidSequenceParticipantViewsBrowserTests.MirroredParticipantViewsKeepFootersAndRetainedSourceVisibleInDirectAndFenceHosts',
        'MermaidSequenceMessagePresentationBrowserTests.MeasuredBadgesAndAlignedCaptionsRemainVisibleInDirectAndFenceHosts',
        'MermaidSequenceSelfRoutesBrowserTests.BothExplicitNativeSelfRoutesRemainCompleteInDirectAndFenceHosts',
        'SequenceNavigationBrowserTests.NativeDisclosuresRemainAnchoredKeyboardOperableAndOrderedForBothSourceStates',
        'SequenceSourceDefaultsBrowserTests.OmittedSourcePoliciesReachCompleteNativeTabsFootersLifelinesAndScrollableHosts',
        'SequencePresetAppearanceBrowserTests.DirectAndFenceHostsPaintTheSameOmittedModePaletteBandsAndCompleteVectorCaptions',
        'RetainedSurfaceShadowBrowserTests.BothProfilesRetainSingleLiveCaptionsSafeLinksAndActualShadowPixels',
        'RetainedMaskBrowserTests.TypedAlphaMaskKeepsLiveNativeVectorWordsLinksAndExplicitBakedCompanion',
        'FiniteCompositingBrowserTests.ExplicitSourceOperatorsAndOptionalNativeStencilHaveVisibleIndependentInputs',
        'NativeAppearanceBrowserTests.ExplicitBakedEffectsAndLocalGlassHaveSelfContainedVisibleOutputs',
        'NativeInnerShadowBrowserTests.ExplicitNativeInsetKeepsVectorWordsAndSourceAlphaBesideItsBakedCompanion',
        'RetainedAppearanceBrowserTests.OrderedRootFiltersKeepTheSingleLiveNativeSourceAndTerminalReplayKeepsTheExplicitBakedBoundary',
        'TurbulenceNativeSourceBrowserTests.FiniteProceduralSourceProfilesRetainOneSurfaceAndUnfilteredCommonFrameWords',
        'SvgRasterOrderedFilterBrowserTests.NamedInputsAndActualNativeFilterRecipesKeepTheirOutputsAndCompleteDownloadVisible',
        'NativeVectorGlassBrowserTests.FilteredBackdropDoesNotReplaceOrDuplicateVisibleNativeForegroundWords',
        'MermaidArchitectureNativeDepthTests.RealNestedArchitectureAndBoundaryRoutesRemainVisibleInDirectAndFencedHosts',
        'HighlightObservationOwnershipBrowserTests.OmittedSourceObservationsRetainTheirCatalogOwnerAcrossReplacement',
        'MapObservationIdentityBrowserTests.SelectionAndReadoutsRetainObservationIdsAfterTypedUpdates',
        'RuntimeSelectionCueBrowserTests.NativeTextOnlySelectionKeepsItsPaintedCueAndIdentityWithoutFilters',
        'WordCloudTargetOwnershipBrowserTests.PublicSelectionResolvesOnePaintedOwnerPerTermInMultipleAndSingleModes',
        'WordCloudTargetOwnershipBrowserTests.LimitedAndZeroWeightTermsRetainExactInventoryWithoutBecomingInteractiveDuplicates',
        'AnnotationTargetIdentityBrowserTests.RepeatedAnnotationCaptionsAndValuesRoundTripIndividualCommandAndActivationTargets',
        'AnnotationTargetIdentityBrowserTests.AnnotationScenarioOpaqueIdentityWinsBeforeLegacyCaptionAliases',
        'AnnotationTargetIdentityBrowserTests.AutomaticAnnotationIdentitiesStayLocalToPeersAndClearOnFullReplacement',
        'AnnotationTargetIdentityBrowserTests.AuthoredAnnotationsRetainStateAcrossReplacementAndRejectInvalidCatalogsAtomically',
        'AnnotationTargetIdentityBrowserTests.AuthoredAnnotationPeersShareOnlyInsideTheExistingEnabledGroup',
        'AnnotationTargetIdentityBrowserTests.SharedObservationHighlightFollowsItsCurrentAggregateAcrossPeersAndRepeatedReplacement',
        'NamedTargetIdentityBrowserTests.NamedNativeTargetsSynchronizeOnlyWithinTheirExplicitSeries',
        'PeerHoverOwnershipBrowserTests.MissingSharedObservationPreservesPeersOwnKeyboardAffordancesThroughPointerAndClear',
        'PeerHoverOwnershipBrowserTests.ContinuousPlotTransitionsRetireOnlyTheSendersAcceptedPeerHover',
        'GroupedCategoryAxisBrowserTests.GroupedCategoryContextStaysDetachedPassiveAndCurrentAcrossResizeAndReplacement',
        'GroupedCategoryAxisBrowserTests.NativeCategoryWindowRetainsFullSourceContextThroughAcceptedViewportReplacement',
        'ExplorerLocalizationBrowserTests.GraphMessagesFollowNativeInputPatchExportAndRemountWithoutTranslatingFacts',
        'ExplorerLocalizationBrowserTests.TopologyMessagesStayScopedAcrossNativeSelectionFilteringAndCanonicalAssetDelivery',
        'ExplorerLocalizationBrowserTests.PublicReportStartsWithCanonicalMessagesAndKeepsAuthoredSearchLanguageDuringNavigation',
        'InteractiveChartLocalizationBrowserTests.TranslatedChromeAndDynamicAnnouncementsFollowNativeUpdatesWithoutReversingAxes',
        'InteractiveChartLocalizationBrowserTests.ChromeInheritsTheHostDirectionUnlessTheAuthorChoosesOne',
        'InteractiveSelectionDockBrowserTests.CompareActivationInspectsTheRequestedObservationWithoutChangingSelectionOrCoveringTheDock',
        'InteractiveSelectionDockBrowserTests.ReadableCompareInspectionRevealsEachSelectedSourceBeforeShowingItsReadout',
        'InteractiveSelectionDockBrowserTests.PointerPressOnAPartlyVisibleChipKeepsItsClickWhileKeyboardFocusRevealsTheWholeChip',
        'InteractiveSelectionDockBrowserTests.PagedComparisonInspectsEverySelectionAndPreservesExportsResizeAndReplacement',
        'InteractiveLegendOverflowBrowserTests.OmittedLegendEntriesExposeEveryFactAndCanonicalActionsWithoutChangingNativeExports',
        'InteractiveLegendOverflowBrowserTests.ThousandPointKeysMaterializeOneBoundedPageAndRetainEveryObservationIdentity',
        'InteractiveLegendOverflowBrowserTests.OmittedPointAndNamedNodeCommandsRetainTheirNativeTargetIdentity',
        'InteractiveLegendOverflowBrowserTests.LinkedOverflowCommandsUpdateOffPagePeersWithoutEchoingOrUsingSeriesPositions',
        'InteractiveLegendOverflowBrowserTests.PassiveStateKeysAndDisabledLegendCommandsRemainDescriptive',
        'InteractiveLegendOverflowBrowserTests.OverflowCommandsFollowDurableIdentityAndReleaseDetachedPagesAcrossUpdateAndDisposal',
        'InteractiveLegendOverflowBrowserTests.AdaptiveOverflowRestoresAnIndividuallyMutedKeyAndKeepsDisclosurePreferenceWhenTheWideLegendFits',
        'StandaloneAdapterLifecycleBrowserTests.TopologyRemovalAndExplicitDisposalStopPlaybackAndReleaseListenersBeforeRemount',
        'StandaloneAdapterLifecycleBrowserTests.GraphRemovalReleasesPreferencesAndRemountRestoresOneSelectionHandler',
        'StandaloneAdapterLifecycleBrowserTests.GraphBadgeMeasurementsReusePaintWorkAndRefreshWithFontLoadingAndRemount',
        'StandaloneAdapterLifecycleBrowserTests.GraphEnvironmentPreferencesKeepControlsPaintPrintAndTeardownUsable',
        'StandaloneAdapterLifecycleBrowserTests.GraphCardIconsAndBadgesKeepReadablePaintAcrossBackends',
        'StandaloneAdapterLifecycleBrowserTests.GraphHierarchyDoubleClickAndBreadcrumbsRemainOperableAfterRemount',
        'StandaloneAdapterLifecycleBrowserTests.AcceleratedGraphRemountPreservesDraggedPositionsSelectionAndExportsAndClearsHostHover',
        'StandaloneAdapterLifecycleBrowserTests.PendingPngImageCompletesAcrossDocumentMutationsWithoutItsTimeoutFallback',
        'StandaloneAdapterLifecycleBrowserTests.GraphPrintMaterializesTheCommittedSceneAndReleasesItsSnapshotWithoutChangingTheCamera',
        'StandaloneAdapterLifecycleBrowserTests.GraphPrintFitsActualVisibleLabelsSecondaryBadgesAndEdgeCaptions',
        'StandaloneAdapterLifecycleBrowserTests.UnmodifiedGraphFragmentsShareOneRuntimeAcrossParsingAndLateInsertion',
        'StandaloneAdapterLifecycleBrowserTests.GraphImagesFollowCurrentScenesAndShareUntilTheirLastConsumerLeaves',
        'StandaloneAdapterLifecycleBrowserTests.GraphImageExportsLeaseReplacedImagesAndIgnoreAbandonedLoadCallbacks',
        'StandaloneAdapterLifecycleBrowserTests.NonSquareImagesStretchConsistentlyBeforeAndAfterSelectedAuthoredUpdates',
        'StandaloneAdapterLifecycleBrowserTests.NativeGraphSvgAndPngPreserveTheSameNonSquareImageContentAndCircularClipping',
        'InteractiveChartTouchScrollingBrowserTests.NativeTouchScrollsTheReportAndExplicitBrushRetainsItsGesture',
        'DottedMapPointLegendBrowserTests.PointKeysKeepWeightedFactsAndPointOnlyLegendStateAcrossNativeReplacement',
        'MermaidFlowchartCaptionLayoutTests.ShapeOnlyFlowchartsCenterMeasuredCaptionsWithoutInfrastructureGlyphs',
        'MermaidFlowchartLengthTests.AuthoredSpacingRendersInNativeAndResponsiveStaticHosts',
        'MermaidRadarThemeTests.StyledStaticFencesRenderInBothThemesWithoutScripts',
        'RadarStrokeColorVariableTests.PlotAndLegendUseTheSameExplicitPaintUnderHostColorVariables',
        'PreparedTopologyNodeLayoutTests.WrappingLimitsDoNotReserveUnusedRowsForShortShapeCaptions',
        'PreparedTopologyNodeLayoutTests.ExplicitBadgesKeepTheirCaptionClearOfTheBadgeSurface',
        'PreparedTopologyNodeLayoutTests.DotModeOmitsOrdinaryTitlesAndKeepsItsAuthoredSymbol',
        'DottedMapPointLegendBrowserTests.UnweightedLocationAndZeroWeightHaveDistinctLegendReadouts',
        'MermaidMindMapColorModeTests.StaticMindmapHostsDisplaySvgAndNativePng',
        'TopologyPaletteTrunkTests.EqualRgbIncomingSlotsKeepIndependentHostColorsAndMarkers',
        'InteractiveHtmlPagePolishBrowserTests.StandalonePagesPrintTheCompleteNativeChartAndRestoreTheScreenView',
        'ShadowHostEventsBrowserTests.NativeCommandsBrushAndUpdateReachOuterShadowHosts',
        'ShadowHostEventsBrowserTests.GraphSelectionAndCancelableChangesReachOuterShadowHosts',
        'ShadowHostLegacyEventsBrowserTests.TopologyPublicNotificationsCrossShadowHostWhilePeerSyncStaysLocal',
        'ShadowHostLegacyEventsBrowserTests.IconBrowserSelectionCrossesShadowHostWithItsStableIconIdentity'
    )
    if ($selection) {
        $listed = $selection.AllCases -join "`n"
        $owned = $selection.Cases -join "`n"
    }
    foreach ($contract in $requiredContracts) {
        if ($selection) {
            # Every shard requires each contract to exist; the shard owning its class proves it passed.
            if (-not $listed.Contains($contract)) { throw "Required browser contract was not discovered: $contract" }
            if (-not $owned.Contains($contract)) { continue }
        }
        $observed = @($report.TestRun.Results.UnitTestResult | Where-Object { $_.testName.Contains($contract) })
        if ($observed.Count -eq 0 -or @($observed | Where-Object outcome -ne 'Passed').Count) {
            throw "Required browser contract did not execute successfully: $contract"
        }
    }
    if ((-not $selection -or $selection.Classes.Contains('ChartForgeX.Tests.V2GalleryBrowserMatrixTests')) -and
        -not (Test-Path -LiteralPath (Join-Path $captures 'native-family-matrix.json'))) { throw 'Native family matrix evidence is missing.' }
    }
    Write-Host "Required browser proof passed: $($counters.total) executed tests. Evidence: $output"
    }
} finally {
    foreach ($name in $variables) { [Environment]::SetEnvironmentVariable($name, $saved[$name]) }
}
