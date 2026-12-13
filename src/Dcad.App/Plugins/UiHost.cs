// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Immutable;
using System.ComponentModel;
using System.Globalization;
using System.Text;
using Dcad.App.Localization;
using Dcad.App.Parts;
using Dcad.App.Selection;
using Dcad.App.ViewModels;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Model;
using Dcad.Sdk.Library;
using Dcad.Sdk.Ui;

namespace Dcad.App.Plugins;

/// <summary>What <see cref="UiHost"/> asks of the window shell: its tabs and where things are drawn.</summary>
public interface IShellViews
{
    void OpenView(string viewId, string? key);

    void CloseView(string viewId, string? key);

    void ShowNavigationTab(string tabId);

    void ShowToolOptions(Func<object>? content);

    /// <summary>Shows the current shared selection on a page; false when nothing selected is drawn anywhere.</summary>
    bool RevealSelection();

    Task ShowDialogAsync(object dialog);

    /// <summary>File ▸ Settings on one page (D-71); none by default (a shell without a window).</summary>
    Task ShowSettingsAsync(string? pageId) => Task.CompletedTask;

    /// <summary>D-109: the Properties dialog; none by default (a shell without a window).</summary>
    Task ShowPropertiesAsync(IReadOnlyCollection<EntityRef> items) => Task.CompletedTask;

    /// <summary>The status bar's cursor field (SH-13); null clears it.</summary>
    void ShowCursorStatus(string? text);

    /// <summary>The status bar's snap field (SC-STAT-02); null clears it.</summary>
    void ShowSnapStatus(string? text);

    /// <summary>The status bar's grid field (SH-13).</summary>
    void ShowGridStatus(double stepMm);

    /// <summary>The status bar's zoom field (SH-13); null clears it.</summary>
    void ShowZoomStatus(string? text);

    /// <summary>CR-20: the command whose tool runs on the active document (<see cref="IUiHost.SetActiveTool"/>).</summary>
    void ShowActiveTool(string? commandName)
    {
    }
}

/// <summary>
/// The desktop app as seen by UI contributions (M5-T13): the open project of <see cref="ProjectSessionViewModel"/>,
/// the shared <see cref="SelectionModel"/>, the command line (feedback, questions, the command waiting for input), and
/// the shell (opening and closing tabs, the active document, the drawing modes - the shell sets the last two).
/// Every event is raised one handler at a time behind a fault barrier: a handler that throws (a module or plugin bug)
/// is reported, and the other handlers and the app carry on.
/// </summary>
public sealed class UiHost : IUiHost, IUiSelection
{
    private static readonly CompositeFormat HandlerFailedFormat = CompositeFormat.Parse(Strings.HostEventHandlerFailed);
    private static readonly CompositeFormat DialogFailedFormat = CompositeFormat.Parse(Strings.HostDialogFailed);
    private readonly ProjectSessionViewModel _session;
    private readonly SelectionModel _selection;
    private readonly CommandLineViewModel _commandLine;
    private readonly IShellViews _shell;
    private DocumentRef? _activeDocument;
    private DrawingModes _drawingModes;

    public UiHost(
        ProjectSessionViewModel session,
        SelectionModel selection,
        CommandLineViewModel commandLine,
        IShellViews shell,
        ILibraryService? library = null,
        IModuleSettings? settings = null)
    {
        Settings = settings ?? new InMemoryModuleSettings();
        Library = library ?? new FixedLibraryService(session.Library);
        _session = session;
        _selection = selection;
        _commandLine = commandLine;
        _shell = shell;
        session.PropertyChanged += OnSessionPropertyChanged;
        commandLine.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(CommandLineViewModel.ActiveCommandName))
            {
                Raise(ActiveCommandChanged, nameof(ActiveCommandChanged));
            }
        };

        // One subscriber at a time: a nested change made by an earlier subscriber must not relabel the origin the later
        // subscribers of this change read.
        selection.Changed += (_, e) =>
        {
            ChangeOrigin = e.Origin;
            Raise(Changed, nameof(IUiSelection.Changed), () => ChangeOrigin = e.Origin);
        };
    }

    public event EventHandler? StoreChanged;

    public event EventHandler? Changed;

    public event EventHandler? ActiveCommandChanged;

    public event EventHandler? ActiveDocumentChanged;

    public event EventHandler? DrawingModesChanged;

    public event EventHandler<DocumentRef>? DocumentClosed;

    public object? ChangeOrigin { get; private set; }

    public DocumentStore? Store => _session.Store;

    public IUiSelection Selection => this;

    public ILibraryService Library { get; }

    public IModuleSettings Settings { get; }

    /// <summary>Set by the shell once the plugins are registered (P9).</summary>
    public IReadOnlyList<Dcad.Sdk.Library.IPartSectionContribution> PartSections { get; set; } = [];

    /// <summary>Set by the shell once the plugins are registered: the built-in CSV, then the plugins' formats (P9).</summary>
    public IReadOnlyList<Dcad.Sdk.Reports.IReportRenderer> ReportRenderers { get; set; } = [new Dcad.Sdk.Reports.CsvReportRenderer()];

    public NewProjectDefaults NewProjectDefaults
    {
        get => _session.NewProjectDefaults;
        set => _session.NewProjectDefaults = value;
    }

    public IReadOnlySet<EntityRef> Entities => _selection.Current.Items;

    public IReadOnlySet<DeviceId> Devices => _selection.Current.Devices;

    public IReadOnlySet<WireId> Wires => _selection.Current.Wires;

    public IReadOnlySet<SymbolInstanceId> Symbols => _selection.Current.Symbols;

    public SheetId? Sheet => _selection.Current.Sheet;

    public string? ActiveCommand => _commandLine.ActiveCommandName;

    public string? LastCommand => _commandLine.LastCommand;

    /// <summary>Set by the shell when a document tab is activated (or the active one closes).</summary>
    public DocumentRef? ActiveDocument
    {
        get => _activeDocument;
        set
        {
            if (_activeDocument != value)
            {
                _activeDocument = value;
                Raise(ActiveDocumentChanged, nameof(ActiveDocumentChanged));
            }
        }
    }

    /// <summary>Set by the shell from its status-bar toggles.</summary>
    public DrawingModes DrawingModes
    {
        get => _drawingModes;
        set
        {
            if (_drawingModes != value)
            {
                _drawingModes = value;
                Raise(DrawingModesChanged, nameof(DrawingModesChanged));
            }
        }
    }

    public void Report(string message) => _commandLine.Report(message);

    public void Report(string message, MessageSeverity severity) => _commandLine.Report(message, severity);

    public void SetCursorStatus(string? text) => _shell.ShowCursorStatus(text);

    public void SetSnapStatus(string? text) => _shell.ShowSnapStatus(text);

    public void SetGridStatus(double stepMm) => _shell.ShowGridStatus(stepMm);

    public void SetActiveTool(string? commandName) => _shell.ShowActiveTool(commandName);

    public void SetZoomStatus(string? text) => _shell.ShowZoomStatus(text);

    public void Ask(string commandName, string prompt, Func<string, string?> answer) => _commandLine.Ask(commandName, prompt, answer);

    public void Ask(string commandName, string prompt, string choiceKeys, Func<string, string?> answer) =>
        _commandLine.Ask(commandName, prompt, choiceKeys, answer);

    public void Ask(string commandName, string prompt, IReadOnlyList<CommandValue> values, Func<string, string?> answer) =>
        _commandLine.Ask(commandName, prompt, values, answer);

    public void RunCommand(string commandLine) => _commandLine.Invoke(commandLine);

    public void RepeatWith(string commandLine) => _commandLine.RepeatWith(commandLine);

    /// <summary>Behind the same fault barrier as <see cref="ShowDialogAsync"/>: a settings page that fails while the
    /// dialog is built or shown is reported, and the call ends like a closed dialog (D-71).</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031", Justification = "Fault barrier around contributed settings pages.")]
    public async Task ShowSettingsAsync(string? pageId = null)
    {
        try
        {
            await _shell.ShowSettingsAsync(pageId).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or StackOverflowException))
        {
            _commandLine.Report(string.Format(CultureInfo.CurrentCulture, DialogFailedFormat, "Settings", ex.Message), MessageSeverity.Error);
        }
    }

    /// <summary>D-109: behind the same fault barrier as <see cref="ShowDialogAsync"/>.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031", Justification = "Fault barrier around contributed property sections.")]
    public async Task ShowPropertiesAsync(IReadOnlyCollection<EntityRef> items)
    {
        try
        {
            await _shell.ShowPropertiesAsync(items).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or StackOverflowException))
        {
            _commandLine.Report(string.Format(CultureInfo.CurrentCulture, DialogFailedFormat, "Properties", ex.Message), MessageSeverity.Error);
        }
    }

    /// <summary>Behind a fault barrier: a module's async command step awaiting it has no command-line barrier around it
    /// any more, so a dialog that cannot be shown is reported here and ends like a cancelled one.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031", Justification = "Fault barrier around a contributed dialog.")]
    public async Task ShowDialogAsync(object dialog)
    {
        try
        {
            await _shell.ShowDialogAsync(dialog).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or StackOverflowException))
        {
            _commandLine.Report(string.Format(CultureInfo.CurrentCulture, DialogFailedFormat, dialog?.GetType().Name, ex.Message), MessageSeverity.Error);
        }
    }

    /// <summary>Called by the shell once a document tab has closed.</summary>
    public void OnDocumentClosed(DocumentRef document) =>
        Raise(DocumentClosed, nameof(DocumentClosed), handler => ((EventHandler<DocumentRef>)handler)(this, document));

    public void OpenView(string viewId, string? key = null) => _shell.OpenView(viewId, key);

    public void ShowToolOptions(Func<object>? content) => _shell.ShowToolOptions(content);

    public void ShowNavigationTab(string tabId) => _shell.ShowNavigationTab(tabId);

    public void CloseView(string viewId, string? key = null) => _shell.CloseView(viewId, key);

    public bool RevealSelection() => _shell.RevealSelection();

    /// <summary>Ids the open project does not have are dropped (a module or plugin cannot put stale ids into the shared
    /// selection; with no project open nothing is kept), and a selected symbol's device is selected too, as a canvas
    /// pick does (<see cref="SelectionSet.Symbols"/>). A pick without a named origin counts as the host's (still never
    /// null, so the App's own views, which ignore only their own changes, mirror it).</summary>
    public void SelectEntities(SelectionTarget target, object? origin = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (Store?.Current is not { } document)
        {
            _selection.Select(SelectionSet.Empty, origin ?? this);
            return;
        }

        // Selected symbols are looked up by id, page by page (never a scan of every symbol): only on the page the target
        // names when it holds them all - a canvas publishing its own picks - else on every page.
        // A symbol or a page given by reference counts as one given by its typed set, so it brings its device and the
        // selection never holds two pages.
        var requested = target.Entities.Where(e => e.Kind == EntityKind.Symbol).Select(e => new SymbolInstanceId(e.Id)).Concat(target.Symbols).ToHashSet();
        var named = target.Sheet ?? target.Entities.Where(e => e.Kind == EntityKind.Sheet).Select(e => new SheetId(e.Id))
            .Where(document.Sheets.ContainsKey).Select(id => (SheetId?)id).FirstOrDefault();
        var symbols = ImmutableHashSet.CreateBuilder<SymbolInstanceId>();
        var owners = new List<DeviceId>();
        if (requested.Count > 0)
        {
            IEnumerable<Sheet> pages = named is { } onlyPage && document.Sheets.TryGetValue(onlyPage, out var page)
                                       && requested.All(page.Symbols.ContainsKey)
                ? [page]
                : document.Sheets.Values;
            foreach (var candidate in pages)
            {
                foreach (var id in requested)
                {
                    if (candidate.Symbols.TryGetValue(id, out var symbol))
                    {
                        symbols.Add(id);
                        owners.Add(symbol.DeviceId); // a selected symbol brings its device, as a canvas click does
                    }
                }
            }
        }

        var others = new SelectionSet(target.Entities.Where(e => e.Kind is not (EntityKind.Symbol or EntityKind.Sheet)))
            .Prune(document, _selection.PluginKinds);
        _selection.Select(
            SelectionSet.Of(
                target.Devices.Where(document.Devices.ContainsKey).Concat(owners),
                target.Wires.Where(document.Wires.ContainsKey),
                symbols.ToImmutable(),
                named is { } sheet && document.Sheets.ContainsKey(sheet) ? sheet : null,
                others.Items),
            origin ?? this);
    }

    private void OnSessionPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ProjectSessionViewModel.Store))
        {
            Raise(StoreChanged, nameof(StoreChanged));
        }
    }

    private void Raise(EventHandler? handlers, string eventName, Action? before = null) =>
        Raise(handlers, eventName, handler => ((EventHandler)handler)(this, EventArgs.Empty), before);

    /// <summary>The fault barrier for host events: each handler runs on its own (after <paramref name="before"/>), and
    /// one that throws is reported instead of stopping the rest or reaching the app.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031", Justification = "Fault barrier around module and plugin handlers.")]
    private void Raise(Delegate? handlers, string eventName, Action<Delegate> invoke, Action? before = null)
    {
        if (handlers is null)
        {
            return;
        }

        foreach (var handler in handlers.GetInvocationList())
        {
            before?.Invoke();
            try
            {
                invoke(handler);
            }
            catch (Exception ex) when (ex is not (OutOfMemoryException or StackOverflowException))
            {
                _commandLine.ReportFromApp(string.Format(CultureInfo.CurrentCulture, HandlerFailedFormat, eventName, ex.Message), MessageSeverity.Error);
            }
        }
    }
}
