// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Resources;
using Dcad.Core.Library;

namespace Dcad.App.Localization;

/// <summary>
/// Thin wrapper over the embedded <c>Resources/Strings.resx</c> (en, neutral) and
/// <c>Strings.vi.resx</c> (vi satellite) resources, bindable from XAML via <c>x:Static</c>.
/// Reads <see cref="CultureInfo.CurrentUICulture"/>, set once at startup from
/// <see cref="Settings.AppSettings.Language"/> (M5-T2: language switch applies on restart).
/// </summary>
public static class Strings
{
    private static readonly ResourceManager Resources = new("Dcad.App.Resources.Strings", typeof(Strings).Assembly);

    public static string MenuFile => Get(nameof(MenuFile));

    public static string MenuFileNewProject => Get(nameof(MenuFileNewProject));

    public static string MenuFileOpen => Get(nameof(MenuFileOpen));

    public static string MenuFileSave => Get(nameof(MenuFileSave));

    public static string MenuFileSaveAs => Get(nameof(MenuFileSaveAs));

    public static string MenuFileRecent => Get(nameof(MenuFileRecent));

    public static string MenuFileRecentEmpty => Get(nameof(MenuFileRecentEmpty));

    public static string MenuExit => Get(nameof(MenuExit));

    public static string MenuEdit => Get(nameof(MenuEdit));

    public static string MenuEditUndo => Get(nameof(MenuEditUndo));

    public static string MenuEditRedo => Get(nameof(MenuEditRedo));

    public static string MenuView => Get(nameof(MenuView));

    public static string MenuHelp => Get(nameof(MenuHelp));

    public static string MenuViewTheme => Get(nameof(MenuViewTheme));

    public static string MenuViewThemeLight => Get(nameof(MenuViewThemeLight));

    public static string MenuViewThemeDark => Get(nameof(MenuViewThemeDark));

    public static string MenuViewThemeSystem => Get(nameof(MenuViewThemeSystem));

    public static string MenuViewLanguage => Get(nameof(MenuViewLanguage));

    public static string MenuViewLanguageEnglish => Get(nameof(MenuViewLanguageEnglish));

    public static string MenuViewLanguageVietnamese => Get(nameof(MenuViewLanguageVietnamese));

    public static string MenuViewPanels => Get(nameof(MenuViewPanels));

    public static string MenuViewPanelsProject => Get(nameof(MenuViewPanelsProject));

    public static string MenuViewPanelsProperties => Get(nameof(MenuViewPanelsProperties));

    public static string MenuViewPanelsMessages => Get(nameof(MenuViewPanelsMessages));

    public static string MenuViewPanelsCommand => Get(nameof(MenuViewPanelsCommand));

    public static string PanelProjectTitle => Get(nameof(PanelProjectTitle));

    public static string PanelProjectBody => Get(nameof(PanelProjectBody));

    public static string PanelPropertiesTitle => Get(nameof(PanelPropertiesTitle));

    public static string PanelPropertiesBody => Get(nameof(PanelPropertiesBody));

    public static string PanelMessagesTitle => Get(nameof(PanelMessagesTitle));

    public static string PanelMessagesBody => Get(nameof(PanelMessagesBody));

    public static string PanelCommandTitle => Get(nameof(PanelCommandTitle));

    public static string PanelCommandBody => Get(nameof(PanelCommandBody));

    public static string WelcomeTitle => Get(nameof(WelcomeTitle));

    public static string WelcomeTagline => Get(nameof(WelcomeTagline));

    public static string WelcomeStart => Get(nameof(WelcomeStart));

    public static string WelcomeNewProject => Get(nameof(WelcomeNewProject));

    public static string WelcomeOpenProject => Get(nameof(WelcomeOpenProject));

    public static string WelcomeRecent => Get(nameof(WelcomeRecent));

    public static string WelcomeHelp => Get(nameof(WelcomeHelp));

    public static string WelcomeUserGuide => Get(nameof(WelcomeUserGuide));

    public static string WelcomeUserGuideLater => Get(nameof(WelcomeUserGuideLater));

    public static string StatusReady => Get(nameof(StatusReady));

    public static string StatusSaving => Get(nameof(StatusSaving));

    public static string MenuInsert => Get(nameof(MenuInsert));

    public static string MenuInsertSheet => Get(nameof(MenuInsertSheet));

    public static string StatusGrid => Get(nameof(StatusGrid));

    public static string StatusSnap => Get(nameof(StatusSnap));

    public static string StatusOrtho => Get(nameof(StatusOrtho));

    public static string StatusZoom => Get(nameof(StatusZoom));

    public static string StatusLanguageRestartNotice => Get(nameof(StatusLanguageRestartNotice));

    public static string UnsavedChangesTitle => Get(nameof(UnsavedChangesTitle));

    public static string UnsavedChangesMessage => Get(nameof(UnsavedChangesMessage));

    public static string UnsavedChangesSave => Get(nameof(UnsavedChangesSave));

    public static string UnsavedChangesDiscard => Get(nameof(UnsavedChangesDiscard));

    public static string UnsavedChangesCancel => Get(nameof(UnsavedChangesCancel));

    public static string MenuDevice => Get(nameof(MenuDevice));

    public static string MenuDeviceNewDevice => Get(nameof(MenuDeviceNewDevice));

    public static string DeviceColumnTag => Get(nameof(DeviceColumnTag));

    public static string DeviceColumnDescription => Get(nameof(DeviceColumnDescription));

    public static string DeviceColumnPart => Get(nameof(DeviceColumnPart));

    public static string DeviceColumnValue => Get(nameof(DeviceColumnValue));

    public static string DeviceAssignCommercialPart => Get(nameof(DeviceAssignCommercialPart));

    public static string DeviceColumnLocation => Get(nameof(DeviceColumnLocation));

    public static string DeviceColumnParent => Get(nameof(DeviceColumnParent));

    public static string NewDeviceTitle => Get(nameof(NewDeviceTitle));

    public static string NewDeviceSearchPlaceholder => Get(nameof(NewDeviceSearchPlaceholder));

    public static string NewDeviceTemporaryTwoPin => Get(nameof(NewDeviceTemporaryTwoPin));

    public static string NewDeviceTemporaryDevice => Get(nameof(NewDeviceTemporaryDevice));

    public static string NewDeviceTag => Get(nameof(NewDeviceTag));

    public static string NewDeviceDescription => Get(nameof(NewDeviceDescription));

    public static string NewDeviceLocation => Get(nameof(NewDeviceLocation));

    public static string NewDeviceLocationNone => Get(nameof(NewDeviceLocationNone));

    public static string NewDevicePinCount => Get(nameof(NewDevicePinCount));

    public static string NewDeviceCreate => Get(nameof(NewDeviceCreate));

    public static string NewDeviceCancel => Get(nameof(NewDeviceCancel));

    public static string NewDeviceTagTaken => Get(nameof(NewDeviceTagTaken));

    public static string NewDevicePinCountInvalid => Get(nameof(NewDevicePinCountInvalid));

    public static string PropertiesNothingSelected => Get(nameof(PropertiesNothingSelected));

    public static string PropertiesMixed => Get(nameof(PropertiesMixed));

    public static string PropertiesYes => Get(nameof(PropertiesYes));

    public static string PropertiesNo => Get(nameof(PropertiesNo));

    public static string PropertiesDevice => Get(nameof(PropertiesDevice));

    public static string PropertiesWire => Get(nameof(PropertiesWire));

    public static string PropertiesSymbol => Get(nameof(PropertiesSymbol));

    public static string PropertiesSheet => Get(nameof(PropertiesSheet));

    public static string PropertiesWireNumber => Get(nameof(PropertiesWireNumber));

    public static string PropertiesWireNumberLocked => Get(nameof(PropertiesWireNumberLocked));

    public static string PropertiesWireFrom => Get(nameof(PropertiesWireFrom));

    public static string PropertiesWireTo => Get(nameof(PropertiesWireTo));

    public static string PropertiesWireCsa => Get(nameof(PropertiesWireCsa));

    public static string PropertiesWireColor => Get(nameof(PropertiesWireColor));

    public static string PropertiesWireSignal => Get(nameof(PropertiesWireSignal));

    public static string PropertiesWireType => Get(nameof(PropertiesWireType));

    public static string PropertiesWireTwist => Get(nameof(PropertiesWireTwist));

    public static string PropertiesWireShield => Get(nameof(PropertiesWireShield));

    public static string PropertiesWireRouting => Get(nameof(PropertiesWireRouting));

    public static string PropertiesRoutingAuto => Get(nameof(PropertiesRoutingAuto));

    public static string PropertiesRoutingManual => Get(nameof(PropertiesRoutingManual));

    public static string PropertiesWireSegments => Get(nameof(PropertiesWireSegments));

    public static string PropertiesSpliceDetail => Get(nameof(PropertiesSpliceDetail));

    public static string PropertiesSpliceWires => Get(nameof(PropertiesSpliceWires));

    public static string PropertiesOffSheet => Get(nameof(PropertiesOffSheet));

    public static string PropertiesOffSheetOther => Get(nameof(PropertiesOffSheetOther));

    public static string PropertiesOffSheetDirection => Get(nameof(PropertiesOffSheetDirection));

    public static string PropertiesDirectionLeft => Get(nameof(PropertiesDirectionLeft));

    public static string PropertiesDirectionRight => Get(nameof(PropertiesDirectionRight));

    public static string PropertiesDirectionUp => Get(nameof(PropertiesDirectionUp));

    public static string PropertiesDirectionDown => Get(nameof(PropertiesDirectionDown));

    public static string PropertiesPage => Get(nameof(PropertiesPage));

    public static string PropertiesWireMarker => Get(nameof(PropertiesWireMarker));

    public static string PropertiesSymbolDevice => Get(nameof(PropertiesSymbolDevice));

    public static string PropertiesSymbolVariant => Get(nameof(PropertiesSymbolVariant));

    public static string PropertiesVariantGenerated => Get(nameof(PropertiesVariantGenerated));

    public static string PropertiesSymbolSecondLine => Get(nameof(PropertiesSymbolSecondLine));

    public static string PropertiesSecondLineNone => Get(nameof(PropertiesSecondLineNone));

    public static string PropertiesSecondLineDescription => Get(nameof(PropertiesSecondLineDescription));

    public static string PropertiesSecondLinePart => Get(nameof(PropertiesSecondLinePart));

    public static string PropertiesSecondLineValue => Get(nameof(PropertiesSecondLineValue));

    public static string PropertiesSymbolRotation => Get(nameof(PropertiesSymbolRotation));

    public static string PropertiesSymbolMirrored => Get(nameof(PropertiesSymbolMirrored));

    public static string PropertiesSheetNumber => Get(nameof(PropertiesSheetNumber));

    public static string PropertiesSheetTitle => Get(nameof(PropertiesSheetTitle));

    public static string PropertiesSheetTemplate => Get(nameof(PropertiesSheetTemplate));

    public static string PropertiesSheetDrawnBy => Get(nameof(PropertiesSheetDrawnBy));

    public static string PropertiesSheetCheckedBy => Get(nameof(PropertiesSheetCheckedBy));

    public static string PropertiesSheetDate => Get(nameof(PropertiesSheetDate));

    public static string PropertiesSheetRevision => Get(nameof(PropertiesSheetRevision));

    public static string DrcRun => Get(nameof(DrcRun));

    public static string DrcSummary => Get(nameof(DrcSummary));

    public static string DrcStale => Get(nameof(DrcStale));

    public static string DrcNoProject => Get(nameof(DrcNoProject));

    public static string DrcNothingToShow => Get(nameof(DrcNothingToShow));

    public static string RevealNothingDrawn => Get(nameof(RevealNothingDrawn));

    public static string DrcSeverityError => Get(nameof(DrcSeverityError));

    public static string DrcSeverityWarning => Get(nameof(DrcSeverityWarning));

    public static string DrcSeverityInfo => Get(nameof(DrcSeverityInfo));

    public static string DrcColumnSeverity => Get(nameof(DrcColumnSeverity));

    public static string DrcColumnRule => Get(nameof(DrcColumnRule));

    public static string DrcColumnMessage => Get(nameof(DrcColumnMessage));

    public static string RecoveryTitle => Get(nameof(RecoveryTitle));

    public static string RecoveryMessage => Get(nameof(RecoveryMessage));

    public static string RecoveryRecover => Get(nameof(RecoveryRecover));

    public static string RecoveryDiscard => Get(nameof(RecoveryDiscard));

    public static string RecoveryLater => Get(nameof(RecoveryLater));

    public static string SettingsTitle => Get(nameof(SettingsTitle));

    public static string SettingsGeneralTitle => Get(nameof(SettingsGeneralTitle));

    public static string SettingsClose => Get(nameof(SettingsClose));

    public static string SettingsResetPage => Get(nameof(SettingsResetPage));

    public static string SettingsResetAll => Get(nameof(SettingsResetAll));

    public static string SettingsResetFailed => Get(nameof(SettingsResetFailed));

    public static string SettingsAutosaveMinutes => Get(nameof(SettingsAutosaveMinutes));

    public static string SettingsUndoLimit => Get(nameof(SettingsUndoLimit));

    public static string SettingsAppliesLater => Get(nameof(SettingsAppliesLater));

    public static string SettingsCadTyping => Get(nameof(SettingsCadTyping));

    public static string MenuEditSettings => Get(nameof(MenuEditSettings));

    public static string MenuViewViews => Get(nameof(MenuViewViews));

    public static string MenuTools => Get(nameof(MenuTools));

    /// <summary>Tooltip line of a ribbon item that a later plan step delivers; {0} = the step id (U3.5).</summary>
    public static string RibbonNotAvailableYet => Get(nameof(RibbonNotAvailableYet));

    public static string PartColumnMpn => Get(nameof(PartColumnMpn));

    public static string PartColumnManufacturer => Get(nameof(PartColumnManufacturer));

    public static string PartColumnDescription => Get(nameof(PartColumnDescription));

    public static string PartColumnCategory => Get(nameof(PartColumnCategory));

    public static string PartColumnSource => Get(nameof(PartColumnSource));

    public static string PartCategoryAll => Get(nameof(PartCategoryAll));

    public static string PartSourceProject => Get(nameof(PartSourceProject));

    public static string PartSourceLibrary => Get(nameof(PartSourceLibrary));

    public static string PartSourceBuiltIn => Get(nameof(PartSourceBuiltIn));

    /// <summary>Display name of a part category (falls back to its value for one without a translation, such as a plugin's).</summary>
    public static string PartCategoryName(PartCategory category)
    {
        var value = category.Value;
        var key = value.Length == 0 ? value : char.ToUpperInvariant(value[0]) + value[1..];
        return Resources.GetString("PartCategory" + key, CultureInfo.CurrentUICulture) ?? value;
    }

    /// <summary>Left column navigation tab (SH-08).</summary>
    public static string NavTabDesign => Get(nameof(NavTabDesign));

    /// <summary>Filter box of a navigation tab.</summary>
    public static string NavFilter => Get(nameof(NavFilter));

    public static string NavCollapse => Get(nameof(NavCollapse));

    public static string NavPin => Get(nameof(NavPin));

    public static string OutputPin => Get(nameof(OutputPin));

    /// <summary>Properties panel tabs (SH-09).</summary>
    public static string PropertiesTabTool => Get(nameof(PropertiesTabTool));

    public static string PropertiesTabProps => Get(nameof(PropertiesTabProps));

    public static string PropertiesTabDisplay => Get(nameof(PropertiesTabDisplay));

    public static string PropertiesTabHistory => Get(nameof(PropertiesTabHistory));

    public static string HistoryStart => Get(nameof(HistoryStart));

    /// <summary>Content of a shell tab a later plan step delivers; {0} = the step id.</summary>
    public static string PlaceholderLater => Get(nameof(PlaceholderLater));

    /// <summary>Output panel tabs (SH-12).</summary>
    public static string OutputTabOutput => Get(nameof(OutputTabOutput));

    public static string OutputTabFind => Get(nameof(OutputTabFind));

    public static string OutputTabHistory => Get(nameof(OutputTabHistory));

    public static string OutputSourceCommand => Get(nameof(OutputSourceCommand));

    public static string OutputSourceApp => Get(nameof(OutputSourceApp));

    public static string OutputToggle => Get(nameof(OutputToggle));

    /// <summary>Status bar fields (SH-13).</summary>
    public static string StatusSelected => Get(nameof(StatusSelected));

    public static string StatusGridSize => Get(nameof(StatusGridSize));

    public static string StatusDrc => Get(nameof(StatusDrc));

    public static string StatusDrcIssues => Get(nameof(StatusDrcIssues));

    /// <summary>Toasts (SH-16); {0} = time or reason.</summary>
    public static string ToastSaved => Get(nameof(ToastSaved));

    public static string ToastSaveFailed => Get(nameof(ToastSaveFailed));

    /// <summary>Workspace selector (SH-04): the workspaces whose modules do not exist yet.</summary>
    public static string WorkspaceHarness => Get(nameof(WorkspaceHarness));

    public static string WorkspaceLayout => Get(nameof(WorkspaceLayout));

    public static string WorkspaceHarnessLater => Get(nameof(WorkspaceHarnessLater));

    public static string WorkspaceLayoutLater => Get(nameof(WorkspaceLayoutLater));

    /// <summary>Title bar command search (SH-15, U2.4).</summary>
    public static string SearchCommands => Get(nameof(SearchCommands));

    /// <summary>Quick Access toolbar (SH-03).</summary>
    public static string QatSave => Get(nameof(QatSave));

    public static string QatUndo => Get(nameof(QatUndo));

    public static string QatRedo => Get(nameof(QatRedo));

    public static string QatCustomize => Get(nameof(QatCustomize));

    /// <summary>Window buttons (SH-02).</summary>
    public static string WindowMinimize => Get(nameof(WindowMinimize));

    public static string WindowMaximize => Get(nameof(WindowMaximize));

    public static string WindowClose => Get(nameof(WindowClose));

    /// <summary>Command palette (SH-15): group of a typed command that has no ribbon item.</summary>
    public static string PaletteGroupCommand => Get(nameof(PaletteGroupCommand));

    public static string PalettePlaceholder => Get(nameof(PalettePlaceholder));

    public static string PaletteEmpty => Get(nameof(PaletteEmpty));

    /// <summary>File backstage (SH-07) Info / New / Recent pages.</summary>
    public static string BackstageNoProject => Get(nameof(BackstageNoProject));

    public static string BackstageFolder => Get(nameof(BackstageFolder));

    public static string BackstagePages => Get(nameof(BackstagePages));

    public static string BackstageDevices => Get(nameof(BackstageDevices));

    public static string BackstageWires => Get(nameof(BackstageWires));

    public static string BackstageEmptyProject => Get(nameof(BackstageEmptyProject));

    public static string BackstageEmptyProjectHint => Get(nameof(BackstageEmptyProjectHint));

    public static string BackstageFromTemplate => Get(nameof(BackstageFromTemplate));

    public static string BackstageFromTemplateHint => Get(nameof(BackstageFromTemplateHint));

    public static string BackstageNoRecent => Get(nameof(BackstageNoRecent));

    public static string BackstageBack => Get(nameof(BackstageBack));

    /// <summary>Language names as each language writes itself (SH-VIEW-09: English / Tiếng Việt), in every UI language.</summary>
    public static string LanguageNameEnglish => Get(nameof(LanguageNameEnglish));

    public static string LanguageNameVietnamese => Get(nameof(LanguageNameVietnamese));

    /// <summary>The File tab that opens the backstage (SH-07).</summary>
    public static string FileTab => Get(nameof(FileTab));

    /// <summary>Command palette (SH-15): group of a registered view (Devices, Wires, plugin views).</summary>
    public static string PaletteGroupView => Get(nameof(PaletteGroupView));

    /// <summary>Help sheets (SH-17, SH-HELP-02…04).</summary>
    public static string HelpShortcutsTitle => Get(nameof(HelpShortcutsTitle));

    public static string HelpCommandsTitle => Get(nameof(HelpCommandsTitle));

    public static string HelpAboutTitle => Get(nameof(HelpAboutTitle));

    public static string HelpGroupProject => Get(nameof(HelpGroupProject));

    public static string HelpGroupEdit => Get(nameof(HelpGroupEdit));

    public static string HelpGroupView => Get(nameof(HelpGroupView));

    public static string HelpGroupLayout => Get(nameof(HelpGroupLayout));

    public static string HelpGroupCommands => Get(nameof(HelpGroupCommands));

    public static string HelpScopeGlobal => Get(nameof(HelpScopeGlobal));

    public static string HelpUndo => Get(nameof(HelpUndo));

    public static string HelpRedo => Get(nameof(HelpRedo));

    public static string HelpCollapseRibbon => Get(nameof(HelpCollapseRibbon));

    public static string HelpTypeOnCanvas => Get(nameof(HelpTypeOnCanvas));

    public static string HelpRepeat => Get(nameof(HelpRepeat));

    public static string HelpCancel => Get(nameof(HelpCancel));

    public static string HelpKeyTips => Get(nameof(HelpKeyTips));

    public static string HelpFilter => Get(nameof(HelpFilter));

    public static string AboutLicence => Get(nameof(AboutLicence));

    public static string AboutIcons => Get(nameof(AboutIcons));

    public static string AboutComponents => Get(nameof(AboutComponents));

    public static string ReplaceProjectTitle => Get(nameof(ReplaceProjectTitle));

    /// <summary>Ask before New / Save As writes into a folder that already holds a project; {0} folder, {1} its project name.</summary>
    public static string ReplaceProjectMessage => Get(nameof(ReplaceProjectMessage));

    public static string ReplaceProjectReplace => Get(nameof(ReplaceProjectReplace));

    public static string ReplaceProjectCancel => Get(nameof(ReplaceProjectCancel));

    public static string PropertiesMixedSelection => Get(nameof(PropertiesMixedSelection));

    public static string PropertiesCountSymbol => Get(nameof(PropertiesCountSymbol));

    public static string PropertiesCountSymbols => Get(nameof(PropertiesCountSymbols));

    public static string PropertiesCountWire => Get(nameof(PropertiesCountWire));

    public static string PropertiesCountWires => Get(nameof(PropertiesCountWires));

    public static string PropertiesCountDevice => Get(nameof(PropertiesCountDevice));

    public static string PropertiesCountDevices => Get(nameof(PropertiesCountDevices));

    public static string PropertiesCountLabel => Get(nameof(PropertiesCountLabel));

    public static string PropertiesCountLabels => Get(nameof(PropertiesCountLabels));

    public static string PropertiesCountText => Get(nameof(PropertiesCountText));

    public static string PropertiesCountTexts => Get(nameof(PropertiesCountTexts));

    public static string PropertiesCountArrow => Get(nameof(PropertiesCountArrow));

    public static string PropertiesCountArrows => Get(nameof(PropertiesCountArrows));

    public static string PropertiesCountGraphic => Get(nameof(PropertiesCountGraphic));

    public static string PropertiesCountGraphics => Get(nameof(PropertiesCountGraphics));

    public static string PropertiesText => Get(nameof(PropertiesText));

    public static string PropertiesLabel => Get(nameof(PropertiesLabel));

    public static string PropertiesGraphic => Get(nameof(PropertiesGraphic));

    public static string PropertiesHeight => Get(nameof(PropertiesHeight));

    public static string PropertiesAlign => Get(nameof(PropertiesAlign));

    public static string PropertiesBold => Get(nameof(PropertiesBold));

    public static string PropertiesItalic => Get(nameof(PropertiesItalic));

    public static string PropertiesFrame => Get(nameof(PropertiesFrame));

    public static string PropertiesSignal => PropertiesWireSignal;

    public static string PropertiesNet => Get(nameof(PropertiesNet));

    public static string PropertiesShapeKind => Get(nameof(PropertiesShapeKind));

    public static string PropertiesLineWidth => Get(nameof(PropertiesLineWidth));

    public static string PropertiesDash => Get(nameof(PropertiesDash));

    public static string PropertiesStroke => Get(nameof(PropertiesStroke));

    public static string PropertiesFill => Get(nameof(PropertiesFill));

    public static string NewProjectTitle => Get(nameof(NewProjectTitle));

    public static string NewProjectName => Get(nameof(NewProjectName));

    public static string NewProjectFolder => Get(nameof(NewProjectFolder));

    public static string NewProjectBrowse => Get(nameof(NewProjectBrowse));

    public static string NewProjectCreate => Get(nameof(NewProjectCreate));

    public static string NewProjectDefaultName => Get(nameof(NewProjectDefaultName));

    public static string NewProjectNoName => Get(nameof(NewProjectNoName));

    public static string NewProjectNoFolder => Get(nameof(NewProjectNoFolder));

    public static string NewProjectBadName => Get(nameof(NewProjectBadName));

    /// <summary>The folder a new project would use holds other things; {0} the folder.</summary>
    public static string NewProjectFolderTaken => Get(nameof(NewProjectFolderTaken));

    /// <summary>Shown when a new project would land in a folder that became a project after the Replace check.</summary>
    public static string ProjectExistsError => Get(nameof(ProjectExistsError));

    /// <summary>A module or plugin panel / document tab whose content failed to load; {0} its title, {1} the error.</summary>
    public static string ContributionFailed => Get(nameof(ContributionFailed));

    /// <summary>A command that threw and was ended by the command line's fault barrier; {0} its name, {1} the error.</summary>
    public static string CommandFailed => Get(nameof(CommandFailed));

    /// <summary>UNDO / REDO with an argument that is not a number of steps; {0} = the command.</summary>
    public static string CommandExpectedSteps => Get(nameof(CommandExpectedSteps));

    public static string HostEventHandlerFailed => Get(nameof(HostEventHandlerFailed));

    public static string HostDialogFailed => Get(nameof(HostDialogFailed));

    public static string LibraryReadOnly => Get(nameof(LibraryReadOnly));

    public static string LibraryFolderMissing => Get(nameof(LibraryFolderMissing));

    public static string LibraryNoManifest => Get(nameof(LibraryNoManifest));

    public static string LibraryAlreadyListed => Get(nameof(LibraryAlreadyListed));

    public static string LibraryIdInvalid => Get(nameof(LibraryIdInvalid));

    public static string LibraryIdTaken => Get(nameof(LibraryIdTaken));

    public static string LibraryFolderNotEmpty => Get(nameof(LibraryFolderNotEmpty));

    public static string LibrarySourceUnknown => Get(nameof(LibrarySourceUnknown));

    public static string LibraryBundledFixed => Get(nameof(LibraryBundledFixed));

    public static string LibrarySymbolMissing => Get(nameof(LibrarySymbolMissing));

    public static string LibrarySymbolInUse => Get(nameof(LibrarySymbolInUse));

    public static string LibraryItemMissing => Get(nameof(LibraryItemMissing));

    public static string LibraryWriteFailed => Get(nameof(LibraryWriteFailed));

    public static string LibraryWatchFailed => Get(nameof(LibraryWatchFailed));

    public static string LibraryMyLibrary => Get(nameof(LibraryMyLibrary));

    private static string Get(string key) => Resources.GetString(key, CultureInfo.CurrentUICulture) ?? key;
}
