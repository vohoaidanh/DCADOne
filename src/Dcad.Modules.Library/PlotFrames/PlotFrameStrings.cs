// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Resources;

namespace Dcad.Modules.Library.PlotFrames;

/// <summary>CR-34 T3: the UI texts of the plot frame screens (<c>Resources/PlotFrameStrings.resx</c> and its vi satellite),
/// read with <see cref="CultureInfo.CurrentUICulture"/>.</summary>
public static class PlotFrameStrings
{
    private static readonly ResourceManager Resources = new("Dcad.Modules.Library.Resources.PlotFrameStrings", typeof(PlotFrameStrings).Assembly);

    /// <summary>The ribbon labels of the frame editors (CR-36 c) are read from here.</summary>
    internal static ResourceManager ResourceManager => Resources;

    public static string Title => Get(nameof(Title));

    public static string AlsoSaveReplaces => Get(nameof(AlsoSaveReplaces));

    public static string SearchTitleBlocksHint => Get(nameof(SearchTitleBlocksHint));

    public static string ProjectUpdates => Get(nameof(ProjectUpdates));

    public static string ActionReview => Get(nameof(ActionReview));

    public static string ActionUpdateAll => Get(nameof(ActionUpdateAll));

    public static string UpdatedAll => Get(nameof(UpdatedAll));

    public static string ChipOutdated => Get(nameof(ChipOutdated));

    public static string ActionUse => Get(nameof(ActionUse));

    public static string ActionUseTip => Get(nameof(ActionUseTip));

    public static string ActionMore => Get(nameof(ActionMore));

    public static string ActionDeleteFrom => Get(nameof(ActionDeleteFrom));

    public static string ActionDeleteFromLibrary => Get(nameof(ActionDeleteFromLibrary));

    public static string WhereProject => Get(nameof(WhereProject));

    public static string WhereShipped => Get(nameof(WhereShipped));

    public static string AlsoIn => Get(nameof(AlsoIn));

    public static string DetailTitleBlocks => Get(nameof(DetailTitleBlocks));

    public static string DetailNoTitleBlocks => Get(nameof(DetailNoTitleBlocks));

    public static string DetailUsedBy => Get(nameof(DetailUsedBy));

    public static string ReadOnlyNote => Get(nameof(ReadOnlyNote));

    public static string NoSuchPlotFrame => Get(nameof(NoSuchPlotFrame));

    public static string LibraryFrameOpen => Get(nameof(LibraryFrameOpen));

    public static string AlsoUpdateFrames => Get(nameof(AlsoUpdateFrames));

    public static string AlsoSaveToLibrary => Get(nameof(AlsoSaveToLibrary));

    public static string FramesUpdated => Get(nameof(FramesUpdated));

    public static string FramesOpenUpdated => Get(nameof(FramesOpenUpdated));

    public static string FramesNotUpdated => Get(nameof(FramesNotUpdated));

    public static string TitleBlockPlacePrompt => Get(nameof(TitleBlockPlacePrompt));

    public static string TitleBlockTooBig => Get(nameof(TitleBlockTooBig));

    public static string StepEditTitleBlock => Get(nameof(StepEditTitleBlock));

    public static string UndoUpdateFrames => Get(nameof(UndoUpdateFrames));

    public static string NothingToUpdate => Get(nameof(NothingToUpdate));

    public static string GalleryTitle => Get(nameof(GalleryTitle));

    public static string GalleryHint => Get(nameof(GalleryHint));

    public static string GalleryEmpty => Get(nameof(GalleryEmpty));

    public static string GalleryOnlyFrames => Get(nameof(GalleryOnlyFrames));

    public static string ActionEditTitleBlock => Get(nameof(ActionEditTitleBlock));

    public static string InPlotFrame => Get(nameof(InPlotFrame));

    public static string FrameClosed => Get(nameof(FrameClosed));

    public static string FrameLostBlock => Get(nameof(FrameLostBlock));

    public static string SavedIntoFrame => Get(nameof(SavedIntoFrame));

    public static string ActionDesign => Get(nameof(ActionDesign));

    public static string EditorTitle => Get(nameof(EditorTitle));

    public static string SectionGeneral => Get(nameof(SectionGeneral));

    public static string SectionPageFormat => Get(nameof(SectionPageFormat));

    public static string EditDescription => Get(nameof(EditDescription));

    public static string NotANumber => Get(nameof(NotANumber));

    public static string OutOfRange => Get(nameof(OutOfRange));

    public static string SampleSheetTitle => Get(nameof(SampleSheetTitle));

    public static string NeedAnId => Get(nameof(NeedAnId));

    public static string SectionPolyline => Get(nameof(SectionPolyline));

    public static string SectionCircle => Get(nameof(SectionCircle));

    public static string SectionArc => Get(nameof(SectionArc));

    public static string FieldPoints => Get(nameof(FieldPoints));

    public static string FieldClosed => Get(nameof(FieldClosed));

    public static string FieldRadius => Get(nameof(FieldRadius));

    public static string FieldStartAngle => Get(nameof(FieldStartAngle));

    public static string FieldSweep => Get(nameof(FieldSweep));

    public static string FieldCentreX => Get(nameof(FieldCentreX));

    public static string FieldCentreY => Get(nameof(FieldCentreY));

    public static string TabPlotFrames => Get(nameof(TabPlotFrames));

    public static string TabTitleBlocks => Get(nameof(TabTitleBlocks));

    public static string TitleBlocksEmpty => Get(nameof(TitleBlocksEmpty));

    public static string NewTitleBlockHint => Get(nameof(NewTitleBlockHint));

    public static string ActionCreate => Get(nameof(ActionCreate));

    public static string BlockSize => Get(nameof(BlockSize));

    public static string PlacedByFrames => Get(nameof(PlacedByFrames));

    public static string NotPlaced => Get(nameof(NotPlaced));

    public static string DeleteTitleBlockQuestion => Get(nameof(DeleteTitleBlockQuestion));

    public static string DeletedTitleBlock => Get(nameof(DeletedTitleBlock));

    public static string DuplicatedTitleBlock => Get(nameof(DuplicatedTitleBlock));

    public static string SectionTitleBlocks => Get(nameof(SectionTitleBlocks));

    public static string FieldBlock => Get(nameof(FieldBlock));

    public static string FieldCorner => Get(nameof(FieldCorner));

    public static string FieldOffsetX => Get(nameof(FieldOffsetX));

    public static string FieldOffsetY => Get(nameof(FieldOffsetY));

    public static string CornerBottomRight => Get(nameof(CornerBottomRight));

    public static string CornerBottomLeft => Get(nameof(CornerBottomLeft));

    public static string CornerTopRight => Get(nameof(CornerTopRight));

    public static string CornerTopLeft => Get(nameof(CornerTopLeft));

    public static string ActionUpdateFromLibrary => Get(nameof(ActionUpdateFromLibrary));

    public static string ActionUpdateAllFromLibrary => Get(nameof(ActionUpdateAllFromLibrary));

    public static string ActionRemove => Get(nameof(ActionRemove));

    public static string StepAddTitleBlock => Get(nameof(StepAddTitleBlock));

    public static string StepRemoveTitleBlock => Get(nameof(StepRemoveTitleBlock));

    public static string StepUpdateTitleBlocks => Get(nameof(StepUpdateTitleBlocks));

    public static string BlockOutsideArea => Get(nameof(BlockOutsideArea));

    public static string TitleBlockNotTurned => Get(nameof(TitleBlockNotTurned));

    public static string TitleBlockEditorTitle => Get(nameof(TitleBlockEditorTitle));

    public static string SectionSize => Get(nameof(SectionSize));

    public static string SavedTitleBlock => Get(nameof(SavedTitleBlock));

    public static string NeedATitleBlockId => Get(nameof(NeedATitleBlockId));

    public static string NeedANewTitleBlockId => Get(nameof(NeedANewTitleBlockId));

    public static string TitleBlockExists => Get(nameof(TitleBlockExists));

    public static string NoWritableLibrary => Get(nameof(NoWritableLibrary));

    public static string NoSuchTitleBlock => Get(nameof(NoSuchTitleBlock));

    public static string AlignLeft => Get(nameof(AlignLeft));

    public static string AlignCentreX => Get(nameof(AlignCentreX));

    public static string AlignRight => Get(nameof(AlignRight));

    public static string AlignTop => Get(nameof(AlignTop));

    public static string AlignCentreY => Get(nameof(AlignCentreY));

    public static string AlignBottom => Get(nameof(AlignBottom));

    public static string CopyStepInvalid => Get(nameof(CopyStepInvalid));

    public static string NewText => Get(nameof(NewText));

    public static string OutsidePaper => Get(nameof(OutsidePaper));

    public static string ReadOnlyFrame => Get(nameof(ReadOnlyFrame));

    public static string SectionLine => Get(nameof(SectionLine));

    public static string SectionRectangle => Get(nameof(SectionRectangle));

    public static string SectionText => Get(nameof(SectionText));

    public static string SectionTitleBlock => Get(nameof(SectionTitleBlock));

    public static string FieldX => Get(nameof(FieldX));

    public static string FieldY => Get(nameof(FieldY));

    public static string FieldX1 => Get(nameof(FieldX1));

    public static string FieldY1 => Get(nameof(FieldY1));

    public static string FieldX2 => Get(nameof(FieldX2));

    public static string FieldY2 => Get(nameof(FieldY2));

    public static string FieldLineWidth => Get(nameof(FieldLineWidth));

    public static string FieldColour => Get(nameof(FieldColour));

    public static string FieldFilled => Get(nameof(FieldFilled));

    public static string FieldText => Get(nameof(FieldText));

    public static string FieldLetterHeight => Get(nameof(FieldLetterHeight));

    public static string FieldAnchor => Get(nameof(FieldAnchor));

    public static string FieldRotation => Get(nameof(FieldRotation));

    public static string FieldMaxWidth => Get(nameof(FieldMaxWidth));

    public static string FieldInsert => Get(nameof(FieldInsert));

    public static string Yes => Get(nameof(Yes));

    public static string No => Get(nameof(No));

    public static string PenFrame => Get(nameof(PenFrame));

    public static string PenLight => Get(nameof(PenLight));

    public static string PenText => Get(nameof(PenText));

    public static string PenCaption => Get(nameof(PenCaption));

    public static string AnchorTopLeft => Get(nameof(AnchorTopLeft));

    public static string AnchorTopCenter => Get(nameof(AnchorTopCenter));

    public static string AnchorTopRight => Get(nameof(AnchorTopRight));

    public static string AnchorMiddleLeft => Get(nameof(AnchorMiddleLeft));

    public static string AnchorCenter => Get(nameof(AnchorCenter));

    public static string AnchorMiddleRight => Get(nameof(AnchorMiddleRight));

    public static string AnchorBottomLeft => Get(nameof(AnchorBottomLeft));

    public static string AnchorBottomCenter => Get(nameof(AnchorBottomCenter));

    public static string AnchorBottomRight => Get(nameof(AnchorBottomRight));

    public static string SearchHint => Get(nameof(SearchHint));

    public static string ChipAll => Get(nameof(ChipAll));

    public static string ChipProject => Get(nameof(ChipProject));

    public static string ChipLibrary => Get(nameof(ChipLibrary));

    public static string ChipShipped => Get(nameof(ChipShipped));

    public static string ActionNew => Get(nameof(ActionNew));

    public static string ActionDuplicate => Get(nameof(ActionDuplicate));

    public static string ActionDelete => Get(nameof(ActionDelete));

    public static string ActionSetDefault => Get(nameof(ActionSetDefault));

    public static string ActionNewProjectDefault => Get(nameof(ActionNewProjectDefault));

    public static string ActionNewProjectDefaultTip => Get(nameof(ActionNewProjectDefaultTip));

    public static string PillNewProjects => Get(nameof(PillNewProjects));

    public static string NewProjectDefaultDone => Get(nameof(NewProjectDefaultDone));

    public static string ActionUseLibrary => Get(nameof(ActionUseLibrary));

    public static string ActionImport => Get(nameof(ActionImport));

    public static string ActionExport => Get(nameof(ActionExport));

    public static string PillDefault => Get(nameof(PillDefault));

    public static string PillRevisions => Get(nameof(PillRevisions));

    public static string UsedPages => Get(nameof(UsedPages));

    public static string NotUsed => Get(nameof(NotUsed));

    public static string PaperLine => Get(nameof(PaperLine));

    public static string OrientationLandscape => Get(nameof(OrientationLandscape));

    public static string OrientationPortrait => Get(nameof(OrientationPortrait));

    public static string Empty => Get(nameof(Empty));

    public static string DeleteLibraryQuestion => Get(nameof(DeleteLibraryQuestion));

    public static string DeleteProjectQuestion => Get(nameof(DeleteProjectQuestion));

    public static string DeleteConfirm => Get(nameof(DeleteConfirm));

    public static string DeleteCancel => Get(nameof(DeleteCancel));

    public static string DeletedLibrary => Get(nameof(DeletedLibrary));

    public static string RemovedProject => Get(nameof(RemovedProject));

    public static string BlockedUsed => Get(nameof(BlockedUsed));

    public static string BlockedDefault => Get(nameof(BlockedDefault));

    public static string NothingToDelete => Get(nameof(NothingToDelete));

    public static string NoProject => Get(nameof(NoProject));

    public static string DefaultDone => Get(nameof(DefaultDone));

    public static string UseLibraryDone => Get(nameof(UseLibraryDone));

    public static string Saved => Get(nameof(Saved));

    public static string SavedProject => Get(nameof(SavedProject));

    public static string Exported => Get(nameof(Exported));

    public static string Imported => Get(nameof(Imported));

    public static string ImportExists => Get(nameof(ImportExists));

    public static string ImportFailed => Get(nameof(ImportFailed));

    public static string FormId => Get(nameof(FormId));

    public static string FormName => Get(nameof(FormName));

    public static string FormNameVi => Get(nameof(FormNameVi));

    public static string FormDescription => Get(nameof(FormDescription));

    public static string FormSaveTo => Get(nameof(FormSaveTo));

    public static string FormThisProject => Get(nameof(FormThisProject));

    public static string FormPaper => Get(nameof(FormPaper));

    public static string FormOrientation => Get(nameof(FormOrientation));

    public static string FormWidth => Get(nameof(FormWidth));

    public static string FormHeight => Get(nameof(FormHeight));

    public static string FormMarginLeft => Get(nameof(FormMarginLeft));

    public static string FormMarginTop => Get(nameof(FormMarginTop));

    public static string FormMarginRight => Get(nameof(FormMarginRight));

    public static string FormMarginBottom => Get(nameof(FormMarginBottom));

    public static string FormStrip => Get(nameof(FormStrip));

    public static string FormZoneColumns => Get(nameof(FormZoneColumns));

    public static string FormZoneRows => Get(nameof(FormZoneRows));

    public static string FormCancel => Get(nameof(FormCancel));

    public static string FormIdTaken => Get(nameof(FormIdTaken));

    public static string FormIdProjectTaken => Get(nameof(FormIdProjectTaken));

    public static string FormIdEmpty => Get(nameof(FormIdEmpty));

    public static string FormIdInvalid => Get(nameof(FormIdInvalid));

    public static string FormRevisionRowsInvalid => Get(nameof(FormRevisionRowsInvalid));

    public static string ActionRemoveProject => Get(nameof(ActionRemoveProject));

    public static string UndoDefault => Get(nameof(UndoDefault));

    public static string NewDialogTitle => Get(nameof(NewDialogTitle));

    public static string NewBlankPaper => Get(nameof(NewBlankPaper));

    public static string NewPaperSize => Get(nameof(NewPaperSize));

    public static string NewCopySuffix => Get(nameof(NewCopySuffix));

    public static string NewStepOf => Get(nameof(NewStepOf));

    public static string NewStepStart => Get(nameof(NewStepStart));

    public static string NewStepTitleBlock => Get(nameof(NewStepTitleBlock));

    public static string NewStepName => Get(nameof(NewStepName));

    public static string NewChooseStart => Get(nameof(NewChooseStart));

    public static string NewNeedName => Get(nameof(NewNeedName));

    public static string NewBadId => Get(nameof(NewBadId));

    public static string NewKeepTitleBlocks => Get(nameof(NewKeepTitleBlocks));

    public static string NewNoTitleBlock => Get(nameof(NewNoTitleBlock));

    public static string NewNoTitleBlockDetail => Get(nameof(NewNoTitleBlockDetail));

    public static string NewBlockSize => Get(nameof(NewBlockSize));

    public static string NewDesignTitleBlock => Get(nameof(NewDesignTitleBlock));

    public static string NewDesignTitleBlockDetail => Get(nameof(NewDesignTitleBlockDetail));

    public static string NewCorner => Get(nameof(NewCorner));

    public static string NewBack => Get(nameof(NewBack));

    public static string NewNext => Get(nameof(NewNext));

    public static string NewCreate => Get(nameof(NewCreate));

    public static string NewChangeId => Get(nameof(NewChangeId));

    public static string NewSaveToHint => Get(nameof(NewSaveToHint));

    public static string NewPreview => Get(nameof(NewPreview));

    public static string StructureTitle => Get(nameof(StructureTitle));

    public static string FieldsTitle => Get(nameof(FieldsTitle));

    public static string FieldAddOwn => Get(nameof(FieldAddOwn));

    public static string FieldNameEn => Get(nameof(FieldNameEn));

    public static string FieldNameVi => Get(nameof(FieldNameVi));

    public static string FieldChoicesHint => Get(nameof(FieldChoicesHint));

    public static string FieldKeep => Get(nameof(FieldKeep));

    public static string FieldCancel => Get(nameof(FieldCancel));

    public static string FieldChange => Get(nameof(FieldChange));

    public static string FieldNeedsName => Get(nameof(FieldNeedsName));

    public static string FieldNeedsChoices => Get(nameof(FieldNeedsChoices));

    public static string FieldOwnerTip => Get(nameof(FieldOwnerTip));

    public static string FieldOwnerPage => Get(nameof(FieldOwnerPage));

    public static string FieldOwnerProject => Get(nameof(FieldOwnerProject));

    public static string FieldOwnerBoth => Get(nameof(FieldOwnerBoth));

    public static string FieldOwnerAutomatic => Get(nameof(FieldOwnerAutomatic));

    public static string FieldKindText => Get(nameof(FieldKindText));

    public static string FieldKindDate => Get(nameof(FieldKindDate));

    public static string FieldKindChoice => Get(nameof(FieldKindChoice));

    public static string FieldsIsoNote => Get(nameof(FieldsIsoNote));

    public static string FieldShared => Get(nameof(FieldShared));

    public static string FieldPlacePrompt => Get(nameof(FieldPlacePrompt));

    public static string EditPlaceField => Get(nameof(EditPlaceField));

    public static string EditRemoveField => Get(nameof(EditRemoveField));

    public static string EditDefineField => Get(nameof(EditDefineField));

    public static string StructureElements => Get(nameof(StructureElements));

    public static string StructureAsInLibrary => Get(nameof(StructureAsInLibrary));

    public static string StructureNewerInLibrary => Get(nameof(StructureNewerInLibrary));

    public static string StructureOwnCopy => Get(nameof(StructureOwnCopy));

    public static string StructureBlock => Get(nameof(StructureBlock));

    public static string FrameEditNoEditor => Get(nameof(FrameEditNoEditor));

    public static string FrameEditUnknown => Get(nameof(FrameEditUnknown));

    public static string FrameEditCopyStepPrompt => Get(nameof(FrameEditCopyStepPrompt));

    public static string Format(string text, params object[] values) => string.Format(CultureInfo.CurrentCulture, text, values);

    private static string Get(string key) => Resources.GetString(key, CultureInfo.CurrentUICulture) ?? key;
}
