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

    public static string CannotWrite => Get(nameof(CannotWrite));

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

    public static string StatusTemplate => Get(nameof(StatusTemplate));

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

    public static string StartFromSymbol => Get(nameof(StartFromSymbol));

    public static string EditPartUnknown => Get(nameof(EditPartUnknown));

    public static string EditorChecks => Get(nameof(EditorChecks));

    public static string EditorDuplicateToEdit => Get(nameof(EditorDuplicateToEdit));

    public static string EditorPreview => Get(nameof(EditorPreview));

    public static string EditorRedo => Get(nameof(EditorRedo));

    public static string EditorRevision => Get(nameof(EditorRevision));

    public static string EditorSave => Get(nameof(EditorSave));

    public static string EditorSaveAs => Get(nameof(EditorSaveAs));

    public static string EditorSaved => Get(nameof(EditorSaved));

    public static string EditorTitle => Get(nameof(EditorTitle));

    public static string EditorUndo => Get(nameof(EditorUndo));

    public static string IdTaken => Get(nameof(IdTaken));

    public static string NewPartChoosePart => Get(nameof(NewPartChoosePart));

    public static string NewPartChooseSymbol => Get(nameof(NewPartChooseSymbol));

    public static string NewPartCreate => Get(nameof(NewPartCreate));

    public static string NewPartIdInvalid => Get(nameof(NewPartIdInvalid));

    public static string NewPartNoTarget => Get(nameof(NewPartNoTarget));

    public static string NewPartSaveIn => Get(nameof(NewPartSaveIn));

    public static string NewPartStartFrom => Get(nameof(NewPartStartFrom));

    public static string NewPartTitle => Get(nameof(NewPartTitle));

    public static string SectionGeneral => Get(nameof(SectionGeneral));

    public static string ActionEditPart => Get(nameof(ActionEditPart));

    public static string ActionNewPart => Get(nameof(ActionNewPart));

    /// <summary>Fills {0}, {1}… of a localized template in the UI culture.</summary>
    public static string Format(string template, params object?[] values)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(values);
        return string.Format(CultureInfo.CurrentCulture, template, values);
    }

    private static string Get(string key) => Resources.GetString(key, CultureInfo.CurrentUICulture) ?? key;
}
