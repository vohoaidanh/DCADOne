// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Immutable;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Model;
using Dcad.Sdk.Library;

namespace Dcad.Sdk.Ui;

/// <summary>
/// What the host application offers UI contributions (docs/15-extensibility.md section 2). Plugins read the open
/// project and change it only through commands on <see cref="Store"/> (section 3, rule 1: undo works).
/// </summary>
public interface IUiHost
{
    /// <summary>The open project, or null when none is open.</summary>
    DocumentStore? Store { get; }

    /// <summary>Raised when another project is opened (or closed): <see cref="Store"/> changed.</summary>
    event EventHandler? StoreChanged;

    IUiSelection Selection { get; }

    /// <summary>
    /// The app's libraries (LB-02): the live catalog every project's commands read, the sources and their changes.
    /// <c>Store.Context.Parts</c> is the same catalog.
    /// </summary>
    ILibraryService Library { get; }

    /// <summary>Small values a module keeps between runs (D-71); a host without a settings file keeps them in memory.</summary>
    IModuleSettings Settings => NoSettings;

    /// <summary>CR-23, CR-24: what a new project starts with (a company's locations and units), kept by the app; a host that
    /// keeps none gives the built-in defaults and ignores a change.</summary>
    Dcad.Core.Model.NewProjectDefaults NewProjectDefaults
    {
        get => Dcad.Core.Model.NewProjectDefaults.BuiltIn;
        set
        {
        }
    }

    private static IModuleSettings NoSettings { get; } = new InMemoryModuleSettings();

    /// <summary>Feedback shown in the command line history.</summary>
    void Report(string message);

    /// <summary>Reports a message of the given severity; a host that does not tell them apart just reports it.</summary>
    void Report(string message, MessageSeverity severity) => Report(message);

    /// <summary>The status bar's snap field (SC-STAT-02): what the pointer snaps to; null when nothing. A host without a
    /// status bar ignores it.</summary>
    void SetSnapStatus(string? text)
    {
    }

    /// <summary>The status bar's zoom field (SH-13), formatted by whoever knows it; null when no page is active.</summary>
    void SetZoomStatus(string? text)
    {
    }

    /// <summary>The status bar's grid field (SH-13): the step of the active page's grid.</summary>
    void SetGridStatus(double stepMm)
    {
    }

    /// <summary>CR-20 (SH-05): the command whose tool runs on the active document now (WIRE, PLACEPART, TEXT...), null = the
    /// default Select. The ribbon shows that command's items pressed, so the user sees which tool is in hand. A host without a
    /// ribbon ignores it.</summary>
    void SetActiveTool(string? commandName)
    {
    }

    /// <summary>The status bar's cursor field (SH-13): the pointer's position on a page, formatted by whoever knows its
    /// units; null when the pointer is not over one. A host without a status bar ignores it.</summary>
    void SetCursorStatus(string? text)
    {
    }

    /// <summary>The name of the command waiting for typed input (e.g. "DELETE" asking Y/N), or null when the command
    /// line is idle.</summary>
    string? ActiveCommand { get; }

    /// <summary>Raised when <see cref="ActiveCommand"/> changes.</summary>
    event EventHandler? ActiveCommandChanged;

    /// <summary>The last command line submitted (what an empty Enter repeats), or null.</summary>
    string? LastCommand { get; }

    /// <summary>DP-02 (D-107): what an empty Enter repeats from now on - the full command line of what the user just
    /// did, e.g. <c>PLACEPART ref/micro-relay-12v</c> after a part was chosen in a dialog, so Enter takes the same part
    /// in hand again. None by default (a shell with no command line).</summary>
    void RepeatWith(string commandLine)
    {
    }

    /// <summary>
    /// Asks a question on the command line on behalf of <paramref name="commandName"/> (e.g. a drawing tool finding a
    /// second wire on a pin, or a command's own step asking for confirmation): it ends whatever command was waiting,
    /// including the one asking, and the next typed line goes to <paramref name="answer"/>, which returns a follow-up
    /// prompt or null when done.
    /// </summary>
    void Ask(string commandName, string prompt, Func<string, string?> answer);

    /// <summary><see cref="Ask(string, string, Func{string, string?})"/> for a question with a few one-letter answers
    /// (<paramref name="choiceKeys"/>, "SAC"): pressing one of those letters on the drawing answers it at once, with no Enter.
    /// A host without that keeps the typed answer.</summary>
    void Ask(string commandName, string prompt, string choiceKeys, Func<string, string?> answer) => Ask(commandName, prompt, answer);

    /// <summary>CR-30: <see cref="Ask(string, string, Func{string, string?})"/> with the answers the project already has,
    /// offered in a list to pick from (the user may still type another). A host without a list keeps the typed answer.</summary>
    void Ask(string commandName, string prompt, IReadOnlyList<CommandValue> values, Func<string, string?> answer) => Ask(commandName, prompt, answer);

    /// <summary>Runs a command line as if typed ("ROTATE", "ZOOM E"): a menu item or button of a module reaches the
    /// same command objects the command line does (docs/07-ui-ux.md section 4).</summary>
    void RunCommand(string commandLine);

    /// <summary>Shows a dialog modally over the main window (in the desktop app: an Avalonia window) and completes when
    /// it closes; the dialog's own view model holds the answer. A dialog that cannot be shown (not a window) is reported
    /// and the task completes as if it was cancelled - it never throws into the caller.</summary>
    Task ShowDialogAsync(object dialog);

    /// <summary>P9: the tabs of a part's detail every module and plugin gives, in their order. None by default.</summary>
    IReadOnlyList<Library.IPartSectionContribution> PartSections => [];

    /// <summary>P9: the file formats a table of library data is written in - the built-in CSV first, then the plugins' (the
    /// Excel plugin's xlsx).</summary>
    IReadOnlyList<Reports.IReportRenderer> ReportRenderers => [new Reports.CsvReportRenderer()];

    /// <summary>Opens File ▸ Settings on the page with this id (<see cref="ISettingsPage.Id"/>), or on its first page
    /// when the id is null or unknown (D-71). Completes when the dialog closes; a host without one does nothing.</summary>
    Task ShowSettingsAsync(string? pageId = null) => Task.CompletedTask;

    /// <summary>D-109: the Properties dialog for <paramref name="items"/> - the same property contributions as the column, as
    /// pages, applied on OK / Apply as one undo step. None by default (a host without a window).</summary>
    Task ShowPropertiesAsync(IReadOnlyCollection<EntityRef> items) => Task.CompletedTask;

    /// <summary>SH-09: while a tool runs, the Properties panel shows its options (null = none). A factory, because a control is
    /// made only when the panel shows it; the content is an Avalonia control in the app.</summary>
    void ShowToolOptions(Func<object>? content);

    /// <summary>Shows a tab of the left column by id, opening the column if it is closed; a panel placed Bottom (its
    /// <see cref="IPanelContribution.Id"/>) shows as the Output tab it is.</summary>
    void ShowNavigationTab(string tabId);

    /// <summary>The New device dialog, with <paramref name="part"/> already chosen when given (DL-02): the command
    /// NEWDEVICE &lt;part id&gt; of whichever module owns it (D-74), so the shell knows no dialog of a module.</summary>
    void NewDevice(PartId? part) => RunCommand(part is { } id ? $"NEWDEVICE {id}" : "NEWDEVICE");

    /// <summary>Opens (or activates) a registered view; <paramref name="key"/> picks the item of a per-item view (e.g. a sheet id).</summary>
    void OpenView(string viewId, string? key = null);

    /// <summary>Closes the tab of that view or document kind and item, if open (e.g. a page whose sheet was deleted).</summary>
    void CloseView(string viewId, string? key = null);

    /// <summary>The document tab the user works in (the last one activated), or null when no document tab is active
    /// (e.g. the Welcome tab). Commands that act on "the current page" read it; a panel never becomes it.</summary>
    DocumentRef? ActiveDocument { get; }

    /// <summary>Raised when <see cref="ActiveDocument"/> changes.</summary>
    event EventHandler? ActiveDocumentChanged;

    /// <summary>Raised when a document tab closes (also one whose content was never created): release what was kept for
    /// it (a page's editor).</summary>
    event EventHandler<DocumentRef>? DocumentClosed;

    /// <summary>The status bar's drawing aids (docs/ui SH-13), the shell's setting for every drawing document.</summary>
    DrawingModes DrawingModes { get; }

    /// <summary>Raised when <see cref="DrawingModes"/> changes.</summary>
    event EventHandler? DrawingModesChanged;

    /// <summary>Shows the shared selection where it is drawn ("click to zoom to entity", cross-probing), asking the
    /// document kinds (<see cref="IDocumentKind.Reveal"/>, the active document's first). False (and reported) when
    /// nothing selected is drawn anywhere.</summary>
    bool RevealSelection();
}

/// <summary>An open document tab: its view or document kind id and the item it shows (null for a single-instance kind).</summary>
public sealed record DocumentRef(string Kind, string? Key);

/// <summary>Drawing aids: <paramref name="Grid"/> snaps points to the grid (F7), <paramref name="Snap"/> to objects
/// (F3), <paramref name="Ortho"/> constrains moves and vertices to horizontal / vertical (F8).</summary>
public readonly record struct DrawingModes(bool Grid, bool Snap, bool Ortho, bool ShowGrid = true, bool ShowMarkers = true);

/// <summary>The selection shared by every view, by entity id (docs/07-ui-ux.md section 3).</summary>
public interface IUiSelection
{
    /// <summary>Everything selected (CORE-E1); the typed sets are views of it.</summary>
    IReadOnlySet<EntityRef> Entities { get; }

    IReadOnlySet<DeviceId> Devices { get; }

    IReadOnlySet<WireId> Wires { get; }

    IReadOnlySet<SymbolInstanceId> Symbols { get; }

    SheetId? Sheet { get; }

    event EventHandler? Changed;

    /// <summary>Who made the latest change: the <c>origin</c> given to
    /// <see cref="SelectEntities(SelectionTarget, object?)"/> (null for the host's own changes, e.g. dropping deleted
    /// entities). Read it in a <see cref="Changed"/> handler: a view that publishes its picks with itself as the origin
    /// ignores its own changes and mirrors everyone else's.</summary>
    object? ChangeOrigin { get; }

    /// <summary>Makes <paramref name="target"/> the selection in every view (it replaces the whole selection), naming
    /// who picked it (see <see cref="ChangeOrigin"/>). Ids that do not exist in the open project are dropped.</summary>
    void SelectEntities(SelectionTarget target, object? origin = null);

    /// <summary>Makes these devices and wires the selection in every view.</summary>
    void SelectEntities(IEnumerable<DeviceId> devices, IEnumerable<WireId> wires) => SelectEntities(devices, wires, origin: null);

    /// <summary>Makes these devices and wires the selection in every view, naming who picked them (see <see cref="ChangeOrigin"/>).</summary>
    void SelectEntities(IEnumerable<DeviceId> devices, IEnumerable<WireId> wires, object? origin) =>
        SelectEntities(new SelectionTarget { Devices = devices.ToImmutableHashSet(), Wires = wires.ToImmutableHashSet() }, origin);
}

/// <summary>
/// A selection to make (<see cref="IUiSelection.SelectEntities(SelectionTarget, object?)"/>): devices and wires
/// (selected in every view), symbols (the drawn instances, on whichever pages they are), a page itself, and any other
/// entity by its reference (a label, a text, a plugin's entity).
/// </summary>
public sealed class SelectionTarget
{
    public IReadOnlySet<DeviceId> Devices { get; init; } = ImmutableHashSet<DeviceId>.Empty;

    public IReadOnlySet<WireId> Wires { get; init; } = ImmutableHashSet<WireId>.Empty;

    public IReadOnlySet<SymbolInstanceId> Symbols { get; init; } = ImmutableHashSet<SymbolInstanceId>.Empty;

    public SheetId? Sheet { get; init; }

    public IReadOnlySet<EntityRef> Entities { get; init; } = ImmutableHashSet<EntityRef>.Empty;
}
