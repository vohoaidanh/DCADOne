// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Resources;

namespace Dcad.Modules.Schematic;

/// <summary>The module's own UI strings: <c>Resources/SchematicStrings.resx</c> (en) and its vi satellite. Read with
/// <see cref="CultureInfo.CurrentUICulture"/>, like the App's strings.</summary>
public static class SchematicStrings
{
    private static readonly ResourceManager Resources = new("Dcad.Modules.Schematic.Resources.SchematicStrings", typeof(SchematicStrings).Assembly);

    /// <summary>Workspace selector (SH-04).</summary>
    public static string DeviceEditPart => Get(nameof(DeviceEditPart));

    public static string ProjectAddPage => Get(nameof(ProjectAddPage));

    public static string ToolOptionUsedStyles => Get(nameof(ToolOptionUsedStyles));

    public static string ToolOptionMore => Get(nameof(ToolOptionMore));

    public static string ToolOptionStyleTip => Get(nameof(ToolOptionStyleTip));

    public static string SecondWireRemembered => Get(nameof(SecondWireRemembered));

    public static string PartAssigned => Get(nameof(PartAssigned));

    public static string PropertiesDeviceMore => Get(nameof(PropertiesDeviceMore));

    public static string PaletteCommon => Get(nameof(PaletteCommon));

    public static string PaletteCommonAdd => Get(nameof(PaletteCommonAdd));

    public static string PaletteCommonRemove => Get(nameof(PaletteCommonRemove));

    public static string ToolOptionPiecesLeft => Get(nameof(ToolOptionPiecesLeft));

    public static string PaletteTabTitle => Get(nameof(PaletteTabTitle));

    public static string PaletteSearch => Get(nameof(PaletteSearch));

    public static string PaletteSearchTip => Get(nameof(PaletteSearchTip));

    public static string PaletteItemTip => Get(nameof(PaletteItemTip));

    public static string PaletteParts => Get(nameof(PaletteParts));

    public static string PaletteNothing => Get(nameof(PaletteNothing));

    public static string PaletteNoProject => Get(nameof(PaletteNoProject));

    public static string PaletteNew => Get(nameof(PaletteNew));

    public static string PaletteNewTip => Get(nameof(PaletteNewTip));

    public static string PaletteAll => Get(nameof(PaletteAll));

    public static string PaletteAllTip => Get(nameof(PaletteAllTip));

    public static string RevisionHint => Get(nameof(RevisionHint));

    public static string RevisionAdd => Get(nameof(RevisionAdd));

    public static string RevisionRemove => Get(nameof(RevisionRemove));

    public static string RevisionNoIndex => Get(nameof(RevisionNoIndex));

    public static string RevisionTwice => Get(nameof(RevisionTwice));

    public static string TextChannelName => Get(nameof(TextChannelName));

    public static string TextChannelKind => Get(nameof(TextChannelKind));

    public static string TextChannelSignal => Get(nameof(TextChannelSignal));

    public static string TextChannelLoad => Get(nameof(TextChannelLoad));

    public static string PropertiesChannel => Get(nameof(PropertiesChannel));

    public static string BoxTitle => Get(nameof(BoxTitle));

    public static string BoxDevice => Get(nameof(BoxDevice));

    public static string BoxDeviceFree => Get(nameof(BoxDeviceFree));

    public static string BoxSearch => Get(nameof(BoxSearch));

    public static string BoxGroupAll => Get(nameof(BoxGroupAll));

    public static string BoxGroupSupply => Get(nameof(BoxGroupSupply));

    public static string BoxGroupInputs => Get(nameof(BoxGroupInputs));

    public static string BoxGroupOutputs => Get(nameof(BoxGroupOutputs));

    public static string BoxGroupNetworks => Get(nameof(BoxGroupNetworks));

    public static string BoxAddNext => Get(nameof(BoxAddNext));

    public static string BoxInBox => Get(nameof(BoxInBox));

    public static string BoxSide => Get(nameof(BoxSide));

    public static string BoxSideAuto => Get(nameof(BoxSideAuto));

    public static string BoxSideLeft => Get(nameof(BoxSideLeft));

    public static string BoxSideRight => Get(nameof(BoxSideRight));

    public static string BoxSideTop => Get(nameof(BoxSideTop));

    public static string BoxSideBottom => Get(nameof(BoxSideBottom));

    public static string BoxUp => Get(nameof(BoxUp));

    public static string BoxDown => Get(nameof(BoxDown));

    public static string BoxTakeOut => Get(nameof(BoxTakeOut));

    public static string BoxClear => Get(nameof(BoxClear));

    public static string BoxEmpty => Get(nameof(BoxEmpty));

    public static string BoxOneByOne => Get(nameof(BoxOneByOne));

    public static string BoxOneByOneTip => Get(nameof(BoxOneByOneTip));

    public static string BoxOnThisPage => Get(nameof(BoxOnThisPage));

    public static string BoxAskWires => Get(nameof(BoxAskWires));

    public static string BoxDrawAlone => Get(nameof(BoxDrawAlone));

    public static string BoxRemoveWires => Get(nameof(BoxRemoveWires));

    public static string BoxBack => Get(nameof(BoxBack));

    public static string BoxNotTurned => Get(nameof(BoxNotTurned));

    public static string BoxNothingLeft => Get(nameof(BoxNothingLeft));

    public static string BoxSelectFirst => Get(nameof(BoxSelectFirst));

    public static string BoxChannels => Get(nameof(BoxChannels));

    public static string ContextChooseChannels => Get(nameof(ContextChooseChannels));

    public static string ContextGatherBox => Get(nameof(ContextGatherBox));

    public static string SymbolsAreLocked => Get(nameof(SymbolsAreLocked));

    public static string PageNumberTooLow => Get(nameof(PageNumberTooLow));

    public static string PageNumberExists => Get(nameof(PageNumberExists));

    public static string PageZoneGrid => Get(nameof(PageZoneGrid));

    public static string ProjectNameEmpty => Get(nameof(ProjectNameEmpty));

    public static string TableNoProject => Get(nameof(TableNoProject));

    public static string TableNoDevice => Get(nameof(TableNoDevice));

    public static string TableNoDeviceTagged => Get(nameof(TableNoDeviceTagged));

    public static string TableInvalidValue => Get(nameof(TableInvalidValue));

    public static string TableRowErrors => Get(nameof(TableRowErrors));

    public static string TableClipboard => Get(nameof(TableClipboard));

    public static string UndoWireColour => Get(nameof(UndoWireColour));

    public static string UndoEditWire => Get(nameof(UndoEditWire));

    public static string UndoPasteWires => Get(nameof(UndoPasteWires));

    public static string PlotFrameUpdates => Get(nameof(PlotFrameUpdates));

    public static string PlotFrameUpdateAll => Get(nameof(PlotFrameUpdateAll));

    public static string UndoPlotFrameUpdates => Get(nameof(UndoPlotFrameUpdates));

    public static string WorkspaceTitle => Get(nameof(WorkspaceTitle));

    /// <summary>The Wires table (SC-DOC-03): tab title and column headers.</summary>
    public static string WiresTitle => Get(nameof(WiresTitle));

    public static string WireNumber => Get(nameof(WireNumber));

    public static string WireFrom => Get(nameof(WireFrom));

    public static string WireTo => Get(nameof(WireTo));

    public static string WireCsa => Get(nameof(WireCsa));

    public static string WireColor => Get(nameof(WireColor));

    public static string WireSignal => Get(nameof(WireSignal));

    /// <summary>The Devices table (SC-DOC-02): tab title and column headers.</summary>
    public static string DevicesTitle => Get(nameof(DevicesTitle));

    public static string DeviceColumnTag => Get(nameof(DeviceColumnTag));

    public static string DeviceColumnDescription => Get(nameof(DeviceColumnDescription));

    public static string DeviceColumnPart => Get(nameof(DeviceColumnPart));

    public static string DeviceColumnLocation => Get(nameof(DeviceColumnLocation));

    public static string DeviceColumnParent => Get(nameof(DeviceColumnParent));

    public static string DeviceColumnError => Get(nameof(DeviceColumnError));

    /// <summary>The Project tab of the left column (SC-NAV-01): its title and list headers.</summary>
    public static string ProjectTabTitle => Get(nameof(ProjectTabTitle));

    public static string ProjectSheetsHeader => Get(nameof(ProjectSheetsHeader));

    /// <summary>Schematic pages (SC-DOC-01): tab, status bar, cross-sheet wiring, pin picker, context menu (SH-28).</summary>
    public static string PageTitle => Get(nameof(PageTitle));

    public static string StatusPage => Get(nameof(StatusPage));

    public static string PendingWireStarted => Get(nameof(PendingWireStarted));

    public static string PendingWireCompleted => Get(nameof(PendingWireCompleted));

    public static string PendingWireCancelled => Get(nameof(PendingWireCancelled));

    public static string WireCancelled => Get(nameof(WireCancelled));

    /// <summary>ZOOM's question and its answer when there is nothing to zoom to (CV-02).</summary>
    public static string ZoomPrompt => Get(nameof(ZoomPrompt));

    public static string ZoomNothingSelected => Get(nameof(ZoomNothingSelected));

    public static string PinPickerTitle => Get(nameof(PinPickerTitle));

    public static string PinPickerSearch => Get(nameof(PinPickerSearch));

    public static string PinPickerOk => Get(nameof(PinPickerOk));

    public static string PinPickerCancel => Get(nameof(PinPickerCancel));

    public static string PinPickerNotDrawn => Get(nameof(PinPickerNotDrawn));

    public static string DevicePickerTitle => Get(nameof(DevicePickerTitle));

    public static string DevicePickerSearch => Get(nameof(DevicePickerSearch));

    public static string DevicePickerPlace => Get(nameof(DevicePickerPlace));

    public static string DevicePickerNotPlaced => Get(nameof(DevicePickerNotPlaced));

    public static string DevicePickerPlaced => Get(nameof(DevicePickerPlaced));

    public static string DevicePickerPlacedOf => Get(nameof(DevicePickerPlacedOf));

    public static string MsgNoDevicesYet => Get(nameof(MsgNoDevicesYet));

    public static string ContextRepeat => Get(nameof(ContextRepeat));

    public static string ContextFit => Get(nameof(ContextFit));

    public static string TooltipWire => Get(nameof(TooltipWire));

    public static string TooltipWires => Get(nameof(TooltipWires));

    public static string TooltipNoWires => Get(nameof(TooltipNoWires));

    public static string TooltipPinPassive => Get(nameof(TooltipPinPassive));

    public static string TooltipPinIn => Get(nameof(TooltipPinIn));

    public static string TooltipPinOut => Get(nameof(TooltipPinOut));

    public static string TooltipPinBidir => Get(nameof(TooltipPinBidir));

    public static string SnapPin => Get(nameof(SnapPin));

    public static string SnapWireEnd => Get(nameof(SnapWireEnd));

    public static string SnapOnWire => Get(nameof(SnapOnWire));

    public static string SnapGrid => Get(nameof(SnapGrid));

    public static string ContextMove => Get(nameof(ContextMove));

    public static string ContextPlaceDevice => Get(nameof(ContextPlaceDevice));

    public static string ContextResetTexts => Get(nameof(ContextResetTexts));

    public static string ToolOptionDevice => Get(nameof(ToolOptionDevice));

    public static string ToolOptionNewDevice => Get(nameof(ToolOptionNewDevice));

    public static string ToolOptionAddFunction => Get(nameof(ToolOptionAddFunction));

    public static string ToolOptionVariant => Get(nameof(ToolOptionVariant));

    public static string SignalNamePrompt => Get(nameof(SignalNamePrompt));

    public static string WireNumberPrompt => Get(nameof(WireNumberPrompt));

    public static string NetAlreadyUniform => Get(nameof(NetAlreadyUniform));

    public static string TwistNeedsTwo => Get(nameof(TwistNeedsTwo));

    public static string TwistAlready => Get(nameof(TwistAlready));

    public static string WireNeedsNumber => Get(nameof(WireNeedsNumber));

    public static string SelectWiresFirst => Get(nameof(SelectWiresFirst));

    public static string SelectOneWire => Get(nameof(SelectOneWire));

    public static string ContextHighlightNet => Get(nameof(ContextHighlightNet));

    public static string ContextInsertSplice => Get(nameof(ContextInsertSplice));

    public static string ContextSignalName => Get(nameof(ContextSignalName));

    public static string ContextTwist => Get(nameof(ContextTwist));

    public static string ContextApplyToNet => Get(nameof(ContextApplyToNet));

    public static string ResetRoutingWholePage => Get(nameof(ResetRoutingWholePage));

    public static string ResetRoutingNothing => Get(nameof(ResetRoutingNothing));

    public static string ContextResetRouting => Get(nameof(ContextResetRouting));

    /// <summary>A wire end dropped on a pin with a wire; {0} the pin, {1} the wire there.</summary>
    public static string ReconnectSecondWire => Get(nameof(ReconnectSecondWire));

    /// <summary>A move took wires back to automatic routing; {0} how many.</summary>
    public static string WiresWentAuto => Get(nameof(WiresWentAuto));

    public static string ToolOptionCsa => Get(nameof(ToolOptionCsa));

    public static string ToolOptionColour => Get(nameof(ToolOptionColour));

    public static string ToolOptionNumber => Get(nameof(ToolOptionNumber));

    public static string ToolOptionAuto => Get(nameof(ToolOptionAuto));

    public static string ToolOptionNone => Get(nameof(ToolOptionNone));

    public static string ToolOptionWireType => Get(nameof(ToolOptionWireType));

    public static string ToolOptionFirstBend => Get(nameof(ToolOptionFirstBend));

    public static string ToolOptionHorizontal => Get(nameof(ToolOptionHorizontal));

    public static string ToolOptionVertical => Get(nameof(ToolOptionVertical));

    public static string ToolOptionSecondWire => Get(nameof(ToolOptionSecondWire));

    public static string ToolOptionAsk => Get(nameof(ToolOptionAsk));

    public static string ToolOptionAllow => Get(nameof(ToolOptionAllow));

    public static string ToolOptionSplice => Get(nameof(ToolOptionSplice));

    public static string ToolOptionContinuous => Get(nameof(ToolOptionContinuous));

    public static string ToolOptionWireKeys => Get(nameof(ToolOptionWireKeys));

    public static string WireInsertSplice => Get(nameof(WireInsertSplice));

    public static string ToolOptionRotation => Get(nameof(ToolOptionRotation));

    public static string ToolOptionRepeat => Get(nameof(ToolOptionRepeat));

    public static string ToolOptionOn => Get(nameof(ToolOptionOn));

    public static string ToolOptionOff => Get(nameof(ToolOptionOff));

    public static string ToolOptionKeys => Get(nameof(ToolOptionKeys));

    public static string DeviceNotPlaced => Get(nameof(DeviceNotPlaced));

    public static string DeviceOpenPins => Get(nameof(DeviceOpenPins));

    public static string DevicePartUnknown => Get(nameof(DevicePartUnknown));

    public static string ChangePartTitle => Get(nameof(ChangePartTitle));

    public static string ChangePartPinGoes => Get(nameof(ChangePartPinGoes));

    public static string JoinSelectSymbol => Get(nameof(JoinSelectSymbol));

    public static string JoinNoDevice => Get(nameof(JoinNoDevice));

    public static string OpenPageFirst => Get(nameof(OpenPageFirst));

    public static string ColumnStandard => Get(nameof(ColumnStandard));

    public static string ColumnVariant => Get(nameof(ColumnVariant));

    public static string ColumnTags => Get(nameof(ColumnTags));

    public static string ColumnSymbol => Get(nameof(ColumnSymbol));

    public static string ColumnName => Get(nameof(ColumnName));

    public static string FactSymbolStandard => Get(nameof(FactSymbolStandard));

    public static string FactTagPrefix => Get(nameof(FactTagPrefix));

    public static string FactPartAssignment => Get(nameof(FactPartAssignment));

    public static string PartAssignmentLater => Get(nameof(PartAssignmentLater));

    public static string FactDimensions => Get(nameof(FactDimensions));

    public static string FilterAnyPins => Get(nameof(FilterAnyPins));

    public static string FilterAllSources => Get(nameof(FilterAllSources));

    public static string FilterClear => Get(nameof(FilterClear));

    public static string FilterTip => Get(nameof(FilterTip));

    public static string RotationDefault => Get(nameof(RotationDefault));

    public static string RotationTip => Get(nameof(RotationTip));

    public static string SelectionWindowTitle => Get(nameof(SelectionWindowTitle));

    public static string FilterAllStandards => Get(nameof(FilterAllStandards));

    public static string ListRecent => Get(nameof(ListRecent));

    public static string ListFavourites => Get(nameof(ListFavourites));

    public static string ListProject => Get(nameof(ListProject));

    public static string ListRecentEmpty => Get(nameof(ListRecentEmpty));

    public static string ListFavouritesEmpty => Get(nameof(ListFavouritesEmpty));

    public static string ListProjectEmpty => Get(nameof(ListProjectEmpty));

    public static string FavouriteTip => Get(nameof(FavouriteTip));

    /// <summary>The translated name of an I/O channel kind ("Low-side output" / "Đầu ra low-side").</summary>
    /// <summary>
    /// Fills a translated template's numbered placeholders (<c>{0}</c>, <c>{1}</c>, ...) in any order a translator puts
    /// them; numbers use the UI culture. The one way module messages are filled, so a template never shows a raw
    /// placeholder at one call site and not another.
    /// </summary>
    public static string Format(string template, params object?[] values)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(values);
        for (var i = 0; i < values.Length; i++)
        {
            var text = values[i] is IFormattable formattable ? formattable.ToString(null, CultureInfo.CurrentCulture) : values[i]?.ToString() ?? string.Empty;
            template = template.Replace("{" + i.ToString(CultureInfo.InvariantCulture) + "}", text, StringComparison.Ordinal);
        }

        return template;
    }

    /// <summary>DP-G4: a command's message - its name, then the translated text filled with <paramref name="values"/>
    /// ("FIND: 3 match(es) for K1."). The one place the name prefix is added.</summary>
    public static string Said(string command, string template, params object?[] values) => $"{command}: {Format(template, values)}";

    public static string JoinFailed => Get(nameof(JoinFailed));

    public static string ReplaceFindPrompt => Get(nameof(ReplaceFindPrompt));

    public static string ReplaceWithPrompt => Get(nameof(ReplaceWithPrompt));

    public static string NewTagPrompt => Get(nameof(NewTagPrompt));

    public static string PropertiesWireStripe => Get(nameof(PropertiesWireStripe));

    public static string PropertiesNoStripe => Get(nameof(PropertiesNoStripe));

    public static string HintWireColour => Get(nameof(HintWireColour));

    public static string HintWireStripe => Get(nameof(HintWireStripe));

    public static string HintWireSignal => Get(nameof(HintWireSignal));

    public static string HintWireType => Get(nameof(HintWireType));

    public static string HintWireTwist => Get(nameof(HintWireTwist));

    public static string HintWireNumberLocked => Get(nameof(HintWireNumberLocked));

    public static string HintWireRouting => Get(nameof(HintWireRouting));

    public static string HintDeviceLocation => Get(nameof(HintDeviceLocation));

    public static string HintDeviceParent => Get(nameof(HintDeviceParent));

    public static string DeviceConnection => Get(nameof(DeviceConnection));

    public static string HintDeviceConnection => Get(nameof(HintDeviceConnection));

    public static string ConnectionConnector => Get(nameof(ConnectionConnector));

    public static string ConnectionStud => Get(nameof(ConnectionStud));

    public static string ConnectionBlade => Get(nameof(ConnectionBlade));

    public static string ConnectionSolder => Get(nameof(ConnectionSolder));

    public static string ConnectionFlyingLead => Get(nameof(ConnectionFlyingLead));

    public static string IoKindName(Dcad.Core.Library.IoKind kind) => Get("IoKind" + kind.ToString());

    public static string DeviceFullyPlaced => Get(nameof(DeviceFullyPlaced));

    public static string JoinNoFree => Get(nameof(JoinNoFree));

    public static string JoinQuestion => Get(nameof(JoinQuestion));

    public static string JoinChoiceKeys => Get(nameof(JoinChoiceKeys));

    public static string JoinPrompt => Get(nameof(JoinPrompt));

    public static string ContextJoinToDevice => Get(nameof(ContextJoinToDevice));

    public static string DesignFunctionFree => Get(nameof(DesignFunctionFree));

    public static string DesignFreeCount => Get(nameof(DesignFreeCount));

    public static string DesignFreePins => Get(nameof(DesignFreePins));

    public static string DesignPinRange => Get(nameof(DesignPinRange));

    public static string ChangePartSplit => Get(nameof(ChangePartSplit));

    public static string ChangePartDeleteSymbol => Get(nameof(ChangePartDeleteSymbol));

    public static string ChangePartPieces => Get(nameof(ChangePartPieces));

    public static string ChangePartWiresGo => Get(nameof(ChangePartWiresGo));

    public static string ChangePartConfirm => Get(nameof(ChangePartConfirm));

    public static string SymbolsSearch => Get(nameof(SymbolsSearch));

    public static string SymbolsPlace => Get(nameof(SymbolsPlace));

    public static string SymbolsPins => Get(nameof(SymbolsPins));

    public static string SymbolsPin => Get(nameof(SymbolsPin));

    public static string PlaceSymbolOpenPage => Get(nameof(PlaceSymbolOpenPage));

    public static string ToolOptionValue => Get(nameof(ToolOptionValue));

    public static string ToolOptionRemaining => Get(nameof(ToolOptionRemaining));

    public static string ValueInvalid => Get(nameof(ValueInvalid));

    public static string DesignFilterNoRealPart => Get(nameof(DesignFilterNoRealPart));

    public static string DevicesFilterTip => Get(nameof(DevicesFilterTip));

    public static string DevicesFunnelTip => Get(nameof(DevicesFunnelTip));

    public static string DesignFilterAllTip => Get(nameof(DesignFilterAllTip));

    public static string DesignFilterNotPlacedTip => Get(nameof(DesignFilterNotPlacedTip));

    public static string DesignFilterOpenPinsTip => Get(nameof(DesignFilterOpenPinsTip));

    public static string DesignFilterThisPageTip => Get(nameof(DesignFilterThisPageTip));

    public static string DevicesSignalsTip => Get(nameof(DevicesSignalsTip));

    public static string DeviceNoRealPart => Get(nameof(DeviceNoRealPart));

    public static string ContextAssignPart => Get(nameof(ContextAssignPart));

    public static string GenericPartsNone => Get(nameof(GenericPartsNone));

    public static string GenericPartsSelected => Get(nameof(GenericPartsSelected));

    public static string ToolOptionPart => Get(nameof(ToolOptionPart));

    public static string ToolOptionNoPart => Get(nameof(ToolOptionNoPart));

    public static string PartsSearch => Get(nameof(PartsSearch));

    public static string PartsCompatibleOnly => Get(nameof(PartsCompatibleOnly));

    public static string PartCategoryAll => Get(nameof(PartCategoryAll));

    public static string PlacementDragFailed => Get(nameof(PlacementDragFailed));

    public static string DroppedItemUnknown => Get(nameof(DroppedItemUnknown));

    public static string PlacedDeviceGone => Get(nameof(PlacedDeviceGone));

    public static string ContextNewDevice => Get(nameof(ContextNewDevice));

    public static string ContextText => Get(nameof(ContextText));

    public static string RibbonTypeOption => Get(nameof(RibbonTypeOption));

    public static string WireNumberAuto => Get(nameof(WireNumberAuto));

    public static string ContextRotate => Get(nameof(ContextRotate));
    public static string ContextCopy => Get(nameof(ContextCopy));
    public static string ContextCut => Get(nameof(ContextCut));
    public static string ContextPaste => Get(nameof(ContextPaste));

    public static string ContextPasteMultiple => Get(nameof(ContextPasteMultiple));
    public static string ContextDeleteDevice => Get(nameof(ContextDeleteDevice));
    public static string ContextSelectDevice => Get(nameof(ContextSelectDevice));
    public static string ContextSelectPart => Get(nameof(ContextSelectPart));
    public static string ContextLock => Get(nameof(ContextLock));
    public static string ContextUnlock => Get(nameof(ContextUnlock));
    public static string ContextAlign => Get(nameof(ContextAlign));
    public static string AlignPrompt => Get(nameof(AlignPrompt));

    public static string ContextMirror => Get(nameof(ContextMirror));

    public static string ContextProperties => Get(nameof(ContextProperties));

    public static string ContextShowAllLocations => Get(nameof(ContextShowAllLocations));
    public static string ContextGoToRelated => Get(nameof(ContextGoToRelated));
    public static string ContextGoToOtherEnd => Get(nameof(ContextGoToOtherEnd));

    public static string DesignTabTitle => Get(nameof(DesignTabTitle));
    public static string DesignFilterAll => Get(nameof(DesignFilterAll));
    public static string DesignFilterNotPlaced => Get(nameof(DesignFilterNotPlaced));
    public static string DesignFilterOpenPins => Get(nameof(DesignFilterOpenPins));
    public static string DesignFilterThisPage => Get(nameof(DesignFilterThisPage));
    public static string DesignGroupNone => Get(nameof(DesignGroupNone));
    public static string DesignNoLocation => Get(nameof(DesignNoLocation));

    public static string ContextDelete => Get(nameof(ContextDelete));

    public static string DevicesFilterHint => Get(nameof(DevicesFilterHint));

    public static string DevicesGroupBy => Get(nameof(DevicesGroupBy));

    public static string DevicesSignals => Get(nameof(DevicesSignals));

    public static string DesignGroupOther => Get(nameof(DesignGroupOther));

    public static string DesignSignalSummary => Get(nameof(DesignSignalSummary));

    public static string DevicesPlace => Get(nameof(DevicesPlace));

    public static string DevicesSelectOnPage => Get(nameof(DevicesSelectOnPage));

    public static string DevicesShowLocations => Get(nameof(DevicesShowLocations));

    public static string DevicesDuplicate => Get(nameof(DevicesDuplicate));

    public static string DevicesDelete => Get(nameof(DevicesDelete));

    public static string DevicesHighlightNet => Get(nameof(DevicesHighlightNet));

    public static string DevicesDragTip => Get(nameof(DevicesDragTip));

    public static string DesignGroupingCategory => Get(nameof(DesignGroupingCategory));

    public static string DesignGroupingLocation => Get(nameof(DesignGroupingLocation));

    public static string DesignGroupingNone => Get(nameof(DesignGroupingNone));

    public static string ProjectOpenPage => Get(nameof(ProjectOpenPage));

    public static string ProjectNewPage => Get(nameof(ProjectNewPage));

    public static string ProjectDuplicatePage => Get(nameof(ProjectDuplicatePage));

    public static string ProjectDeletePage => Get(nameof(ProjectDeletePage));

    public static string ProjectRenumberPages => Get(nameof(ProjectRenumberPages));

    public static string ProjectPageProperties => Get(nameof(ProjectPageProperties));

    public static string SymbolDialogTitle => Get(nameof(SymbolDialogTitle));

    public static string PartDialogTitle => Get(nameof(PartDialogTitle));

    public static string SymbolDialogNote => Get(nameof(SymbolDialogNote));

    public static string PartDialogNote => Get(nameof(PartDialogNote));

    public static string SelectionEmpty => Get(nameof(SelectionEmpty));

    public static string FactFunction => Get(nameof(FactFunction));

    public static string FactId => Get(nameof(FactId));

    public static string FactPins => Get(nameof(FactPins));

    public static string FactCategory => Get(nameof(FactCategory));


    public static string FactPartNo => Get(nameof(FactPartNo));

    public static string FactMaker => Get(nameof(FactMaker));

    public static string FactDescription => Get(nameof(FactDescription));

    public static string FactPieces => Get(nameof(FactPieces));

    public static string FactSource => Get(nameof(FactSource));

    public static string SourceProject => Get(nameof(SourceProject));

    public static string SourceBuiltIn => Get(nameof(SourceBuiltIn));

    public static string DesignFreePin => Get(nameof(DesignFreePin));

    public static string UiDeviceLocationsTitle => Get(nameof(UiDeviceLocationsTitle));

    public static string UiGoTo => Get(nameof(UiGoTo));

    public static string UiClose => Get(nameof(UiClose));

    public static string UiDeviceColon => Get(nameof(UiDeviceColon));

    public static string UiLocationsHelp => Get(nameof(UiLocationsHelp));

    public static string UiDescriptionColon => Get(nameof(UiDescriptionColon));

    public static string UiConnections => Get(nameof(UiConnections));

    public static string UiGoToWire => Get(nameof(UiGoToWire));

    public static string UiSymbols => Get(nameof(UiSymbols));

    public static string UiGoToSymbol => Get(nameof(UiGoToSymbol));

    public static string UiOk => Get(nameof(UiOk));

    public static string UiMoveInside => Get(nameof(UiMoveInside));

    public static string UiKeepOutside => Get(nameof(UiKeepOutside));

    public static string PageFrameOutside => Get(nameof(PageFrameOutside));

    public static string PageFrameOutsideTooBig => Get(nameof(PageFrameOutsideTooBig));

    public static string PageFrameUnknown => Get(nameof(PageFrameUnknown));

    public static string UiCancel => Get(nameof(UiCancel));

    public static string UiLocationsTitle => Get(nameof(UiLocationsTitle));

    public static string UiLocationCodeHint => Get(nameof(UiLocationCodeHint));

    public static string UiLocationNameHint => Get(nameof(UiLocationNameHint));

    public static string UiAdd => Get(nameof(UiAdd));

    public static string UiNewPageTitle => Get(nameof(UiNewPageTitle));

    public static string UiCreateAndNext => Get(nameof(UiCreateAndNext));

    public static string UiCreate => Get(nameof(UiCreate));

    public static string UiPageNumberColon => Get(nameof(UiPageNumberColon));

    public static string UiPageTypeColon => Get(nameof(UiPageTypeColon));

    public static string UiPageDescriptionHint => Get(nameof(UiPageDescriptionHint));

    public static string UiTemplateColon => Get(nameof(UiTemplateColon));

    public static string UiPagePropertiesTitle => Get(nameof(UiPagePropertiesTitle));

    public static string UiGeneral => Get(nameof(UiGeneral));

    public static string UiTypeColon => Get(nameof(UiTypeColon));

    public static string UiOrientationColon => Get(nameof(UiOrientationColon));

    public static string UiDimensionsColon => Get(nameof(UiDimensionsColon));

    public static string UiZoneGridColon => Get(nameof(UiZoneGridColon));

    public static string UiTitleBlock => Get(nameof(UiTitleBlock));

    public static string UiDefaults => Get(nameof(UiDefaults));

    public static string UiWireCsaColon => Get(nameof(UiWireCsaColon));

    public static string UiWireColourColon => Get(nameof(UiWireColourColon));

    public static string UiInfo => Get(nameof(UiInfo));

    public static string UiSymbolsPlacedColon => Get(nameof(UiSymbolsPlacedColon));

    public static string UiWireDrawingsColon => Get(nameof(UiWireDrawingsColon));

    public static string UiTotalSheetItemsColon => Get(nameof(UiTotalSheetItemsColon));

    public static string UiProjectPropertiesTitle => Get(nameof(UiProjectPropertiesTitle));

    public static string UiProjectNameColon => Get(nameof(UiProjectNameColon));

    public static string UiAuthorColon => Get(nameof(UiAuthorColon));

    public static string UiProjectNumberColon => Get(nameof(UiProjectNumberColon));

    public static string UiCustomerColon => Get(nameof(UiCustomerColon));

    public static string UiCompanyColon => Get(nameof(UiCompanyColon));

    public static string UiVehicleColon => Get(nameof(UiVehicleColon));

    public static string UiApprovedByColon => Get(nameof(UiApprovedByColon));

    public static string UiCreatedAtColon => Get(nameof(UiCreatedAtColon));

    public static string UiCustomVariables => Get(nameof(UiCustomVariables));

    public static string UiAddVariable => Get(nameof(UiAddVariable));

    public static string UiVariableName => Get(nameof(UiVariableName));

    public static string UiValue => Get(nameof(UiValue));

    public static string UiRevisions => Get(nameof(UiRevisions));

    public static string UiStatistics => Get(nameof(UiStatistics));

    public static string UiPagesColon => Get(nameof(UiPagesColon));

    public static string UiDevicesColon => Get(nameof(UiDevicesColon));

    public static string UiWiresColon => Get(nameof(UiWiresColon));

    public static string UiCablesColon => Get(nameof(UiCablesColon));

    public static string UiHarnessesColon => Get(nameof(UiHarnessesColon));

    public static string UiDropHint => Get(nameof(UiDropHint));

    public static string UiWireColoursTitle => Get(nameof(UiWireColoursTitle));

    public static string UiPresetColon => Get(nameof(UiPresetColon));

    public static string UiApplyPreset => Get(nameof(UiApplyPreset));

    public static string UiColourCodeHint => Get(nameof(UiColourCodeHint));

    public static string UiColourNameHint => Get(nameof(UiColourNameHint));

    public static string ErrLocationCodeEmpty => Get(nameof(ErrLocationCodeEmpty));

    public static string ErrLocationExists => Get(nameof(ErrLocationExists));

    public static string ErrPresetMissing => Get(nameof(ErrPresetMissing));

    public static string ErrColourCodeEmpty => Get(nameof(ErrColourCodeEmpty));

    public static string ErrColourHex => Get(nameof(ErrColourHex));

    public static string DuplicateDeviceDone => Get(nameof(DuplicateDeviceDone));

    public static string LibraryReloaded => Get(nameof(LibraryReloaded));

    public static string LibraryReloadFailed => Get(nameof(LibraryReloadFailed));

    public static string UnknownLibraryId => Get(nameof(UnknownLibraryId));

    public static string ChangePartChooseTitle => Get(nameof(ChangePartChooseTitle));

    public static string ChangePartChooseNote => Get(nameof(ChangePartChooseNote));

    public static string ChangePartChooseAnother => Get(nameof(ChangePartChooseAnother));

    // The Properties column's sections (D-72, moved from the App with CR-12).
    public static string DeviceColumnValue => Get(nameof(DeviceColumnValue));

    public static string PropertiesAlign => Get(nameof(PropertiesAlign));

    public static string PropertiesBold => Get(nameof(PropertiesBold));

    public static string PropertiesCountArrow => Get(nameof(PropertiesCountArrow));

    public static string PropertiesCountArrows => Get(nameof(PropertiesCountArrows));

    public static string PropertiesCountDevice => Get(nameof(PropertiesCountDevice));

    public static string PropertiesCountDevices => Get(nameof(PropertiesCountDevices));

    public static string PropertiesCountGraphic => Get(nameof(PropertiesCountGraphic));

    public static string PropertiesCountGraphics => Get(nameof(PropertiesCountGraphics));

    public static string PropertiesCountLabel => Get(nameof(PropertiesCountLabel));

    public static string PropertiesCountLabels => Get(nameof(PropertiesCountLabels));

    public static string PropertiesCountSymbol => Get(nameof(PropertiesCountSymbol));

    public static string PropertiesCountSymbols => Get(nameof(PropertiesCountSymbols));

    public static string PropertiesCountText => Get(nameof(PropertiesCountText));

    public static string PropertiesCountTexts => Get(nameof(PropertiesCountTexts));

    public static string PropertiesCountWire => Get(nameof(PropertiesCountWire));

    public static string PropertiesCountWires => Get(nameof(PropertiesCountWires));

    public static string PropertiesDash => Get(nameof(PropertiesDash));

    public static string PropertiesDevice => Get(nameof(PropertiesDevice));

    public static string PropertiesDirectionDown => Get(nameof(PropertiesDirectionDown));

    public static string PropertiesDirectionLeft => Get(nameof(PropertiesDirectionLeft));

    public static string PropertiesDirectionRight => Get(nameof(PropertiesDirectionRight));

    public static string PropertiesDirectionUp => Get(nameof(PropertiesDirectionUp));

    public static string PropertiesFill => Get(nameof(PropertiesFill));

    public static string PropertiesFrame => Get(nameof(PropertiesFrame));

    public static string PropertiesGraphic => Get(nameof(PropertiesGraphic));

    public static string PropertiesHeight => Get(nameof(PropertiesHeight));

    public static string PropertiesItalic => Get(nameof(PropertiesItalic));

    public static string PropertiesLabel => Get(nameof(PropertiesLabel));

    public static string PropertiesLineWidth => Get(nameof(PropertiesLineWidth));

    public static string PropertiesNet => Get(nameof(PropertiesNet));

    public static string PropertiesOffSheet => Get(nameof(PropertiesOffSheet));

    public static string PropertiesOffSheetDirection => Get(nameof(PropertiesOffSheetDirection));

    public static string PropertiesOffSheetOther => Get(nameof(PropertiesOffSheetOther));

    public static string PropertiesPage => Get(nameof(PropertiesPage));

    public static string PropertiesRoutingAuto => Get(nameof(PropertiesRoutingAuto));

    public static string PropertiesRoutingManual => Get(nameof(PropertiesRoutingManual));

    public static string PropertiesShapeKind => Get(nameof(PropertiesShapeKind));

    public static string PageNumberInUse => Get(nameof(PageNumberInUse));

    public static string PageNumberWhole => Get(nameof(PageNumberWhole));

    public static string PageFieldTooSmall => Get(nameof(PageFieldTooSmall));

    public static string PageFieldsKept => Get(nameof(PageFieldsKept));

    public static string PageFieldsKeptHint => Get(nameof(PageFieldsKeptHint));

    public static string PageProjectProperties => Get(nameof(PageProjectProperties));

    public static string PageFrameChange => Get(nameof(PageFrameChange));

    public static string PageFrameOpen => Get(nameof(PageFrameOpen));

    public static string PageTypeField => Get(nameof(PageTypeField));

    public static string PagePaperSummary => Get(nameof(PagePaperSummary));

    public static string PageLandscape => Get(nameof(PageLandscape));

    public static string PagePortrait => Get(nameof(PagePortrait));

    public static string PageValuesTitle => Get(nameof(PageValuesTitle));

    public static string PageValuesFrom => Get(nameof(PageValuesFrom));

    public static string PageValuesLink => Get(nameof(PageValuesLink));

    public static string PageValuesNoneTaken => Get(nameof(PageValuesNoneTaken));

    public static string PageValuesAllSame => Get(nameof(PageValuesAllSame));

    public static string PageValueOfProject => Get(nameof(PageValueOfProject));

    public static string PageValueEmpty => Get(nameof(PageValueEmpty));

    public static string UndoApplyPageValues => Get(nameof(UndoApplyPageValues));

    public static string PropertiesSheet => Get(nameof(PropertiesSheet));

    public static string PropertiesSheetNumber => Get(nameof(PropertiesSheetNumber));

    public static string PropertiesPlotFrame => Get(nameof(PropertiesPlotFrame));

    public static string PropertiesSheetTitle => Get(nameof(PropertiesSheetTitle));

    public static string PropertiesSignal => PropertiesWireSignal;

    public static string PropertiesSpliceDetail => Get(nameof(PropertiesSpliceDetail));

    public static string PropertiesSpliceWires => Get(nameof(PropertiesSpliceWires));

    public static string PropertiesStroke => Get(nameof(PropertiesStroke));

    public static string PropertiesSymbol => Get(nameof(PropertiesSymbol));

    public static string PropertiesSymbolDevice => Get(nameof(PropertiesSymbolDevice));

    public static string PropertiesSymbolMirrored => Get(nameof(PropertiesSymbolMirrored));

    public static string PropertiesSymbolRotation => Get(nameof(PropertiesSymbolRotation));

    public static string PropertiesSymbolVariant => Get(nameof(PropertiesSymbolVariant));

    public static string PropertiesText => Get(nameof(PropertiesText));

    public static string PropertiesVariantGenerated => Get(nameof(PropertiesVariantGenerated));

    public static string PropertiesWire => Get(nameof(PropertiesWire));

    public static string PropertiesWireColor => Get(nameof(PropertiesWireColor));

    public static string PropertiesWireCsa => Get(nameof(PropertiesWireCsa));

    public static string PropertiesWireFrom => Get(nameof(PropertiesWireFrom));

    public static string PropertiesWireNumber => Get(nameof(PropertiesWireNumber));

    public static string PropertiesWireNumberLocked => Get(nameof(PropertiesWireNumberLocked));

    public static string PropertiesWireRouting => Get(nameof(PropertiesWireRouting));

    public static string PropertiesWireSegments => Get(nameof(PropertiesWireSegments));

    public static string PropertiesWireSignal => Get(nameof(PropertiesWireSignal));

    public static string PropertiesWireTo => Get(nameof(PropertiesWireTo));

    public static string PropertiesWireTwist => Get(nameof(PropertiesWireTwist));

    public static string PropertiesWireType => Get(nameof(PropertiesWireType));

    public static string DeviceAssignCommercialPart => Get(nameof(DeviceAssignCommercialPart));

    public static string DeviceChangePart => Get(nameof(DeviceChangePart));

    public static string TableFilterHint => Get(nameof(TableFilterHint));

    public static string TableGroupByLocation => Get(nameof(TableGroupByLocation));

    public static string TableColumns => Get(nameof(TableColumns));

    public static string LinksPage => Get(nameof(LinksPage));

    public static string LinksColumnPin => Get(nameof(LinksColumnPin));

    public static string LinksColumnWire => Get(nameof(LinksColumnWire));

    public static string LinksColumnSize => Get(nameof(LinksColumnSize));

    public static string LinksColumnColour => Get(nameof(LinksColumnColour));

    public static string LinksColumnTo => Get(nameof(LinksColumnTo));

    public static string LinksColumnPage => Get(nameof(LinksColumnPage));

    public static string LinksColumnZone => Get(nameof(LinksColumnZone));

    public static string LinksColumnRole => Get(nameof(LinksColumnRole));

    public static string PropertiesWireEnds => Get(nameof(PropertiesWireEnds));

    // New device (D-74, moved from the App with CR-12).
    public static string NewDeviceTitle => Get(nameof(NewDeviceTitle));

    public static string NewDeviceTag => Get(nameof(NewDeviceTag));

    public static string NewDeviceLocation => Get(nameof(NewDeviceLocation));

    public static string NewDeviceDescription => Get(nameof(NewDeviceDescription));

    public static string NewDevicePinCount => Get(nameof(NewDevicePinCount));

    public static string NewDeviceCreate => Get(nameof(NewDeviceCreate));

    public static string NewDeviceCancel => Get(nameof(NewDeviceCancel));

    public static string NewDeviceTemporaryTwoPin => Get(nameof(NewDeviceTemporaryTwoPin));

    public static string NewDeviceTemporaryDevice => Get(nameof(NewDeviceTemporaryDevice));

    public static string NewDeviceTagTaken => Get(nameof(NewDeviceTagTaken));

    public static string NewDevicePinCountInvalid => Get(nameof(NewDevicePinCountInvalid));

    public static string NewDeviceLocationNone => Get(nameof(NewDeviceLocationNone));

    public static string NewDevicePart => Get(nameof(NewDevicePart));

    public static string NewDeviceNoPart => Get(nameof(NewDeviceNoPart));

    public static string NewDeviceChoosePart => Get(nameof(NewDeviceChoosePart));

    public static string NewDeviceChooseTitle => Get(nameof(NewDeviceChooseTitle));

    public static string NewDeviceChooseNote => Get(nameof(NewDeviceChooseNote));

    public static string CatalogChoose => Get(nameof(CatalogChoose));

    // Properties: values and messages (review of CR-12).
    public static string PropInvalidPartId => Get(nameof(PropInvalidPartId));

    public static string PropNoDeviceWithTag => Get(nameof(PropNoDeviceWithTag));

    public static string PropOwnParent => Get(nameof(PropOwnParent));

    public static string PropInvalidCoordinate => Get(nameof(PropInvalidCoordinate));

    public static string PropInvalidHeight => Get(nameof(PropInvalidHeight));

    public static string PropInvalidWidth => Get(nameof(PropInvalidWidth));

    public static string PropInvalidChoice => Get(nameof(PropInvalidChoice));

    public static string PropInvalidRotation => Get(nameof(PropInvalidRotation));

    public static string PropSignalEmpty => Get(nameof(PropSignalEmpty));

    public static string PropInvalidColor => Get(nameof(PropInvalidColor));

    public static string PropWireNeedsNumber => Get(nameof(PropWireNeedsNumber));

    public static string PropWireNeedsColor => Get(nameof(PropWireNeedsColor));

    public static string PropInvalidCsa => Get(nameof(PropInvalidCsa));

    public static string PropLabelOnWire => Get(nameof(PropLabelOnWire));

    public static string PropLabelDetached => Get(nameof(PropLabelDetached));

    public static string PropNone => Get(nameof(PropNone));

    public static string PropAlignLeft => Get(nameof(PropAlignLeft));

    public static string PropAlignCenter => Get(nameof(PropAlignCenter));

    public static string PropAlignRight => Get(nameof(PropAlignRight));

    public static string PropDashSolid => Get(nameof(PropDashSolid));

    public static string PropDashDash => Get(nameof(PropDashDash));

    public static string PropDashDot => Get(nameof(PropDashDot));

    public static string PropDashDashDot => Get(nameof(PropDashDashDot));

    public static string PropShapeRectangle => Get(nameof(PropShapeRectangle));

    public static string PropShapeCircle => Get(nameof(PropShapeCircle));

    public static string PropShapeEllipse => Get(nameof(PropShapeEllipse));

    public static string PropShapeLine => Get(nameof(PropShapeLine));

    public static string PropShapePolyline => Get(nameof(PropShapePolyline));

    public static string PropShapeArc => Get(nameof(PropShapeArc));

    public static string PropShapePath => Get(nameof(PropShapePath));

    public static string PropShapeText => Get(nameof(PropShapeText));

    public static string WireType => Get(nameof(WireType));

    public static string WireLocked => Get(nameof(WireLocked));

    public static string WireFilterTip => Get(nameof(WireFilterTip));

    public static string WireNumberTaken => Get(nameof(WireNumberTaken));

    public static string WireColourUnknown => Get(nameof(WireColourUnknown));

    public static string WireLockedInvalid => Get(nameof(WireLockedInvalid));

    public static string WireCellReadOnly => Get(nameof(WireCellReadOnly));

    public static string WireEditFailed => Get(nameof(WireEditFailed));

    public static string WireEditFailedMore => Get(nameof(WireEditFailedMore));

    public static string WireRowError => Get(nameof(WireRowError));

    public static string WireFillHint => Get(nameof(WireFillHint));

    public static string WireShownCount => Get(nameof(WireShownCount));

    public static string BomTitle => Get(nameof(BomTitle));

    public static string TableExport => Get(nameof(TableExport));

    public static string TableExportTip => Get(nameof(TableExportTip));

    public static string BomShownCount => Get(nameof(BomShownCount));

    public static string BomSelectHint => Get(nameof(BomSelectHint));

    public static string RenumberTitle => Get(nameof(RenumberTitle));

    public static string RenumberWires => Get(nameof(RenumberWires));

    public static string RenumberAll => Get(nameof(RenumberAll));

    public static string RenumberSelected => Get(nameof(RenumberSelected));

    public static string RenumberPage => Get(nameof(RenumberPage));

    public static string RenumberStart => Get(nameof(RenumberStart));

    public static string RenumberStep => Get(nameof(RenumberStep));

    public static string RenumberPrefix => Get(nameof(RenumberPrefix));

    public static string RenumberOrder => Get(nameof(RenumberOrder));

    public static string RenumberByPosition => Get(nameof(RenumberByPosition));

    public static string RenumberBySignal => Get(nameof(RenumberBySignal));

    public static string RenumberSkipLocked => Get(nameof(RenumberSkipLocked));

    public static string RenumberPreview => Get(nameof(RenumberPreview));

    public static string RenumberMore => Get(nameof(RenumberMore));

    public static string RenumberNothing => Get(nameof(RenumberNothing));

    public static string RenumberLockedKept => Get(nameof(RenumberLockedKept));

    public static string RenumberRun => Get(nameof(RenumberRun));

    public static string RenumberCancel => Get(nameof(RenumberCancel));

    public static string RenumberInvalid => Get(nameof(RenumberInvalid));

    public static string RenumberDone => Get(nameof(RenumberDone));

    public static string RenumberFailed => Get(nameof(RenumberFailed));

    public static string LockAllQuestion => Get(nameof(LockAllQuestion));

    public static string LockDone => Get(nameof(LockDone));

    public static string UnlockDone => Get(nameof(UnlockDone));

    public static string LockNoWires => Get(nameof(LockNoWires));

    public static string SelectAllNothing => Get(nameof(SelectAllNothing));

    public static string SelFilterPrompt => Get(nameof(SelFilterPrompt));

    public static string FilterSymbols => Get(nameof(FilterSymbols));

    public static string FilterWires => Get(nameof(FilterWires));

    public static string FilterLabels => Get(nameof(FilterLabels));

    public static string FilterTexts => Get(nameof(FilterTexts));

    public static string FilterGraphics => Get(nameof(FilterGraphics));

    public static string FilterAllOn => Get(nameof(FilterAllOn));

    public static string FilterAll => Get(nameof(FilterAll));

    public static string FilterSome => Get(nameof(FilterSome));

    public static string FilterNone => Get(nameof(FilterNone));

    public static string ShieldPrompt => Get(nameof(ShieldPrompt));

    public static string ShieldDone => Get(nameof(ShieldDone));

    public static string ShieldRemoved => Get(nameof(ShieldRemoved));

    public static string SelectSymbolsFirst => Get(nameof(SelectSymbolsFirst));

    public static string SelectTextsFirst => Get(nameof(SelectTextsFirst));

    public static string EditTextPrompt => Get(nameof(EditTextPrompt));

    public static string EditSignalPrompt => Get(nameof(EditSignalPrompt));

    public static string EditTextNothing => Get(nameof(EditTextNothing));

    public static string XrefsShown => Get(nameof(XrefsShown));

    public static string XrefsHidden => Get(nameof(XrefsHidden));

    public static string AlignLeftName => Get(nameof(AlignLeftName));

    public static string AlignCentreName => Get(nameof(AlignCentreName));

    public static string AlignRightName => Get(nameof(AlignRightName));

    public static string FormatTextsFirst => Get(nameof(FormatTextsFirst));

    public static string MatchSelectFirst => Get(nameof(MatchSelectFirst));

    public static string MatchPick => Get(nameof(MatchPick));

    public static string MatchKindDiffers => Get(nameof(MatchKindDiffers));

    public static string AddBendPick => Get(nameof(AddBendPick));

    public static string RemoveBendPick => Get(nameof(RemoveBendPick));

    public static string AddBendNothing => Get(nameof(AddBendNothing));

    public static string RemoveBendNothing => Get(nameof(RemoveBendNothing));

    public static string ContextAddBend => Get(nameof(ContextAddBend));

    public static string ContextRemoveBend => Get(nameof(ContextRemoveBend));

    public static string SettingsCanvasTitle => Get(nameof(SettingsCanvasTitle));

    public static string SettingsGridTitle => Get(nameof(SettingsGridTitle));

    public static string SettingsDrawingTitle => Get(nameof(SettingsDrawingTitle));

    public static string SettingsWireToolTitle => Get(nameof(SettingsWireToolTitle));

    public static string SettingsPlacementTitle => Get(nameof(SettingsPlacementTitle));

    public static string SettingSmoothZoom => Get(nameof(SettingSmoothZoom));

    public static string SettingCrosshair => Get(nameof(SettingCrosshair));

    public static string SettingHoverHighlight => Get(nameof(SettingHoverHighlight));

    public static string SettingGridStyle => Get(nameof(SettingGridStyle));

    public static string GridStyleDots => Get(nameof(GridStyleDots));

    public static string GridStyleLines => Get(nameof(GridStyleLines));

    public static string SettingDefaultGridStep => Get(nameof(SettingDefaultGridStep));

    public static string SettingSnapPin => Get(nameof(SettingSnapPin));

    public static string SettingSnapEndpoint => Get(nameof(SettingSnapEndpoint));

    public static string SettingSnapSegment => Get(nameof(SettingSnapSegment));

    public static string SettingSnapRadius => Get(nameof(SettingSnapRadius));

    public static string SettingGroundSymbol => Get(nameof(SettingGroundSymbol));

    public static string GroundChassis => Get(nameof(GroundChassis));

    public static string GroundEarth => Get(nameof(GroundEarth));

    public static string GroundSignal => Get(nameof(GroundSignal));

    public static string PropertiesGroundStyle => Get(nameof(PropertiesGroundStyle));

    public static string PropertiesGroundProject => Get(nameof(PropertiesGroundProject));

    /// <summary>The name of a ground style (DP-12).</summary>
    public static string GroundStyleName(string style) => style switch
    {
        Dcad.Core.Model.GroundStyle.Earth => GroundEarth,
        Dcad.Core.Model.GroundStyle.Signal => GroundSignal,
        _ => GroundChassis,
    };

    public static string PropertiesTexts => Get(nameof(PropertiesTexts));

    public static string TextTag => Get(nameof(TextTag));

    public static string TextValue => Get(nameof(TextValue));

    public static string TextDescription => Get(nameof(TextDescription));

    public static string TextPart => Get(nameof(TextPart));

    public static string TextManufacturer => Get(nameof(TextManufacturer));

    public static string TextLocation => Get(nameof(TextLocation));

    public static string TextPinNumbers => Get(nameof(TextPinNumbers));

    public static string TextPinNames => Get(nameof(TextPinNames));

    public static string ContextTurnText => Get(nameof(ContextTurnText));

    public static string SettingTextHeightDefault => Get(nameof(SettingTextHeightDefault));

    public static string SettingTagHeight => Get(nameof(SettingTagHeight));

    public static string SettingPropertyHeight => Get(nameof(SettingPropertyHeight));

    public static string SettingPinNumberHeight => Get(nameof(SettingPinNumberHeight));

    public static string SettingPinNameHeight => Get(nameof(SettingPinNameHeight));

    public static string ContextTextStyle => Get(nameof(ContextTextStyle));

    public static string UndoTextStyle => Get(nameof(UndoTextStyle));

    public static string TextStyleTitle => Get(nameof(TextStyleTitle));

    public static string TextStyleHeight => Get(nameof(TextStyleHeight));

    public static string TextStyleHeightDefault => Get(nameof(TextStyleHeightDefault));

    public static string TextStyleFont => Get(nameof(TextStyleFont));

    public static string TextStyleColorDefault => Get(nameof(TextStyleColorDefault));

    public static string TextStyleRotation => Get(nameof(TextStyleRotation));

    public static string TextStyleBold => Get(nameof(TextStyleBold));

    public static string TextStyleItalic => Get(nameof(TextStyleItalic));

    public static string TextStyleBadHeight => Get(nameof(TextStyleBadHeight));

    public static string UnitsUseForNewProjects => Get(nameof(UnitsUseForNewProjects));

    public static string NewDeviceOrTemporary => Get(nameof(NewDeviceOrTemporary));

    public static string NewDeviceMadeOf => Get(nameof(NewDeviceMadeOf));

    public static string LocationsAbout => Get(nameof(LocationsAbout));

    public static string LocationsColumnCode => Get(nameof(LocationsColumnCode));

    public static string LocationsColumnName => Get(nameof(LocationsColumnName));

    public static string LocationsColumnDevices => Get(nameof(LocationsColumnDevices));

    public static string LocationsEditHint => Get(nameof(LocationsEditHint));

    public static string LocationsMoveTo => Get(nameof(LocationsMoveTo));

    public static string LocationsRemove => Get(nameof(LocationsRemove));

    public static string LocationsUseForNewProjects => Get(nameof(LocationsUseForNewProjects));

    public static string LocationsAddDefaults => Get(nameof(LocationsAddDefaults));

    public static string LocationsSavedDefault => Get(nameof(LocationsSavedDefault));

    public static string LocationsNothingMissing => Get(nameof(LocationsNothingMissing));

    public static string UndoRemoveLocation => Get(nameof(UndoRemoveLocation));

    public static string UndoAddDefaultLocations => Get(nameof(UndoAddDefaultLocations));

    public static string SettingsUnitsTitle => Get(nameof(SettingsUnitsTitle));

    public static string SettingWireSize => Get(nameof(SettingWireSize));

    public static string UnitAuto => Get(nameof(UnitAuto));

    public static string TextPropsSource => Get(nameof(TextPropsSource));

    public static string TextSourceOwn => Get(nameof(TextSourceOwn));

    public static string TextSourcePart => Get(nameof(TextSourcePart));

    public static string TextSourceProject => Get(nameof(TextSourceProject));

    public static string TextSourceDefault => Get(nameof(TextSourceDefault));

    public static string TextPropsContentHint => Get(nameof(TextPropsContentHint));

    public static string TextPropsTypography => Get(nameof(TextPropsTypography));

    public static string TextPropsPlacement => Get(nameof(TextPropsPlacement));

    public static string TextPropsAppearance => Get(nameof(TextPropsAppearance));

    public static string TextPropsScope => Get(nameof(TextPropsScope));

    public static string TextPropsOffsetX => Get(nameof(TextPropsOffsetX));

    public static string TextPropsOffsetY => Get(nameof(TextPropsOffsetY));

    public static string TextPropsOffsetHint => Get(nameof(TextPropsOffsetHint));

    public static string TextPropsBadOffset => Get(nameof(TextPropsBadOffset));

    public static string TextPropsFrame => Get(nameof(TextPropsFrame));

    public static string TextPropsMask => Get(nameof(TextPropsMask));

    public static string TextPropsFontDefault => Get(nameof(TextPropsFontDefault));

    public static string TextPropsReset => Get(nameof(TextPropsReset));

    public static string TextPropsApply => Get(nameof(TextPropsApply));

    public static string TextScopeText => Get(nameof(TextScopeText));

    public static string TextScopeSymbol => Get(nameof(TextScopeSymbol));

    public static string TextScopePage => Get(nameof(TextScopePage));

    public static string TextScopeProject => Get(nameof(TextScopeProject));

    public static string TextScopeTextHint => Get(nameof(TextScopeTextHint));

    public static string TextScopeSymbolHint => Get(nameof(TextScopeSymbolHint));

    public static string TextScopePageHint => Get(nameof(TextScopePageHint));

    public static string TextScopeProjectHint => Get(nameof(TextScopeProjectHint));

    public static string TextKindTag => Get(nameof(TextKindTag));

    public static string TextKindProperty => Get(nameof(TextKindProperty));

    public static string TextKindPinNumber => Get(nameof(TextKindPinNumber));

    public static string TextKindPinName => Get(nameof(TextKindPinName));

    public static string ContextHideText => Get(nameof(ContextHideText));

    public static string UndoTurnText => Get(nameof(UndoTurnText));

    public static string UndoHideText => Get(nameof(UndoHideText));

    public static string TextAtNothing => Get(nameof(TextAtNothing));

    public static string SettingPinNumbers => Get(nameof(SettingPinNumbers));

    public static string SettingWireNumbers => Get(nameof(SettingWireNumbers));

    public static string SettingWireColours => Get(nameof(SettingWireColours));

    public static string SettingCrossReferences => Get(nameof(SettingCrossReferences));

    public static string SettingProjectSettings => Get(nameof(SettingProjectSettings));

    public static string SettingProjectOnly => Get(nameof(SettingProjectOnly));

    public static string SettingWireContinuous => Get(nameof(SettingWireContinuous));

    public static string SettingWireChain => Get(nameof(SettingWireChain));

    public static string SettingSecondWire => Get(nameof(SettingSecondWire));

    public static string SecondWireAsk => Get(nameof(SecondWireAsk));

    public static string SecondWireAllow => Get(nameof(SecondWireAllow));

    public static string SecondWireSplice => Get(nameof(SecondWireSplice));

    public static string SettingAutoConnect => Get(nameof(SettingAutoConnect));

    public static string SettingInsertIntoWire => Get(nameof(SettingInsertIntoWire));

    public static string SettingRepeatPlacement => Get(nameof(SettingRepeatPlacement));

    public static string SettingPlaceRemaining => Get(nameof(SettingPlaceRemaining));

    public static string SettingPropertiesAfterPlacing => Get(nameof(SettingPropertiesAfterPlacing));

    public static string SymbolLockedTip => Get(nameof(SymbolLockedTip));

    public static string FindResultsTitle => Get(nameof(FindResultsTitle));

    public static string FindResultsEmpty => Get(nameof(FindResultsEmpty));

    public static string FindResultsSummary => Get(nameof(FindResultsSummary));

    public static string ReplaceTitle => Get(nameof(ReplaceTitle));

    public static string ReplaceFind => Get(nameof(ReplaceFind));

    public static string ReplaceWith => Get(nameof(ReplaceWith));

    public static string ReplaceScopeProject => Get(nameof(ReplaceScopeProject));

    public static string ReplaceScopePage => Get(nameof(ReplaceScopePage));

    public static string ReplaceMatchCase => Get(nameof(ReplaceMatchCase));

    public static string ReplaceSelected => Get(nameof(ReplaceSelected));

    public static string ReplaceMatchCount => Get(nameof(ReplaceMatchCount));

    public static string ReplaceNothingTicked => Get(nameof(ReplaceNothingTicked));

    public static string ReplaceDone => Get(nameof(ReplaceDone));

    public static string PasteMultipleTitle => Get(nameof(PasteMultipleTitle));

    public static string PasteMultipleCount => Get(nameof(PasteMultipleCount));

    public static string PasteMultiplePreview => Get(nameof(PasteMultiplePreview));

    public static string PasteMultiplePaste => Get(nameof(PasteMultiplePaste));

    public static string CopyFirst => Get(nameof(CopyFirst));

    public static string PasteMultiplePrompt => Get(nameof(PasteMultiplePrompt));

    public static string WireDrawingRemoved => Get(nameof(WireDrawingRemoved));

    public static string WireNotDrawn => Get(nameof(WireNotDrawn));

    public static string WireDrawn => Get(nameof(WireDrawn));

    public static string PinWiredNotDrawn => Get(nameof(PinWiredNotDrawn));

    public static string MsgCancelled => Get(nameof(MsgCancelled));

    public static string MsgNeedProject => Get(nameof(MsgNeedProject));

    public static string MsgStartWireOnPin => Get(nameof(MsgStartWireOnPin));

    public static string MsgSelectItems => Get(nameof(MsgSelectItems));

    public static string MsgPlaceDeviceFirst => Get(nameof(MsgPlaceDeviceFirst));

    public static string PromptFind => Get(nameof(PromptFind));

    public static string MsgNothingSelected => Get(nameof(MsgNothingSelected));

    public static string MsgSelectTwoSymbols => Get(nameof(MsgSelectTwoSymbols));

    public static string PromptStartNumber => Get(nameof(PromptStartNumber));

    public static string MsgBadStartNumber => Get(nameof(MsgBadStartNumber));

    public static string PromptGoToPage => Get(nameof(PromptGoToPage));

    public static string MsgPageNotFound => Get(nameof(MsgPageNotFound));

    public static string MsgFindCount => Get(nameof(MsgFindCount));

    public static string MsgAndMore => Get(nameof(MsgAndMore));

    public static string MsgReplaceNone => Get(nameof(MsgReplaceNone));

    public static string MsgSelectASymbol => Get(nameof(MsgSelectASymbol));

    public static string MsgPasteMultipleBad => Get(nameof(MsgPasteMultipleBad));

    public static string MsgUnknownOption => Get(nameof(MsgUnknownOption));

    public static string MsgNoDeviceTag => Get(nameof(MsgNoDeviceTag));

    public static string GroundNewPoint => Get(nameof(GroundNewPoint));

    public static string GroundWhichPoint => Get(nameof(GroundWhichPoint));

    public static string GroundMovedTo => Get(nameof(GroundMovedTo));

    public static string GroundSymbolCount => Get(nameof(GroundSymbolCount));

    public static string GroundInUse => Get(nameof(GroundInUse));

    public static string GroundClickToPlace => Get(nameof(GroundClickToPlace));

    public static string MsgClickToPlace => Get(nameof(MsgClickToPlace));

    public static string MsgExpectedTagPortPin => Get(nameof(MsgExpectedTagPortPin));

    public static string PromptOffSheetOtherEnd => Get(nameof(PromptOffSheetOtherEnd));

    public static string MsgOffSheetStart => Get(nameof(MsgOffSheetStart));

    public static string MsgSelectOneDevice => Get(nameof(MsgSelectOneDevice));

    public static string MsgWireExists => Get(nameof(MsgWireExists));

    public static string PromptWireColour => Get(nameof(PromptWireColour));

    public static string PromptNextWireNumber => Get(nameof(PromptNextWireNumber));

    public static string MsgOnlyPage => Get(nameof(MsgOnlyPage));

    public static string MsgNoBack => Get(nameof(MsgNoBack));

    public static string MsgNoForward => Get(nameof(MsgNoForward));

    public static string MsgSelectDeviceOrSymbol => Get(nameof(MsgSelectDeviceOrSymbol));

    public static string MsgNoOtherSymbols => Get(nameof(MsgNoOtherSymbols));

    public static string MsgSelectSymbolOrWire => Get(nameof(MsgSelectSymbolOrWire));

    public static string MsgSelectOffSheetWire => Get(nameof(MsgSelectOffSheetWire));

    public static string MsgNoCounterpart => Get(nameof(MsgNoCounterpart));

    public static string MsgDrcRules => Get(nameof(MsgDrcRules));

    public static string MsgNoDangling => Get(nameof(MsgNoDangling));

    public static string MsgDanglingFound => Get(nameof(MsgDanglingFound));

    public static string MsgSelectOneWireFirst => Get(nameof(MsgSelectOneWireFirst));

    public static string MsgPartUnknown => Get(nameof(MsgPartUnknown));

    public static string MsgWireNotDrawnHere => Get(nameof(MsgWireNotDrawnHere));

    public static string PromptSecondWire => Get(nameof(PromptSecondWire));

    public static string MsgUnknownColour => Get(nameof(MsgUnknownColour));

    public static string MsgPasteFailed => Get(nameof(MsgPasteFailed));

    public static string MsgPasteFailedMore => Get(nameof(MsgPasteFailedMore));

    public static string TooltipWireNotElsewhere => Get(nameof(TooltipWireNotElsewhere));

    public static string UndoPasteDevices => Get(nameof(UndoPasteDevices));

    public static string UndoDeleteDevices => Get(nameof(UndoDeleteDevices));

    public static string UndoEdit => Get(nameof(UndoEdit));

    public static string UndoDuplicatePage => Get(nameof(UndoDuplicatePage));

    public static string UndoPlace => Get(nameof(UndoPlace));

    public static string UndoInsertSplice => Get(nameof(UndoInsertSplice));

    public static string UndoReplace => Get(nameof(UndoReplace));

    public static string UndoResetTexts => Get(nameof(UndoResetTexts));

    public static string UndoMirrorTopBottom => Get(nameof(UndoMirrorTopBottom));

    public static string UndoDelete => Get(nameof(UndoDelete));

    public static string UndoWireViaSplice => Get(nameof(UndoWireViaSplice));

    public static string UndoLockPosition => Get(nameof(UndoLockPosition));

    public static string UndoUnlockPosition => Get(nameof(UndoUnlockPosition));

    public static string UndoFrame => Get(nameof(UndoFrame));

    public static string UndoBold => Get(nameof(UndoBold));

    public static string UndoTextHeight => Get(nameof(UndoTextHeight));

    public static string UndoTextAlign => Get(nameof(UndoTextAlign));

    public static string UndoAddBend => Get(nameof(UndoAddBend));

    public static string UndoRemoveBend => Get(nameof(UndoRemoveBend));

    public static string UndoMatchProperties => Get(nameof(UndoMatchProperties));

    public static string UndoApplyToNet => Get(nameof(UndoApplyToNet));

    public static string UndoSignalName => Get(nameof(UndoSignalName));

    public static string UndoTwist => Get(nameof(UndoTwist));

    public static string UndoUnshield => Get(nameof(UndoUnshield));

    public static string UndoShield => Get(nameof(UndoShield));

    public static string UndoDeleteWires => Get(nameof(UndoDeleteWires));

    public static string InPlaceTag => Get(nameof(InPlaceTag));

    public static string InPlaceDescription => Get(nameof(InPlaceDescription));

    public static string InPlaceWireNumber => Get(nameof(InPlaceWireNumber));

    public static string InPlaceEmpty => Get(nameof(InPlaceEmpty));

    public static string UndoPlaceIntoWire => Get(nameof(UndoPlaceIntoWire));

    public static string UndoConnectFacing => Get(nameof(UndoConnectFacing));

    public static string ChainOn => Get(nameof(ChainOn));

    public static string ChainOff => Get(nameof(ChainOff));

    public static string UndoDuplicateItems => Get(nameof(UndoDuplicateItems));

    public static string RetagTitle => Get(nameof(RetagTitle));

    public static string RetagDevices => Get(nameof(RetagDevices));

    public static string RetagSelected => Get(nameof(RetagSelected));

    public static string RetagThisPage => Get(nameof(RetagThisPage));

    public static string RetagProject => Get(nameof(RetagProject));

    public static string RetagOrderCaption => Get(nameof(RetagOrderCaption));

    public static string RetagLeftToRight => Get(nameof(RetagLeftToRight));

    public static string RetagTopToBottom => Get(nameof(RetagTopToBottom));

    public static string RetagStart => Get(nameof(RetagStart));

    public static string RetagCloseGaps => Get(nameof(RetagCloseGaps));

    public static string RetagRenumber => Get(nameof(RetagRenumber));

    public static string RetagBadStart => Get(nameof(RetagBadStart));

    public static string RetagNothing => Get(nameof(RetagNothing));

    public static string RetagDone => Get(nameof(RetagDone));

    public static string UndoRetag => Get(nameof(UndoRetag));

    public static string PlotFrameDialogTitle => Get(nameof(PlotFrameDialogTitle));

    public static string PlotFrameSearchHint => Get(nameof(PlotFrameSearchHint));

    public static string PlotFrameWhereProject => Get(nameof(PlotFrameWhereProject));

    public static string PlotFrameWhereLibrary => Get(nameof(PlotFrameWhereLibrary));

    public static string PlotFrameWhereShipped => Get(nameof(PlotFrameWhereShipped));

    public static string PlotFrameCurrent => Get(nameof(PlotFrameCurrent));

    public static string PlotFrameNewerInLibrary => Get(nameof(PlotFrameNewerInLibrary));

    public static string PlotFrameUsedBy => Get(nameof(PlotFrameUsedBy));

    public static string PlotFramePaperLine => Get(nameof(PlotFramePaperLine));

    public static string PlotFrameApplyTo => Get(nameof(PlotFrameApplyTo));

    public static string PlotFrameThisPage => Get(nameof(PlotFrameThisPage));

    public static string PlotFramePageRange => Get(nameof(PlotFramePageRange));

    public static string PlotFramePageRangeHint => Get(nameof(PlotFramePageRangeHint));

    public static string PlotFrameAllPages => Get(nameof(PlotFrameAllPages));

    public static string PlotFrameAlsoNewPages => Get(nameof(PlotFrameAlsoNewPages));

    public static string PlotFrameApply => Get(nameof(PlotFrameApply));

    public static string PlotFrameOutside => Get(nameof(PlotFrameOutside));

    public static string PlotFrameStayOutside => Get(nameof(PlotFrameStayOutside));

    public static string PlotFrameMoveInside => Get(nameof(PlotFrameMoveInside));

    public static string PlotFrameKeep => Get(nameof(PlotFrameKeep));

    public static string PlotFrameNothingToChange => Get(nameof(PlotFrameNothingToChange));

    public static string PlotFrameNoPages => Get(nameof(PlotFrameNoPages));

    public static string PlotFrameBadRange => Get(nameof(PlotFrameBadRange));

    public static string PlotFrameChooseOne => Get(nameof(PlotFrameChooseOne));

    public static string UndoPlotFrame => Get(nameof(UndoPlotFrame));

    public static string PlotFrameMore => Get(nameof(PlotFrameMore));

    public static string PlotFrameUnknownId => Get(nameof(PlotFrameUnknownId));

    public static string ContextPageProperties => Get(nameof(ContextPageProperties));

    public static string ContextChangePlotFrame => Get(nameof(ContextChangePlotFrame));

    public static string ContextDesignPlotFrame => Get(nameof(ContextDesignPlotFrame));

    public static string InsertTabPart => Get(nameof(InsertTabPart));

    public static string InsertTabSymbol => Get(nameof(InsertTabSymbol));

    public static string InsertPartPurpose => Get(nameof(InsertPartPurpose));

    public static string InsertSymbolPurpose => Get(nameof(InsertSymbolPurpose));

    public static string AssignPartTitle => Get(nameof(AssignPartTitle));

    public static string AssignPartNote => Get(nameof(AssignPartNote));

    public static string AssignPartSameKind => Get(nameof(AssignPartSameKind));

    public static string AssignPartDone => Get(nameof(AssignPartDone));

    public static string AssignPartNothing => Get(nameof(AssignPartNothing));

    public static string AssignPartLeft => Get(nameof(AssignPartLeft));

    public static string UndoAssignPart => Get(nameof(UndoAssignPart));

    public static string DevicesAddFunction => Get(nameof(DevicesAddFunction));

    public static string DevicesAddFunctionPrompt => Get(nameof(DevicesAddFunctionPrompt));

    public static string DevicesAddFunctionUnknown => Get(nameof(DevicesAddFunctionUnknown));

    public static string PropertiesTechnical => Get(nameof(PropertiesTechnical));

    public static string PropertiesFromPart => Get(nameof(PropertiesFromPart));

    public static string DeviceColumnParts => Get(nameof(DeviceColumnParts));

    public static string DevicesAssignPart => Get(nameof(DevicesAssignPart));

    public static string DeviceNoPartPill => Get(nameof(DeviceNoPartPill));

    private static string Get(string key) => Resources.GetString(key, CultureInfo.CurrentUICulture) ?? key;

    public static string IoListTitle => Get(nameof(IoListTitle));

    public static string TableSearch => Get(nameof(TableSearch));

    public static string ChipAll => Get(nameof(ChipAll));

    public static string ChipUsed => Get(nameof(ChipUsed));

    public static string ChipProblems => Get(nameof(ChipProblems));

    public static string IoCount => Get(nameof(IoCount));

    public static string IoHint => Get(nameof(IoHint));

    public static string IoEmpty => Get(nameof(IoEmpty));

    public static string IoLoadFound => Get(nameof(IoLoadFound));

    public static string IoCurrentFound => Get(nameof(IoCurrentFound));

    public static string IoTipOver => Get(nameof(IoTipOver));

    public static string IoTipFree => Get(nameof(IoTipFree));

    public static string IoTipNoCurrent => Get(nameof(IoTipNoCurrent));

    public static string IoTipOk => Get(nameof(IoTipOk));

    public static string IoUnknownLoad => Get(nameof(IoUnknownLoad));

    public static string IoInvalidCurrent => Get(nameof(IoInvalidCurrent));

    public static string PinoutTitle => Get(nameof(PinoutTitle));

    public static string PinoutControllers => Get(nameof(PinoutControllers));

    public static string PinoutUsage => Get(nameof(PinoutUsage));

    public static string PinoutConnector => Get(nameof(PinoutConnector));

    public static string PinoutHint => Get(nameof(PinoutHint));

    public static string ChipWired => Get(nameof(ChipWired));

    public static string ChipFree => Get(nameof(ChipFree));

    public static string NetworksTitle => Get(nameof(NetworksTitle));

    public static string NetworksList => Get(nameof(NetworksList));

    public static string NetworkNew => Get(nameof(NetworkNew));

    public static string NetworkDelete => Get(nameof(NetworkDelete));

    public static string NetworkSection => Get(nameof(NetworkSection));

    public static string NetworkName => Get(nameof(NetworkName));

    public static string NetworkKind => Get(nameof(NetworkKind));

    public static string NetworkBitrate => Get(nameof(NetworkBitrate));

    public static string NetworkDataBitrate => Get(nameof(NetworkDataBitrate));

    public static string NetworkMaxStub => Get(nameof(NetworkMaxStub));

    public static string NetworkMembers => Get(nameof(NetworkMembers));

    public static string NetworkMemberDevice => Get(nameof(NetworkMemberDevice));

    public static string NetworkHigh => Get(nameof(NetworkHigh));

    public static string NetworkLow => Get(nameof(NetworkLow));

    public static string NetworkTerminated => Get(nameof(NetworkTerminated));

    public static string NetworkRemove => Get(nameof(NetworkRemove));

    public static string NetworkPickDevice => Get(nameof(NetworkPickDevice));

    public static string NetworkAddMember => Get(nameof(NetworkAddMember));

    public static string NetworkChecks => Get(nameof(NetworkChecks));

    public static string NetworkChecksOk => Get(nameof(NetworkChecksOk));

    public static string NetworkIssueTermination => Get(nameof(NetworkIssueTermination));

    public static string NetworkIssueNoMembers => Get(nameof(NetworkIssueNoMembers));

    public static string NetworkIssuePin => Get(nameof(NetworkIssuePin));

    public static string NetworkIssueLin => Get(nameof(NetworkIssueLin));

    public static string NetworkSummary => Get(nameof(NetworkSummary));

    public static string NetworksEmpty => Get(nameof(NetworksEmpty));

    public static string NetworkInvalidNumber => Get(nameof(NetworkInvalidNumber));

    public static string NetworkNoBusPins => Get(nameof(NetworkNoBusPins));

    public static string TableLayoutDefault => Get(nameof(TableLayoutDefault));

    public static string SettingSignalNames => Get(nameof(SettingSignalNames));

    public static string RevisionNone => Get(nameof(RevisionNone));

    public static string RevisionIndex => Get(nameof(RevisionIndex));

    public static string RevisionDate => Get(nameof(RevisionDate));

    public static string RevisionAuthor => Get(nameof(RevisionAuthor));

    public static string RevisionText => Get(nameof(RevisionText));

    public static string RevisionBadDate => Get(nameof(RevisionBadDate));

    public static string SettingKeepWiresApart => Get(nameof(SettingKeepWiresApart));
}
