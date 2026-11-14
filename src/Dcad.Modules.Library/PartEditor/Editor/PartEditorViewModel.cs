// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Canvas.Rendering;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Library.Catalog;
using Dcad.Modules.Library.PartEditor.Editing;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>A line of the Checks pane (PE-08); a click opens the section that shows its field.</summary>
public sealed record CheckRow(PartCheckSeverity Severity, string Message, string? Field)
{
    public bool IsError => Severity == PartCheckSeverity.Error;
}

/// <summary>
/// The part editor tab (PE-01…PE-03): a frame over one <see cref="PartEditSession"/> - the sections of
/// <see cref="PartEditorSections.All"/>, the Checks pane, the preview, and the actions of
/// <see cref="PartEditorActions.All"/>. It keeps its own history and is saved on its own (D-81), so the shell's
/// Ctrl+Z / Ctrl+Y / Ctrl+S act on it while it is active. Nothing here edits the part except through the session.
/// </summary>
public sealed partial class PartEditorViewModel : ObservableObject, IEditHistory, ISaveableDocument, IDocumentTitle, IDisposable
{
    private readonly IUiHost _host;
    private readonly Func<IPartSaveTarget, Core.PartId, bool> _isTaken;

    [ObservableProperty]
    private PartEditorSection? _selectedSection;

    [ObservableProperty]
    private string? _message;

    [ObservableProperty]
    private bool _isError;

    [ObservableProperty]
    private string? _selectedRole;

    [ObservableProperty]
    private SymbolDef? _preview;

    public PartEditorViewModel(IUiHost host, PartEditSession session, Func<IPartSaveTarget, Core.PartId, bool>? isTaken = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(session);
        _host = host;
        Session = session;
        _isTaken = isTaken ?? ((_, _) => false);
        var context = new PartEditorContext(session, host.Library);
        Sections = [.. PartEditorSections.All.Select(make => make(context))];
        _selectedSection = Sections.Count > 0 ? Sections[0] : null;
        Actions = PartEditorActions.All(this);
        Session.Changed += OnSessionChanged;
        Refresh();
    }

    public event EventHandler? HistoryChanged;

    public event EventHandler? DirtyChanged;

    public event EventHandler? TitleChanged;

    /// <summary>A check was clicked: the view focuses the field with this key in the selected section.</summary>
    public event EventHandler<string>? FocusRequested;

    public PartEditSession Session { get; }

    public IReadOnlyList<PartEditorSection> Sections { get; }

    public IReadOnlyList<PartEditorAction> Actions { get; }

    public ObservableCollection<CheckRow> Checks { get; } = [];

    public ObservableCollection<string> Roles { get; } = [];

    public bool HasRoles => Roles.Count > 1;

    public bool IsReadOnly => Session.IsReadOnly;

    /// <summary>PE-03: "acme/f-20 · My library · revision 3".</summary>
    public string Header => string.Join("  ·  ", Session.Draft.Id.Value, Session.Target.Name,
        LibraryStrings.Format(LibraryStrings.EditorRevision, Session.Draft.Revision.ToString(CultureInfo.InvariantCulture)));

    /// <summary>The MPN, with ● while there are unsaved changes (PE-01).</summary>
    public string Title => (Session.IsDirty ? "● " : string.Empty) + (string.IsNullOrWhiteSpace(Session.Draft.Mpn) ? Session.Draft.Id.Value : Session.Draft.Mpn);

    public bool HasMessage => !string.IsNullOrEmpty(Message);

    public bool IsDirty => Session.IsDirty;

    public bool CanUndo => Session.CanUndo;

    public bool CanRedo => Session.CanRedo;

    public string? UndoDescription => Session.UndoDescription;

    public string? RedoDescription => Session.RedoDescription;

    public void Undo() => Session.Undo();

    public void Redo() => Session.Redo();

    /// <summary>PE-02: the checks, a new part's id not taken in its target, then the target. Said in the editor and as a
    /// toast; false when it did not save.</summary>
    public async Task<bool> SaveAsync()
    {
        var result = await Session.SaveAsync([new ChecksStep(), new IdFreeStep(_isTaken)]).ConfigureAwait(true);
        if (!result.Succeeded)
        {
            if (!string.IsNullOrEmpty(result.Message))
            {
                Show(result.Message, error: true);
            }

            return false;
        }

        var saved = result.Part ?? Session.Draft;
        var text = LibraryStrings.Format(LibraryStrings.EditorSaved, saved.Mpn, saved.Revision, Session.Target.Name);
        Show(text, error: false);
        _host.Report(text, MessageSeverity.Success);
        return true;
    }

    /// <summary>Place (PE-03): a saved part, a project open; the page takes it in hand (another module's command, D-70).</summary>
    public bool CanPlace => !Session.IsDirty && _host.Store is not null;

    public void Place() => _host.RunCommand($"PLACEPART {Session.Draft.Id}");

    /// <summary>Save as / Duplicate to edit (PE-01, PE-03): the New part dialog as a copy of the draft.</summary>
    public Task SaveAsAsync() => PartEditorOpening.NewPartAsync(_host, copyOf: Session.Draft);

    [RelayCommand]
    private void GoToCheck(CheckRow row)
    {
        if (row.Field is not { } field)
        {
            return;
        }

        if (Sections.FirstOrDefault(s => s.Shows(field)) is { } section)
        {
            SelectedSection = section;
        }

        FocusRequested?.Invoke(this, field);
    }

    public void Dispose() => Session.Changed -= OnSessionChanged;

    private void Show(string text, bool error)
    {
        Message = text;
        IsError = error;
        OnPropertyChanged(nameof(HasMessage));
    }

    partial void OnSelectedRoleChanged(string? value) => UpdatePreview();

    private void OnSessionChanged(object? sender, EventArgs e)
    {
        Refresh();
        HistoryChanged?.Invoke(this, EventArgs.Empty);
        DirtyChanged?.Invoke(this, EventArgs.Empty);
        TitleChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Refresh()
    {
        var part = Session.Draft;
        foreach (var section in Sections)
        {
            section.Refresh(part, !Session.IsReadOnly);
        }

        Checks.Clear();
        foreach (var check in Session.Checks)
        {
            Checks.Add(new CheckRow(check.Severity, check.Message, check.Field));
        }

        var roles = part.SymbolMaps.Select(m => m.Role).Distinct(StringComparer.Ordinal).ToList();
        if (!roles.SequenceEqual(Roles))
        {
            Roles.Clear();
            foreach (var role in roles)
            {
                Roles.Add(role);
            }

            OnPropertyChanged(nameof(HasRoles));
        }

        if (SelectedRole is null || !Roles.Contains(SelectedRole))
        {
            SelectedRole = Roles.FirstOrDefault();
        }

        UpdatePreview();
        foreach (var action in Actions)
        {
            action.Refresh();
        }

        OnPropertyChanged(nameof(Header));
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(IsDirty));
        OnPropertyChanged(nameof(CanPlace));
    }

    /// <summary>PE-03: the chosen role as drawn (the project's or the libraries' symbol), else the generated box.</summary>
    private void UpdatePreview()
    {
        var part = Session.Draft;
        var document = _host.Store?.Current ?? ProjectDocument.Create("preview", DateTimeOffset.UnixEpoch);
        Preview = SelectedRole is { } role
            ? SymbolResolver.Find(document, _host.Library.Catalog, part, role) ?? Previews.Generated(part)
            : Previews.Generated(part);
    }
}
