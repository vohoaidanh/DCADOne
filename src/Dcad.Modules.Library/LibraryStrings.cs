// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Resources;

namespace Dcad.Modules.Library;

/// <summary>The module's own UI strings: <c>Resources/LibraryStrings.resx</c> (en) and its vi satellite, read with
/// <see cref="CultureInfo.CurrentUICulture"/>.</summary>
public static class LibraryStrings
{
    private static readonly ResourceManager Resources = new("Dcad.Modules.Library.Resources.LibraryStrings", typeof(LibraryStrings).Assembly);

    /// <summary>The module's resources (the ribbon's labels are looked up in them per language).</summary>
    internal static ResourceManager ResourceManager => Resources;

    public static string ChannelAlso => Get(nameof(ChannelAlso));

    public static string ChannelsAlso => Get(nameof(ChannelsAlso));

    public static string ChannelAlsoTitle => Get(nameof(ChannelAlsoTitle));

    public static string ChannelAlsoTip => Get(nameof(ChannelAlsoTip));

    public static string ChannelsConnectors => Get(nameof(ChannelsConnectors));

    public static string ChannelsConnectorHint => Get(nameof(ChannelsConnectorHint));

    public static string ChannelPinsMissing => Get(nameof(ChannelPinsMissing));

    public static string ChannelsCountInvalid => Get(nameof(ChannelsCountInvalid));

    public static string ChannelsPinsInvalid => Get(nameof(ChannelsPinsInvalid));

    public static string ChannelsPinCount => Get(nameof(ChannelsPinCount));

    public static string ChannelsPinTaken => Get(nameof(ChannelsPinTaken));

    public static string ChannelsPreviewOne => Get(nameof(ChannelsPreviewOne));

    public static string ChannelsPreview => Get(nameof(ChannelsPreview));

    public static string ChannelsOtherPins => Get(nameof(ChannelsOtherPins));

    public static string ChannelsOtherPinsHint => Get(nameof(ChannelsOtherPinsHint));

    public static string ChannelsNone => Get(nameof(ChannelsNone));

    public static string ChannelsCount => Get(nameof(ChannelsCount));

    public static string ChannelsPicked => Get(nameof(ChannelsPicked));

    public static string ChannelsAdd => Get(nameof(ChannelsAdd));

    public static string ChannelType => Get(nameof(ChannelType));

    public static string ChannelCount => Get(nameof(ChannelCount));

    public static string ChannelFirstName => Get(nameof(ChannelFirstName));

    public static string ChannelFirstPin => Get(nameof(ChannelFirstPin));

    public static string ChannelName => Get(nameof(ChannelName));

    public static string ChannelPins => Get(nameof(ChannelPins));

    public static string ChannelsRemovePicked => Get(nameof(ChannelsRemovePicked));

    public static string ChannelsRemovePickedTip => Get(nameof(ChannelsRemovePickedTip));

    public static string ChannelsPickTip => Get(nameof(ChannelsPickTip));

    public static string PartToDoChannels => Get(nameof(PartToDoChannels));

    public static string PartStepKind => Get(nameof(PartStepKind));

    public static string PartStepPieces => Get(nameof(PartStepPieces));

    public static string PartStepNumber => Get(nameof(PartStepNumber));

    public static string StepNext => Get(nameof(StepNext));

    public static string StepBack => Get(nameof(StepBack));

    public static string NewPartOpenEditor => Get(nameof(NewPartOpenEditor));

    public static string PartKindSearch => Get(nameof(PartKindSearch));

    public static string PartCopyExisting => Get(nameof(PartCopyExisting));

    public static string PartToDoKind => Get(nameof(PartToDoKind));

    public static string PartToDoPins => Get(nameof(PartToDoPins));

    public static string PartToDoMaker => Get(nameof(PartToDoMaker));

    public static string PartToDoNumber => Get(nameof(PartToDoNumber));

    public static string PartPins => Get(nameof(PartPins));

    public static string PartPinsHint => Get(nameof(PartPinsHint));

    public static string PartValues => Get(nameof(PartValues));

    public static string PartNotNeeded => Get(nameof(PartNotNeeded));

    public static string PiecesHint => Get(nameof(PiecesHint));

    public static string PieceChangeDrawing => Get(nameof(PieceChangeDrawing));

    public static string PieceDrawNew => Get(nameof(PieceDrawNew));

    public static string PieceAdd => Get(nameof(PieceAdd));

    public static string PieceRemove => Get(nameof(PieceRemove));

    public static string PieceNoDrawing => Get(nameof(PieceNoDrawing));

    public static string PiecePinEmpty => Get(nameof(PiecePinEmpty));

    public static string PiecePinTwice => Get(nameof(PiecePinTwice));

    public static string PieceDrawingUnfinished => Get(nameof(PieceDrawingUnfinished));

    public static string PieceDrawingOther => Get(nameof(PieceDrawingOther));

    public static string SaveAndBackToPart => Get(nameof(SaveAndBackToPart));

    public static string ReadOnlySymbol => Get(nameof(ReadOnlySymbol));

    public static string PromptSelectSymbol => Get(nameof(PromptSelectSymbol));

    public static string ActionNewSymbol => Get(nameof(ActionNewSymbol));

    public static string NewSymbolTitle => Get(nameof(NewSymbolTitle));

    public static string NewSymbolWhat => Get(nameof(NewSymbolWhat));

    public static string NewSymbolSearch => Get(nameof(NewSymbolSearch));

    public static string NewSymbolStart => Get(nameof(NewSymbolStart));

    public static string NewSymbolOther => Get(nameof(NewSymbolOther));

    public static string NewSymbolPinCount => Get(nameof(NewSymbolPinCount));

    public static string NewSymbolChooseFile => Get(nameof(NewSymbolChooseFile));

    public static string NewSymbolFileHeight => Get(nameof(NewSymbolFileHeight));

    public static string NewSymbolName => Get(nameof(NewSymbolName));

    public static string NewSymbolNameHint => Get(nameof(NewSymbolNameHint));

    public static string NewSymbolDraw => Get(nameof(NewSymbolDraw));

    public static string SymbolStartSymbol => Get(nameof(SymbolStartSymbol));

    public static string SymbolStartBox => Get(nameof(SymbolStartBox));

    public static string SymbolStartBlank => Get(nameof(SymbolStartBlank));

    public static string SymbolStartFile => Get(nameof(SymbolStartFile));

    public static string SymbolToDoType => Get(nameof(SymbolToDoType));

    public static string SymbolToDoDrawing => Get(nameof(SymbolToDoDrawing));

    public static string SymbolToDoFile => Get(nameof(SymbolToDoFile));

    public static string SymbolToDoName => Get(nameof(SymbolToDoName));

    public static string SymbolPointsLine => Get(nameof(SymbolPointsLine));

    public static string TypeAnyPoints => Get(nameof(TypeAnyPoints));

    public static string TypePointCount => Get(nameof(TypePointCount));

    public static string FieldDrawsType => Get(nameof(FieldDrawsType));

    public static string FieldPoint => Get(nameof(FieldPoint));

    public static string FieldPointDirection => Get(nameof(FieldPointDirection));

    public static string PointPlaced => Get(nameof(PointPlaced));

    public static string PointMissing => Get(nameof(PointMissing));

    public static string PointOptional => Get(nameof(PointOptional));

    public static string PointExtra => Get(nameof(PointExtra));

    public static string PanePoints => Get(nameof(PanePoints));

    public static string PointsHint => Get(nameof(PointsHint));

    public static string PointsComplete => Get(nameof(PointsComplete));

    public static string PointsMissing => Get(nameof(PointsMissing));

    public static string PointsExtra => Get(nameof(PointsExtra));

    public static string ActionAddPoint => Get(nameof(ActionAddPoint));

    public static string SymbolKindLine => Get(nameof(SymbolKindLine));

    public static string SymbolSaved => Get(nameof(SymbolSaved));

    public static string SymbolTypeUsed => Get(nameof(SymbolTypeUsed));

    public static string CheckPointsMissing => Get(nameof(CheckPointsMissing));

    public static string CheckPointsExtra => Get(nameof(CheckPointsExtra));

    public static string CheckSymbolNoNeededPin => Get(nameof(CheckSymbolNoNeededPin));

    public static string PromptPoint => Get(nameof(PromptPoint));

    public static string PromptNoMorePoints => Get(nameof(PromptNoMorePoints));

    public static string RibGroupSymbol => Get(nameof(RibGroupSymbol));

    public static string RibSaveAsSymbol => Get(nameof(RibSaveAsSymbol));

    public static string RibSymbolCaption => Get(nameof(RibSymbolCaption));

    public static string UpdateHint => Get(nameof(UpdateHint));

    public static string UpdateColItem => Get(nameof(UpdateColItem));

    public static string UpdateColLibrary => Get(nameof(UpdateColLibrary));

    public static string UpdateColRevision => Get(nameof(UpdateColRevision));

    public static string UpdateColChanges => Get(nameof(UpdateColChanges));

    public static string PurgeHint => Get(nameof(PurgeHint));

    public static string PromoteHint => Get(nameof(PromoteHint));

    public static string PromoteTo => Get(nameof(PromoteTo));

    public static string PromoteRun => Get(nameof(PromoteRun));

    public static string PromoteMany => Get(nameof(PromoteMany));

    public static string PromoteDone => Get(nameof(PromoteDone));

    public static string PromoteNothing => Get(nameof(PromoteNothing));

    public static string PromoteNoLibrary => Get(nameof(PromoteNoLibrary));

    public static string PromoteTaken => Get(nameof(PromoteTaken));

    public static string PromoteUnknown => Get(nameof(PromoteUnknown));

    public static string SourcesTitle => Get(nameof(SourcesTitle));

    public static string SourcesHint => Get(nameof(SourcesHint));

    public static string ColumnOn => Get(nameof(ColumnOn));

    public static string ColumnName => Get(nameof(ColumnName));

    public static string ColumnFolder => Get(nameof(ColumnFolder));

    public static string ColumnParts => Get(nameof(ColumnParts));

    public static string ColumnSymbols => Get(nameof(ColumnSymbols));

    public static string ColumnLock => Get(nameof(ColumnLock));

    public static string AddFolder => Get(nameof(AddFolder));

    public static string NewLibrary => Get(nameof(NewLibrary));

    public static string Remove => Get(nameof(Remove));

    public static string MoveUp => Get(nameof(MoveUp));

    public static string MoveDown => Get(nameof(MoveDown));

    public static string OpenFolder => Get(nameof(OpenFolder));

    public static string Reload => Get(nameof(Reload));

    public static string Bundled => Get(nameof(Bundled));

    public static string FolderNotFound => Get(nameof(FolderNotFound));

    public static string LockOn => Get(nameof(LockOn));

    public static string LockOff => Get(nameof(LockOff));

    public static string BundledFixed => Get(nameof(BundledFixed));

    public static string RemoveConfirm => Get(nameof(RemoveConfirm));

    public static string Cancel => Get(nameof(Cancel));

    public static string Create => Get(nameof(Create));

    public static string NameLabel => Get(nameof(NameLabel));

    public static string IdLabel => Get(nameof(IdLabel));

    public static string FolderLabel => Get(nameof(FolderLabel));

    public static string Browse => Get(nameof(Browse));

    public static string PickFolderTitle => Get(nameof(PickFolderTitle));

    public static string Added => Get(nameof(Added));

    public static string Created => Get(nameof(Created));

    public static string Removed => Get(nameof(Removed));

    public static string NameRequired => Get(nameof(NameRequired));

    public static string FolderRequired => Get(nameof(FolderRequired));

    public static string CannotMove => Get(nameof(CannotMove));

    public static string Reloaded => Get(nameof(Reloaded));

    public static string ManagerTitle => Get(nameof(ManagerTitle));

    public static string KindParts => Get(nameof(KindParts));

    public static string KindSymbols => Get(nameof(KindSymbols));

    public static string SearchHint => Get(nameof(SearchHint));

    public static string FavouritesOnly => Get(nameof(FavouritesOnly));

    public static string ToggleFavourite => Get(nameof(ToggleFavourite));

    public static string AllLibraries => Get(nameof(AllLibraries));

    public static string ThisProject => Get(nameof(ThisProject));

    public static string BuiltIn => Get(nameof(BuiltIn));

    public static string ColumnMpn => Get(nameof(ColumnMpn));

    public static string ColumnSymbolName => Get(nameof(ColumnSymbolName));

    public static string ColumnMaker => Get(nameof(ColumnMaker));

    public static string ColumnDescription => Get(nameof(ColumnDescription));

    public static string ColumnCategory => Get(nameof(ColumnCategory));

    public static string ColumnPinCount => Get(nameof(ColumnPinCount));

    public static string ColumnValue => Get(nameof(ColumnValue));

    public static string ColumnLibrary => Get(nameof(ColumnLibrary));

    public static string ColumnRevision => Get(nameof(ColumnRevision));

    public static string CountParts => Get(nameof(CountParts));

    public static string CountSymbols => Get(nameof(CountSymbols));

    public static string ProblemsCount => Get(nameof(ProblemsCount));

    public static string ShadowNote => Get(nameof(ShadowNote));

    public static string HiddenBy => Get(nameof(HiddenBy));

    public static string ReadOnlyBundled => Get(nameof(ReadOnlyBundled));

    public static string ReadOnlySource => Get(nameof(ReadOnlySource));

    public static string ReadOnlyBuiltIn => Get(nameof(ReadOnlyBuiltIn));

    public static string TabGeneral => Get(nameof(TabGeneral));

    public static string TabPins => Get(nameof(TabPins));

    public static string TabFunctions => Get(nameof(TabFunctions));

    public static string TabAttributes => Get(nameof(TabAttributes));

    public static string TabUsedIn => Get(nameof(TabUsedIn));

    public static string TabUsedBy => Get(nameof(TabUsedBy));

    public static string FieldMpn => Get(nameof(FieldMpn));

    public static string FieldMaker => Get(nameof(FieldMaker));

    public static string FieldDescription => Get(nameof(FieldDescription));

    public static string FieldCategory => Get(nameof(FieldCategory));

    public static string FieldValue => Get(nameof(FieldValue));

    public static string FieldId => Get(nameof(FieldId));

    public static string FieldStatus => Get(nameof(FieldStatus));

    public static string FieldRevision => Get(nameof(FieldRevision));

    public static string FieldAlsoIn => Get(nameof(FieldAlsoIn));

    public static string FieldName => Get(nameof(FieldName));

    public static string FieldKeywords => Get(nameof(FieldKeywords));

    public static string FieldPins => Get(nameof(FieldPins));

    public static string FieldLibrary => Get(nameof(FieldLibrary));

    public static string StatusComplete => Get(nameof(StatusComplete));

    public static string StatusPartial => Get(nameof(StatusPartial));

    public static string StatusDraft => Get(nameof(StatusDraft));

    public static string PinColumn => Get(nameof(PinColumn));

    public static string PinNameColumn => Get(nameof(PinNameColumn));

    public static string PinMaxColumn => Get(nameof(PinMaxColumn));

    public static string FunctionsHint => Get(nameof(FunctionsHint));

    public static string GeneratedBox => Get(nameof(GeneratedBox));

    public static string NoAttributes => Get(nameof(NoAttributes));

    public static string NotUsed => Get(nameof(NotUsed));

    public static string NoProject => Get(nameof(NoProject));

    public static string UsedInHint => Get(nameof(UsedInHint));

    public static string OnPages => Get(nameof(OnPages));

    public static string NotPlaced => Get(nameof(NotPlaced));

    public static string NoPart => Get(nameof(NoPart));

    public static string NothingSelected => Get(nameof(NothingSelected));

    public static string NoMatch => Get(nameof(NoMatch));

    public static string SourcesButton => Get(nameof(SourcesButton));

    public static string ProblemsTitle => Get(nameof(ProblemsTitle));

    public static string Close => Get(nameof(Close));

    public static string ActionPlace => Get(nameof(ActionPlace));

    public static string ActionNewDevice => Get(nameof(ActionNewDevice));

    public static string ActionDuplicate => Get(nameof(ActionDuplicate));

    public static string ActionCopy => Get(nameof(ActionCopy));

    public static string ActionDelete => Get(nameof(ActionDelete));

    public static string ActionUsedIn => Get(nameof(ActionUsedIn));

    public static string DeleteConfirm => Get(nameof(DeleteConfirm));

    public static string DeleteConfirmProject => Get(nameof(DeleteConfirmProject));

    public static string Deleted => Get(nameof(Deleted));

    public static string CopyTitle => Get(nameof(CopyTitle));

    public static string DuplicateTitle => Get(nameof(DuplicateTitle));

    public static string CopyTo => Get(nameof(CopyTo));

    public static string NewId => Get(nameof(NewId));

    public static string CopySymbols => Get(nameof(CopySymbols));

    public static string CopyButton => Get(nameof(CopyButton));

    public static string AlreadyIn => Get(nameof(AlreadyIn));

    public static string BadId => Get(nameof(BadId));

    public static string Copied => Get(nameof(Copied));

    public static string NoTarget => Get(nameof(NoTarget));

    public static string Save => Get(nameof(Save));

    public static string Discard => Get(nameof(Discard));

    public static string ChangesTo => Get(nameof(ChangesTo));

    public static string SavesToProject => Get(nameof(SavesToProject));

    public static string SavesTo => Get(nameof(SavesTo));

    public static string Saved => Get(nameof(Saved));

    public static string Discarded => Get(nameof(Discarded));

    public static string DuplicateToEdit => Get(nameof(DuplicateToEdit));

    public static string ReloadFailed => Get(nameof(ReloadFailed));

    public static string CheckCategoryEmpty => Get(nameof(CheckCategoryEmpty));

    public static string CheckIdEmpty => Get(nameof(CheckIdEmpty));

    public static string CheckMakerEmpty => Get(nameof(CheckMakerEmpty));

    public static string CheckMpnEmpty => Get(nameof(CheckMpnEmpty));

    public static string CheckMissing => Get(nameof(CheckMissing));

    public static string FieldLicense => Get(nameof(FieldLicense));

    public static string FieldPartNumber => Get(nameof(FieldPartNumber));

    public static string FieldTagPrefix => Get(nameof(FieldTagPrefix));

    public static string FieldVerified => Get(nameof(FieldVerified));

    public static string ReadOnlyLibrary => Get(nameof(ReadOnlyLibrary));

    public static string SetField => Get(nameof(SetField));

    public static string StartBlank => Get(nameof(StartBlank));

    public static string StartCopy => Get(nameof(StartCopy));

    public static string EditPartUnknown => Get(nameof(EditPartUnknown));

    public static string EditorDuplicateToEdit => Get(nameof(EditorDuplicateToEdit));

    public static string EditorRedo => Get(nameof(EditorRedo));

    public static string EditorRevision => Get(nameof(EditorRevision));

    public static string EditorSave => Get(nameof(EditorSave));

    public static string EditorSaveAs => Get(nameof(EditorSaveAs));

    public static string EditorSaved => Get(nameof(EditorSaved));

    public static string EditorTitle => Get(nameof(EditorTitle));

    public static string EditorUndo => Get(nameof(EditorUndo));

    public static string IdTaken => Get(nameof(IdTaken));

    public static string NewPartChoosePart => Get(nameof(NewPartChoosePart));

    public static string NewPartIdInvalid => Get(nameof(NewPartIdInvalid));

    public static string NewPartNoTarget => Get(nameof(NewPartNoTarget));

    public static string NewPartSaveIn => Get(nameof(NewPartSaveIn));

    public static string NewPartTitle => Get(nameof(NewPartTitle));

    public static string SectionGeneral => Get(nameof(SectionGeneral));

    public static string ActionEditPart => Get(nameof(ActionEditPart));

    public static string ActionNewPart => Get(nameof(ActionNewPart));

    public static string SavePartStep => Get(nameof(SavePartStep));

    public static string StepUseSymbol => Get(nameof(StepUseSymbol));

    public static string StepRemoveFunction => Get(nameof(StepRemoveFunction));

    public static string StepRenameFunction => Get(nameof(StepRenameFunction));

    public static string StepAutoMap => Get(nameof(StepAutoMap));

    public static string PaneProperties => Get(nameof(PaneProperties));

    public static string TabLinks => Get(nameof(TabLinks));

    public static string TabChecks => Get(nameof(TabChecks));

    public static string ColPort => Get(nameof(ColPort));

    public static string ColFunction => Get(nameof(ColFunction));

    public static string ColCsa => Get(nameof(ColCsa));

    public static string ColDrawnIn => Get(nameof(ColDrawnIn));

    public static string ColSymbolPin => Get(nameof(ColSymbolPin));

    public static string NotDrawn => Get(nameof(NotDrawn));

    public static string ColLinkFrom => Get(nameof(ColLinkFrom));

    public static string ColLinkTo => Get(nameof(ColLinkTo));

    public static string ColLinkKind => Get(nameof(ColLinkKind));

    public static string SectionFunction => Get(nameof(SectionFunction));

    public static string SectionPin => Get(nameof(SectionPin));

    public static string FieldRole => Get(nameof(FieldRole));

    public static string FieldDrawnBy => Get(nameof(FieldDrawnBy));

    public static string FieldDrawing => Get(nameof(FieldDrawing));

    public static string FieldUsedBy => Get(nameof(FieldUsedBy));

    public static string UsedByParts => Get(nameof(UsedByParts));

    public static string SourceOwn => Get(nameof(SourceOwn));

    public static string SourceShared => Get(nameof(SourceShared));

    public static string SourceReadOnly => Get(nameof(SourceReadOnly));

    public static string SourceMissing => Get(nameof(SourceMissing));

    public static string ActionAutoMap => Get(nameof(ActionAutoMap));

    public static string ActionRemoveFunction => Get(nameof(ActionRemoveFunction));

    public static string BarNoDrawing => Get(nameof(BarNoDrawing));

    public static string BarNoFunction => Get(nameof(BarNoFunction));

    public static string BarMissingSymbol => Get(nameof(BarMissingSymbol));

    public static string FieldPartPin => Get(nameof(FieldPartPin));

    public static string FieldPinName => Get(nameof(FieldPinName));

    public static string FieldPinFunction => Get(nameof(FieldPinFunction));

    public static string FieldMaxCurrent => Get(nameof(FieldMaxCurrent));

    public static string FieldCsa => Get(nameof(FieldCsa));

    public static string FieldSymbolPin => Get(nameof(FieldSymbolPin));

    public static string FieldPort => Get(nameof(FieldPort));

    public static string PinFnSignal => Get(nameof(PinFnSignal));

    public static string PinFnPower => Get(nameof(PinFnPower));

    public static string PinFnGround => Get(nameof(PinFnGround));

    public static string PinFnCanH => Get(nameof(PinFnCanH));

    public static string PinFnCanL => Get(nameof(PinFnCanL));

    public static string PinFnLinBus => Get(nameof(PinFnLinBus));

    public static string PinFnShield => Get(nameof(PinFnShield));

    public static string PinFnNotConnected => Get(nameof(PinFnNotConnected));

    public static string PinFnOther => Get(nameof(PinFnOther));

    public static string StepPinField => Get(nameof(StepPinField));

    public static string PromptSelect => Get(nameof(PromptSelect));

    public static string LinkShort => Get(nameof(LinkShort));

    public static string LinkFuse => Get(nameof(LinkFuse));

    public static string LinkCoil => Get(nameof(LinkCoil));

    public static string LinkContactNO => Get(nameof(LinkContactNO));

    public static string LinkContactNC => Get(nameof(LinkContactNC));

    public static string LinkLoad => Get(nameof(LinkLoad));

    public static string LinkOther => Get(nameof(LinkOther));

    public static string SavedSymbols => Get(nameof(SavedSymbols));

    public static string StepAddShape => Get(nameof(StepAddShape));

    public static string StepMoveItems => Get(nameof(StepMoveItems));

    public static string StepTurnItems => Get(nameof(StepTurnItems));

    public static string StepMirrorItems => Get(nameof(StepMirrorItems));

    public static string StepDeleteItems => Get(nameof(StepDeleteItems));

    public static string StepStyle => Get(nameof(StepStyle));

    public static string ShapeRectangle => Get(nameof(ShapeRectangle));

    public static string ShapeText => Get(nameof(ShapeText));

    public static string AskText => Get(nameof(AskText));

    public static string PromptReadOnlyDrawing => Get(nameof(PromptReadOnlyDrawing));

    public static string Varies => Get(nameof(Varies));

    public static string DashSolid => Get(nameof(DashSolid));

    public static string DashDashed => Get(nameof(DashDashed));

    public static string DashDashDot => Get(nameof(DashDashDot));

    public static string DashDotted => Get(nameof(DashDotted));

    public static string FieldLineWidth => Get(nameof(FieldLineWidth));

    public static string FieldDash => Get(nameof(FieldDash));

    public static string FieldFill => Get(nameof(FieldFill));

    public static string SectionGraphics => Get(nameof(SectionGraphics));

    public static string FieldRadius => Get(nameof(FieldRadius));

    public static string FieldText => Get(nameof(FieldText));

    public static string FieldTextHeight => Get(nameof(FieldTextHeight));

    public static string StepChange => Get(nameof(StepChange));

    public static string RibCaption => Get(nameof(RibCaption));

    public static string RibComponentTab => Get(nameof(RibComponentTab));

    public static string RibDrawTab => Get(nameof(RibDrawTab));

    public static string RibGroupComponent => Get(nameof(RibGroupComponent));

    public static string RibGroupFunctions => Get(nameof(RibGroupFunctions));

    public static string RibGroupSelect => Get(nameof(RibGroupSelect));

    public static string RibGroupShapes => Get(nameof(RibGroupShapes));

    public static string RibGroupModify => Get(nameof(RibGroupModify));

    public static string RibGroupView => Get(nameof(RibGroupView));

    public static string RibSave => Get(nameof(RibSave));

    public static string RibSaveAs => Get(nameof(RibSaveAs));

    public static string RibPlace => Get(nameof(RibPlace));

    public static string RibSelect => Get(nameof(RibSelect));

    public static string RibLine => Get(nameof(RibLine));

    public static string RibPolyline => Get(nameof(RibPolyline));

    public static string RibRectangle => Get(nameof(RibRectangle));

    public static string RibCircle => Get(nameof(RibCircle));

    public static string RibEllipse => Get(nameof(RibEllipse));

    public static string RibArc => Get(nameof(RibArc));

    public static string RibText => Get(nameof(RibText));

    public static string RibRotate => Get(nameof(RibRotate));

    public static string RibMirror => Get(nameof(RibMirror));

    public static string RibDelete => Get(nameof(RibDelete));

    public static string RibFit => Get(nameof(RibFit));

    public static string NoActiveEditor => Get(nameof(NoActiveEditor));

    public static string StepAddPin => Get(nameof(StepAddPin));

    public static string StepAddPins => Get(nameof(StepAddPins));

    public static string StepMapPin => Get(nameof(StepMapPin));

    public static string StepRenamePin => Get(nameof(StepRenamePin));

    public static string StepDeletePins => Get(nameof(StepDeletePins));

    public static string StepLink => Get(nameof(StepLink));

    public static string StepLinkKind => Get(nameof(StepLinkKind));

    public static string StepRemoveLink => Get(nameof(StepRemoveLink));

    public static string StepPlaceText => Get(nameof(StepPlaceText));

    public static string PromptPin => Get(nameof(PromptPin));

    public static string PromptPinRow => Get(nameof(PromptPinRow));

    public static string PromptPropertyText => Get(nameof(PromptPropertyText));

    public static string PromptLink1 => Get(nameof(PromptLink1));

    public static string PromptLink2 => Get(nameof(PromptLink2));

    public static string AskPinCount => Get(nameof(AskPinCount));

    public static string PropTag => Get(nameof(PropTag));

    public static string PropDescription => Get(nameof(PropDescription));

    public static string PropPartNumber => Get(nameof(PropPartNumber));

    public static string PropValue => Get(nameof(PropValue));

    public static string PropCrossReference => Get(nameof(PropCrossReference));

    public static string PropContacts => Get(nameof(PropContacts));

    public static string DirAuto => Get(nameof(DirAuto));

    public static string DirLeft => Get(nameof(DirLeft));

    public static string DirRight => Get(nameof(DirRight));

    public static string DirUp => Get(nameof(DirUp));

    public static string DirDown => Get(nameof(DirDown));

    public static string FieldDrawnAs => Get(nameof(FieldDrawnAs));

    public static string PasteNothing => Get(nameof(PasteNothing));

    public static string PasteBadCell => Get(nameof(PasteBadCell));

    public static string StepPastePins => Get(nameof(StepPastePins));

    public static string StepRenamePins => Get(nameof(StepRenamePins));

    public static string AskAddPins => Get(nameof(AskAddPins));

    public static string AskRenamePins => Get(nameof(AskRenamePins));

    public static string PatternInvalid => Get(nameof(PatternInvalid));

    public static string ActionAddPins => Get(nameof(ActionAddPins));

    public static string ActionPaste => Get(nameof(ActionPaste));

    public static string ActionRenamePins => Get(nameof(ActionRenamePins));

    public static string ActionDeletePin => Get(nameof(ActionDeletePin));

    public static string RibGroupConnection => Get(nameof(RibGroupConnection));

    public static string RibPin => Get(nameof(RibPin));

    public static string RibPinRow => Get(nameof(RibPinRow));

    public static string RibPropertyText => Get(nameof(RibPropertyText));

    public static string RibLink => Get(nameof(RibLink));

    public static string ActionEditTheSymbol => Get(nameof(ActionEditTheSymbol));

    public static string PreviewTitle => Get(nameof(PreviewTitle));

    public static string PreviewIntro => Get(nameof(PreviewIntro));

    public static string PreviewSave => Get(nameof(PreviewSave));

    public static string PreviewPinRenamed => Get(nameof(PreviewPinRenamed));

    public static string PreviewPinRemoved => Get(nameof(PreviewPinRemoved));

    public static string PreviewDevices => Get(nameof(PreviewDevices));

    public static string PreviewWiresMove => Get(nameof(PreviewWiresMove));

    public static string PreviewWiresOnRemovedPins => Get(nameof(PreviewWiresOnRemovedPins));

    public static string PreviewSharedSymbol => Get(nameof(PreviewSharedSymbol));

    public static string SymbolPinMapped => Get(nameof(SymbolPinMapped));

    public static string ActionAddFromSymbol => Get(nameof(ActionAddFromSymbol));

    public static string RibAddSymbol => Get(nameof(RibAddSymbol));

    public static string PickSymbolTitle => Get(nameof(PickSymbolTitle));

    public static string PickSymbolSearch => Get(nameof(PickSymbolSearch));

    public static string PickSymbolChoose => Get(nameof(PickSymbolChoose));

    public static string SymbolEditorTitle => Get(nameof(SymbolEditorTitle));

    public static string EditSymbolUnknown => Get(nameof(EditSymbolUnknown));

    public static string SymbolIdTaken => Get(nameof(SymbolIdTaken));

    public static string NoWritableTarget => Get(nameof(NoWritableTarget));

    public static string UpdateSymbolStep => Get(nameof(UpdateSymbolStep));

    public static string PreviewMapsRewritten => Get(nameof(PreviewMapsRewritten));

    public static string SectionSymbol => Get(nameof(SectionSymbol));

    public static string FieldSymbolId => Get(nameof(FieldSymbolId));

    public static string FieldNameEn => Get(nameof(FieldNameEn));

    public static string FieldNameVi => Get(nameof(FieldNameVi));

    public static string StepSymbolField => Get(nameof(StepSymbolField));

    public static string TypeRelay => Get(nameof(TypeRelay));

    public static string TypeFuse => Get(nameof(TypeFuse));

    public static string TypeLamp => Get(nameof(TypeLamp));

    public static string TypeMotor => Get(nameof(TypeMotor));

    public static string TypeSwitch => Get(nameof(TypeSwitch));

    public static string TypeConnector => Get(nameof(TypeConnector));

    public static string TypeModule => Get(nameof(TypeModule));

    public static string TypeOptionContacts => Get(nameof(TypeOptionContacts));

    public static string TypeContactsChangeover => Get(nameof(TypeContactsChangeover));

    public static string TypeContactsMake => Get(nameof(TypeContactsMake));

    public static string TypeOptionRows => Get(nameof(TypeOptionRows));

    public static string TypeOptionColumns => Get(nameof(TypeOptionColumns));

    public static string TypeOptionNumbering => Get(nameof(TypeOptionNumbering));

    public static string TypeOrderRows => Get(nameof(TypeOrderRows));

    public static string TypeOrderColumns => Get(nameof(TypeOrderColumns));

    public static string TypeOrderSnake => Get(nameof(TypeOrderSnake));

    public static string TypeOptionStart => Get(nameof(TypeOptionStart));

    public static string TypeOptionPattern => Get(nameof(TypeOptionPattern));

    public static string TypeOptionPort => Get(nameof(TypeOptionPort));

    public static string ConnectorSizeInvalid => Get(nameof(ConnectorSizeInvalid));

    public static string ConnectorPatternRepeats => Get(nameof(ConnectorPatternRepeats));

    public static string PinCommon => Get(nameof(PinCommon));

    public static string PinCoilMinus => Get(nameof(PinCoilMinus));

    public static string PinCoilPlus => Get(nameof(PinCoilPlus));

    public static string PinNormallyOpen => Get(nameof(PinNormallyOpen));

    public static string PinNormallyClosed => Get(nameof(PinNormallyClosed));

    public static string StepAttribute => Get(nameof(StepAttribute));

    public static string SectionAttributes => Get(nameof(SectionAttributes));

    public static string SectionShownTexts => Get(nameof(SectionShownTexts));

    public static string SectionTextStyles => Get(nameof(SectionTextStyles));

    public static string StepTextStyle => Get(nameof(StepTextStyle));

    public static string TextStyleDefault => Get(nameof(TextStyleDefault));

    public static string TextStyleHeightOf => Get(nameof(TextStyleHeightOf));

    public static string TextStyleColorOf => Get(nameof(TextStyleColorOf));

    public static string TextKindTag => Get(nameof(TextKindTag));

    public static string TextKindProperty => Get(nameof(TextKindProperty));

    public static string TextKindPinNumber => Get(nameof(TextKindPinNumber));

    public static string TextKindPinName => Get(nameof(TextKindPinName));

    /// <summary>CR-21: the name of a palette colour (<see cref="Dcad.Core.Model.TextColors.Palette"/>) by its code.</summary>
    public static string ColorName(string code) => Get("ColorName" + code);

    public static string PropManufacturer => Get(nameof(PropManufacturer));

    public static string PropLocation => Get(nameof(PropLocation));

    public static string StepShownText => Get(nameof(StepShownText));

    public static string FieldAddAttribute => Get(nameof(FieldAddAttribute));

    public static string CheckAttributeEmpty => Get(nameof(CheckAttributeEmpty));

    public static string CheckAttributeInvalid => Get(nameof(CheckAttributeInvalid));

    public static string SectionAdvanced => Get(nameof(SectionAdvanced));

    public static string SvgTooLarge => Get(nameof(SvgTooLarge));

    public static string SvgInvalid => Get(nameof(SvgInvalid));

    public static string SvgImported => Get(nameof(SvgImported));

    public static string AskSvgHeight => Get(nameof(AskSvgHeight));

    public static string StepImportSvg => Get(nameof(StepImportSvg));

    public static string StepInsertGraphics => Get(nameof(StepInsertGraphics));

    public static string RibGroupInsert => Get(nameof(RibGroupInsert));

    public static string RibInsertGraphics => Get(nameof(RibInsertGraphics));

    public static string RibImportSvg => Get(nameof(RibImportSvg));

    public static string UpdateTitle => Get(nameof(UpdateTitle));

    public static string UpdateSelected => Get(nameof(UpdateSelected));

    public static string UpdateChoose => Get(nameof(UpdateChoose));

    public static string UpdatePinRemoved => Get(nameof(UpdatePinRemoved));

    public static string UpdateDeleteWires => Get(nameof(UpdateDeleteWires));

    public static string UpdateDrawingChanged => Get(nameof(UpdateDrawingChanged));

    public static string UpdateLinks => Get(nameof(UpdateLinks));

    public static string UpdateSymbols => Get(nameof(UpdateSymbols));

    public static string UpdateData => Get(nameof(UpdateData));

    public static string UpdateRevisionOnly => Get(nameof(UpdateRevisionOnly));

    public static string UpdateStep => Get(nameof(UpdateStep));

    public static string UpdateDone => Get(nameof(UpdateDone));

    public static string UpdateNothing => Get(nameof(UpdateNothing));

    public static string ActionUpdateFromLibrary => Get(nameof(ActionUpdateFromLibrary));

    public static string PurgeTitle => Get(nameof(PurgeTitle));

    public static string PurgePart => Get(nameof(PurgePart));

    public static string PurgeSymbol => Get(nameof(PurgeSymbol));

    public static string PurgeRemove => Get(nameof(PurgeRemove));

    public static string PurgeStep => Get(nameof(PurgeStep));

    public static string PurgeDone => Get(nameof(PurgeDone));

    public static string PurgeNothing => Get(nameof(PurgeNothing));

    public static string WhereUsedNone => Get(nameof(WhereUsedNone));

    public static string WhereUsedFound => Get(nameof(WhereUsedFound));

    public static string ActionPromote => Get(nameof(ActionPromote));

    public static string PromoteTitle => Get(nameof(PromoteTitle));

    public static string PromoteStep => Get(nameof(PromoteStep));

    public static string ExportTitle => Get(nameof(ExportTitle));

    public static string ExportSource => Get(nameof(ExportSource));

    public static string ExportLeaveOut => Get(nameof(ExportLeaveOut));

    public static string ExportLeftOut => Get(nameof(ExportLeftOut));

    public static string ExportRestrictedIncluded => Get(nameof(ExportRestrictedIncluded));

    public static string ExportSave => Get(nameof(ExportSave));

    public static string ExportDone => Get(nameof(ExportDone));

    public static string ImportTitle => Get(nameof(ImportTitle));

    public static string ImportChoose => Get(nameof(ImportChoose));

    public static string ImportInfo => Get(nameof(ImportInfo));

    public static string ImportFolder => Get(nameof(ImportFolder));

    public static string ImportReplace => Get(nameof(ImportReplace));

    public static string ImportDo => Get(nameof(ImportDo));

    public static string ImportDone => Get(nameof(ImportDone));

    public static string ActionExportPackage => Get(nameof(ActionExportPackage));

    public static string ActionImportPackage => Get(nameof(ActionImportPackage));

    public static string HeaderComplete => Get(nameof(HeaderComplete));

    public static string HeaderToFinish => Get(nameof(HeaderToFinish));

    public static string HeaderToFinishTip => Get(nameof(HeaderToFinishTip));

    public static string HeaderRevision => Get(nameof(HeaderRevision));

    public static string ActionPlaceToTry => Get(nameof(ActionPlaceToTry));

    public static string HeaderUnsaved => Get(nameof(HeaderUnsaved));

    public static string ShowSymbolPins => Get(nameof(ShowSymbolPins));

    public static string PaneDrawings => Get(nameof(PaneDrawings));

    public static string ActionAddDrawing => Get(nameof(ActionAddDrawing));

    public static string ActionAddDrawingFromSymbol => Get(nameof(ActionAddDrawingFromSymbol));

    public static string CardOwn => Get(nameof(CardOwn));

    public static string CardShared => Get(nameof(CardShared));

    public static string CardLibrary => Get(nameof(CardLibrary));

    public static string CardMissing => Get(nameof(CardMissing));

    public static string CardPins => Get(nameof(CardPins));

    public static string NavComponent => Get(nameof(NavComponent));

    public static string NavPins => Get(nameof(NavPins));

    public static string NavLinks => Get(nameof(NavLinks));

    public static string NavChecks => Get(nameof(NavChecks));

    public static string ChipLibrary => Get(nameof(ChipLibrary));

    public static string PinGroupHeader => Get(nameof(PinGroupHeader));

    public static string PinFilter => Get(nameof(PinFilter));

    public static string GroupByDrawing => Get(nameof(GroupByDrawing));

    public static string CellInvalid => Get(nameof(CellInvalid));

    public static string PinsHintGrid => Get(nameof(PinsHintGrid));

    public static string ChipComplete => Get(nameof(ChipComplete));

    public static string ChipPartial => Get(nameof(ChipPartial));

    public static string ChipDraft => Get(nameof(ChipDraft));

    public static string ChipAttention => Get(nameof(ChipAttention));

    public static string ViewCards => Get(nameof(ViewCards));

    public static string ViewList => Get(nameof(ViewList));

    public static string ChipAll => Get(nameof(ChipAll));

    public static string StatusLabel => Get(nameof(StatusLabel));

    public static string SourceProjectShort => Get(nameof(SourceProjectShort));

    public static string SourceLibraryShort => Get(nameof(SourceLibraryShort));

    public static string SourceBaseShort => Get(nameof(SourceBaseShort));

    public static string PinsCount => Get(nameof(PinsCount));

    public static string TreeCaption => Get(nameof(TreeCaption));

    public static string PreviewCaption => Get(nameof(PreviewCaption));

    public static string ActionSaveAndPlace => Get(nameof(ActionSaveAndPlace));

    public static string PlaceDragFailed => Get(nameof(PlaceDragFailed));

    public static string RecentOnly => Get(nameof(RecentOnly));

    public static string NavChanges => Get(nameof(NavChanges));

    public static string TabChanges => Get(nameof(TabChanges));

    public static string ChangesNone => Get(nameof(ChangesNone));

    public static string ChangesPinsAdded => Get(nameof(ChangesPinsAdded));

    public static string ChangesPinsRemoved => Get(nameof(ChangesPinsRemoved));

    public static string ChangesPinsRenamed => Get(nameof(ChangesPinsRenamed));

    public static string ChangeUndone => Get(nameof(ChangeUndone));

    public static string PartsColumnGroup => Get(nameof(PartsColumnGroup));

    public static string PartsColumnReadOnly => Get(nameof(PartsColumnReadOnly));

    public static string PartsValueInvalid => Get(nameof(PartsValueInvalid));

    public static string PartsValueRequired => Get(nameof(PartsValueRequired));

    public static string PartsGroupUnknown => Get(nameof(PartsGroupUnknown));

    public static string PartsImportNoHeader => Get(nameof(PartsImportNoHeader));

    public static string PartsImportNoId => Get(nameof(PartsImportNoId));

    public static string PartsImportTwice => Get(nameof(PartsImportTwice));

    public static string PartsImportNoGroup => Get(nameof(PartsImportNoGroup));

    public static string PartsTabTechnical => Get(nameof(PartsTabTechnical));

    public static string PartsTabFunctions => Get(nameof(PartsTabFunctions));

    public static string PartsTabHarness => Get(nameof(PartsTabHarness));

    public static string PartsTabMechanical => Get(nameof(PartsTabMechanical));

    public static string PartsTabFree => Get(nameof(PartsTabFree));

    public static string PartsAddFunction => Get(nameof(PartsAddFunction));

    public static string PartsPinsHint => Get(nameof(PartsPinsHint));

    public static string PartsFunctionHint => Get(nameof(PartsFunctionHint));

    public static string PartsPinInUse => Get(nameof(PartsPinInUse));

    public static string PartsPinDuplicate => Get(nameof(PartsPinDuplicate));

    public static string PartsPinUnknown => Get(nameof(PartsPinUnknown));

    public static string PartsPointsWrong => Get(nameof(PartsPointsWrong));

    public static string PartsFunctionUnknownType => Get(nameof(PartsFunctionUnknownType));

    public static string PartsNumberInvalid => Get(nameof(PartsNumberInvalid));

    public static string PartsYes => Get(nameof(PartsYes));

    public static string PartsNo => Get(nameof(PartsNo));

    public static string PartsGender => Get(nameof(PartsGender));

    public static string PartsSealed => Get(nameof(PartsSealed));

    public static string PartsCavities => Get(nameof(PartsCavities));

    public static string PartsMating => Get(nameof(PartsMating));

    public static string PartsTerminalKind => Get(nameof(PartsTerminalKind));

    public static string PartsCsaMin => Get(nameof(PartsCsaMin));

    public static string PartsCsaMax => Get(nameof(PartsCsaMax));

    public static string PartsStripLength => Get(nameof(PartsStripLength));

    public static string PartsWireCsa => Get(nameof(PartsWireCsa));

    public static string PartsOuterDia => Get(nameof(PartsOuterDia));

    public static string PartsStandard => Get(nameof(PartsStandard));

    public static string PartsDesignation => Get(nameof(PartsDesignation));

    public static string PartsTempClass => Get(nameof(PartsTempClass));

    public static string PartsShielded => Get(nameof(PartsShielded));

    public static string PartsCores => Get(nameof(PartsCores));

    public static string PartsWidth => Get(nameof(PartsWidth));

    public static string PartsHeight => Get(nameof(PartsHeight));

    public static string PartsDepth => Get(nameof(PartsDepth));

    public static string PartsMounting => Get(nameof(PartsMounting));

    public static string PartsAddFieldHint => Get(nameof(PartsAddFieldHint));

    public static string PartsTitle => Get(nameof(PartsTitle));

    public static string PartsAllGroups => Get(nameof(PartsAllGroups));

    public static string PartsCount => Get(nameof(PartsCount));

    public static string PartsNewInGroup => Get(nameof(PartsNewInGroup));

    public static string PartsCopyInGroup => Get(nameof(PartsCopyInGroup));

    public static string PartsDeleteQuestion => Get(nameof(PartsDeleteQuestion));

    public static string PartsImportSummary => Get(nameof(PartsImportSummary));

    public static string PartsImportAccept => Get(nameof(PartsImportAccept));

    public static string PartsExported => Get(nameof(PartsExported));

    public static string PartsNoId => Get(nameof(PartsNoId));

    public static string PartsExists => Get(nameof(PartsExists));

    public static string PartsSavedOne => Get(nameof(PartsSavedOne));

    public static string PartsSaved => Get(nameof(PartsSaved));

    public static string PartsDeleted => Get(nameof(PartsDeleted));

    public static string PartsReadOnlySource => Get(nameof(PartsReadOnlySource));

    public static string PartsNoWritable => Get(nameof(PartsNoWritable));

    public static string PartsSearch => Get(nameof(PartsSearch));

    public static string PartsNew => Get(nameof(PartsNew));

    public static string PartsNewTip => Get(nameof(PartsNewTip));

    public static string PartsCopy => Get(nameof(PartsCopy));

    public static string PartsCopyTip => Get(nameof(PartsCopyTip));

    public static string PartsDelete => Get(nameof(PartsDelete));

    public static string PartsImport => Get(nameof(PartsImport));

    public static string PartsImportTip => Get(nameof(PartsImportTip));

    public static string PartsExport => Get(nameof(PartsExport));

    public static string PartsExportTip => Get(nameof(PartsExportTip));

    public static string PartsFillDown => Get(nameof(PartsFillDown));

    public static string PartsFillDownTip => Get(nameof(PartsFillDownTip));

    public static string PartsFind => Get(nameof(PartsFind));

    public static string PartsReplaceWith => Get(nameof(PartsReplaceWith));

    public static string PartsReplace => Get(nameof(PartsReplace));

    public static string PartsCreate => Get(nameof(PartsCreate));

    public static string PartsCancel => Get(nameof(PartsCancel));

    public static string PartsEmpty => Get(nameof(PartsEmpty));

    public static string PartsNoSelection => Get(nameof(PartsNoSelection));

    public static string PartsImportTitle => Get(nameof(PartsImportTitle));

    public static string VocabularyGroups => Get(nameof(VocabularyGroups));

    public static string VocabularyTypes => Get(nameof(VocabularyTypes));

    public static string VocabularyKind => Get(nameof(VocabularyKind));

    public static string VocabularyFields => Get(nameof(VocabularyFields));

    public static string VocabularyFunctions => Get(nameof(VocabularyFunctions));

    public static string VocabularyPoints => Get(nameof(VocabularyPoints));

    public static string VocabularyOptional => Get(nameof(VocabularyOptional));

    public static string VocabularyMinPoints => Get(nameof(VocabularyMinPoints));

    public static string VocabularyLinks => Get(nameof(VocabularyLinks));

    public static string VocabularyMain => Get(nameof(VocabularyMain));

    public static string VocabularyIo => Get(nameof(VocabularyIo));

    public static string VocabularyShortAll => Get(nameof(VocabularyShortAll));

    public static string VocabularyTwice => Get(nameof(VocabularyTwice));

    public static string VocabularySaved => Get(nameof(VocabularySaved));

    public static string VocabularyLibrary => Get(nameof(VocabularyLibrary));

    public static string VocabularyAdd => Get(nameof(VocabularyAdd));

    public static string VocabularySave => Get(nameof(VocabularySave));

    public static string VocabularyRevert => Get(nameof(VocabularyRevert));

    public static string VocabularyHint => Get(nameof(VocabularyHint));

    public static string FieldFunctionType => Get(nameof(FieldFunctionType));

    public static string SymbolUsedByCount => Get(nameof(SymbolUsedByCount));

    public static string CheckFunctionTypeUnknown => Get(nameof(CheckFunctionTypeUnknown));

    public static string CheckSymbolPointsType => Get(nameof(CheckSymbolPointsType));

    public static string ChipPreview => Get(nameof(ChipPreview));

    public static string VocabularySource => Get(nameof(VocabularySource));

    public static string AllParts => Get(nameof(AllParts));

    public static string AllSymbols => Get(nameof(AllSymbols));

    public static string GroupsCaption => Get(nameof(GroupsCaption));

    public static string PlacedBy => Get(nameof(PlacedBy));

    public static string ColumnFunctionType => Get(nameof(ColumnFunctionType));

    public static string ColumnGroup => Get(nameof(ColumnGroup));

    public static string ArrangeGroups => Get(nameof(ArrangeGroups));

    public static string ArrangeTitle => Get(nameof(ArrangeTitle));

    public static string ArrangeTarget => Get(nameof(ArrangeTarget));

    public static string ArrangeUndo => Get(nameof(ArrangeUndo));

    public static string ArrangeSaveCount => Get(nameof(ArrangeSaveCount));

    public static string ArrangeHint => Get(nameof(ArrangeHint));

    public static string ArrangeUndone => Get(nameof(ArrangeUndone));

    public static string ArrangeSaved => Get(nameof(ArrangeSaved));

    public static string SavedIn => Get(nameof(SavedIn));

    public static string ArrangeNoLibrary => Get(nameof(ArrangeNoLibrary));

    public static string ArrangeLibraryGone => Get(nameof(ArrangeLibraryGone));

    public static string ArrangeSaveFirst => Get(nameof(ArrangeSaveFirst));

    public static string ArrangeMoved => Get(nameof(ArrangeMoved));

    public static string ArrangeReset => Get(nameof(ArrangeReset));

    public static string ArrangeHidden => Get(nameof(ArrangeHidden));

    public static string ArrangeOffered => Get(nameof(ArrangeOffered));

    public static string ArrangeGroupMade => Get(nameof(ArrangeGroupMade));

    public static string ArrangeGroupChanged => Get(nameof(ArrangeGroupChanged));

    public static string ArrangeGroupRemoved => Get(nameof(ArrangeGroupRemoved));

    public static string ArrangeGroupReset => Get(nameof(ArrangeGroupReset));

    public static string ArrangeRemoveQuestion => Get(nameof(ArrangeRemoveQuestion));

    public static string ArrangeOverruled => Get(nameof(ArrangeOverruled));

    public static string GroupDecidedAbove => Get(nameof(GroupDecidedAbove));

    public static string MoveToGroupTitle => Get(nameof(MoveToGroupTitle));

    public static string MoveOnlyThis => Get(nameof(MoveOnlyThis));

    public static string MoveWholeType => Get(nameof(MoveWholeType));

    public static string MoveButton => Get(nameof(MoveButton));

    public static string PlaceTitle => Get(nameof(PlaceTitle));

    public static string PlaceGroup => Get(nameof(PlaceGroup));

    public static string PlaceDecidedBy => Get(nameof(PlaceDecidedBy));

    public static string PlaceInBase => Get(nameof(PlaceInBase));

    public static string PlaceInsert => Get(nameof(PlaceInsert));

    public static string PlaceNobody => Get(nameof(PlaceNobody));

    public static string PlaceByType => Get(nameof(PlaceByType));

    public static string PlaceBySymbol => Get(nameof(PlaceBySymbol));

    public static string PlaceOffered => Get(nameof(PlaceOffered));

    public static string PlaceHiddenBy => Get(nameof(PlaceHiddenBy));

    public static string PlaceByCommand => Get(nameof(PlaceByCommand));

    public static string GroupKind => Get(nameof(GroupKind));

    public static string GroupNameEn => Get(nameof(GroupNameEn));

    public static string GroupNameVi => Get(nameof(GroupNameVi));

    public static string GroupInside => Get(nameof(GroupInside));

    public static string GroupTopLevel => Get(nameof(GroupTopLevel));

    public static string NewGroup => Get(nameof(NewGroup));

    public static string ApplyGroup => Get(nameof(ApplyGroup));

    public static string RemoveGroup => Get(nameof(RemoveGroup));

    public static string ResetToDefault => Get(nameof(ResetToDefault));

    public static string ActionMoveToGroup => Get(nameof(ActionMoveToGroup));

    public static string ActionHide => Get(nameof(ActionHide));

    public static string ActionOffer => Get(nameof(ActionOffer));

    public static string ChipMoved => Get(nameof(ChipMoved));

    public static string ChipHidden => Get(nameof(ChipHidden));

    public static string HiddenTag => Get(nameof(HiddenTag));

    public static string TabSymbolGroups => Get(nameof(TabSymbolGroups));

    public static string LibraryHolds => Get(nameof(LibraryHolds));

    public static string LibraryGroupChanges => Get(nameof(LibraryGroupChanges));

    public static string TreePlaced => Get(nameof(TreePlaced));

    public static string CustomTag => Get(nameof(CustomTag));

    public static string OwnGroupTag => Get(nameof(OwnGroupTag));

    public static string OwnGroupTip => Get(nameof(OwnGroupTip));

    public static string ReadOnlyTag => Get(nameof(ReadOnlyTag));

    public static string WritableTag => Get(nameof(WritableTag));

    public static string MissingTag => Get(nameof(MissingTag));

    public static string PlacedByDcad => Get(nameof(PlacedByDcad));

    public static string RowHiddenBy => Get(nameof(RowHiddenBy));

    public static string RowHiddenInInsert => Get(nameof(RowHiddenInInsert));

    public static string RowMovedFrom => Get(nameof(RowMovedFrom));

    public static string RowPlacedBy => Get(nameof(RowPlacedBy));

    public static string RowAsDcad => Get(nameof(RowAsDcad));

    public static string ColumnPrefix => Get(nameof(ColumnPrefix));

    public static string ColumnVariant => Get(nameof(ColumnVariant));

    public static string ColumnDifference => Get(nameof(ColumnDifference));

    public static string FieldStandard => Get(nameof(FieldStandard));

    public static string ListSymbolsIn => Get(nameof(ListSymbolsIn));

    public static string ListPartsIn => Get(nameof(ListPartsIn));

    public static string TabGroups => Get(nameof(TabGroups));

    public static string SourcesHeader => Get(nameof(SourcesHeader));

    public static string FilterTip => Get(nameof(FilterTip));

    public static string ClearFilters => Get(nameof(ClearFilters));

    public static string RecentShort => Get(nameof(RecentShort));

    public static string CheckLibraries => Get(nameof(CheckLibraries));

    public static string CheckLibrariesTip => Get(nameof(CheckLibrariesTip));

    public static string HealthOk => Get(nameof(HealthOk));

    public static string SummarySymbols => Get(nameof(SummarySymbols));

    public static string SummaryParts => Get(nameof(SummaryParts));

    public static string HideLibraries => Get(nameof(HideLibraries));

    public static string ShowLibraries => Get(nameof(ShowLibraries));

    public static string MenuNewGroupInside => Get(nameof(MenuNewGroupInside));

    public static string MenuRenameGroup => Get(nameof(MenuRenameGroup));

    public static string MenuMoveGroup => Get(nameof(MenuMoveGroup));

    public static string MenuMoveSymbolHere => Get(nameof(MenuMoveSymbolHere));

    public static string ArrangeGroupRenamed => Get(nameof(ArrangeGroupRenamed));

    public static string VocabularyStartsIn => Get(nameof(VocabularyStartsIn));

    public static string VocabularyConnection => Get(nameof(VocabularyConnection));

    /// <summary>Fills {0}, {1}… of a localized template in the UI culture.</summary>
    public static string Format(string template, params object?[] values)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(values);
        return string.Format(CultureInfo.CurrentCulture, template, values);
    }

    public static string AskPartId => Get(nameof(AskPartId));

    private static string Get(string key) => Resources.GetString(key, CultureInfo.CurrentUICulture) ?? key;
}
