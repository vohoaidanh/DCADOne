// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Headless.XUnit;
using Dcad.App.Services;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;
using Dcad.Sdk.Plugins;
using Dcad.Sdk.Ui;
using Dock.Model.Core;

namespace Dcad.App.Tests;

/// <summary>PE-02, D-81 (CORE-F6): Undo / Redo / Save and the "save changes?" question follow the active tab that keeps
/// its own history or is saved on its own; otherwise they act on the project.</summary>
public sealed class ShellEditRoutingTests
{
    /// <summary>An editor tab's view model: a counter with its own undo history, saved on its own.</summary>
    private sealed class Editor : IEditHistory, ISaveableDocument, IDocumentTitle
    {
        private readonly Stack<int> _undo = new();
        private readonly Stack<int> _redo = new();

        public int Value { get; private set; }

        public int Saves { get; private set; }

        public bool SaveSucceeds { get; set; } = true;

        public bool IsDirty { get; private set; }

        public bool CanUndo => _undo.Count > 0;

        public bool CanRedo => _redo.Count > 0;

        public string? UndoDescription => CanUndo ? "Add one" : null;

        public string? RedoDescription => CanRedo ? "Add one" : null;

        public string Title => "Part f-20";

        public event EventHandler? HistoryChanged;

        public event EventHandler? DirtyChanged;

        public event EventHandler? TitleChanged;

        public void Add()
        {
            _undo.Push(Value);
            _redo.Clear();
            Value++;
            Changed(true);
        }

        public void Undo()
        {
            _redo.Push(Value);
            Value = _undo.Pop();
            Changed(true);
        }

        public void Redo()
        {
            _undo.Push(Value);
            Value = _redo.Pop();
            Changed(true);
        }

        public Task<bool> SaveAsync()
        {
            Saves++;
            if (SaveSucceeds)
            {
                Changed(false);
            }

            return Task.FromResult(SaveSucceeds);
        }

        private void Changed(bool dirty)
        {
            IsDirty = dirty;
            HistoryChanged?.Invoke(this, EventArgs.Empty);
            DirtyChanged?.Invoke(this, EventArgs.Empty);
            TitleChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private sealed class EditorKind(Editor editor) : IDocumentKind
    {
        public string Workspace => UiScopes.AllWorkspaces;

        public string Id => "test.editor";

        public string Title => "Editor";

        public bool IsPerItem => false;

        public object CreateContent(IUiHost host, string? key) => new Avalonia.Controls.TextBlock { DataContext = editor };
    }

    private sealed class EditorPlugin(Editor editor) : IDcadPlugin
    {
        public string Id => "test.editor";

        public void Register(IPluginRegistry registry) => registry.DocumentKinds.Add(new EditorKind(editor));
    }

    private sealed class Answers(UnsavedChangesChoice answer) : IProjectDialogService
    {
        public List<string> AskedAbout { get; } = [];

        public Task<string?> PickNewProjectFolderAsync() => Task.FromResult<string?>(null);

        public Task<string?> PickOpenFolderAsync() => Task.FromResult<string?>(null);

        public Task<string?> PickSaveAsFolderAsync() => Task.FromResult<string?>(null);

        public Task<UnsavedChangesChoice> ConfirmUnsavedChangesAsync() => Task.FromResult(UnsavedChangesChoice.Discard);

        public Task<UnsavedChangesChoice> ConfirmUnsavedChangesAsync(string documentName)
        {
            AskedAbout.Add(documentName);
            return Task.FromResult(answer);
        }
    }

    private static (MainWindowViewModel Shell, IDockable Tab, Answers Dialogs) Open(Editor editor, UnsavedChangesChoice answer = UnsavedChangesChoice.Cancel)
    {
        var dialogs = new Answers(answer);
        var shell = new MainWindowViewModel(
            new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")),
            dialogs,
            plugins: [new EditorPlugin(editor)]);
        shell.Session.Store = new DocumentStore(ProjectDocument.Create("t", DateTimeOffset.UnixEpoch), CommandContext.Default);
        Assert.True(shell.Session.Store.Execute(new AddSheet(new Sheet { Id = SheetId.New(), Number = 1, TemplateId = SheetTemplateDefaults.A3LandscapeId })).Succeeded);
        shell.OpenView("test.editor");
        var tab = Tabs(shell.Layout).Single(d => d.Id == "View:test.editor");
        _ = Assert.IsType<Func<IServiceProvider, object>>(((Dock.Model.Avalonia.Controls.Document)tab).Content)(null!); // shown: content made
        return (shell, tab, dialogs);
    }

    private static IEnumerable<IDockable> Tabs(IDockable dockable)
    {
        yield return dockable;
        if (dockable is IDock { VisibleDockables: { } children })
        {
            foreach (var child in children.SelectMany(Tabs))
            {
                yield return child;
            }
        }
    }

    [AvaloniaFact]
    public void UndoAndRedo_ActOnTheActiveEditor_NotOnTheProject()
    {
        var editor = new Editor();
        var (shell, _, _) = Open(editor);
        var projectSteps = shell.Session.Store!.CanUndo;
        Assert.False(shell.UndoCommand.CanExecute(null)); // the editor has nothing to undo, though the project has

        editor.Add();
        Assert.True(shell.UndoCommand.CanExecute(null));
        Assert.Contains("Add one", shell.UndoTooltip, StringComparison.Ordinal);

        shell.UndoCommand.Execute(null);
        Assert.Equal(0, editor.Value);
        Assert.Equal(projectSteps, shell.Session.Store.CanUndo); // the project's history is untouched
        shell.RedoCommand.Execute(null);
        Assert.Equal(1, editor.Value);
    }

    [AvaloniaFact]
    public async Task Save_SavesTheActiveEditor_NotTheProject()
    {
        var editor = new Editor();
        var (shell, _, _) = Open(editor);
        editor.Add();

        await shell.SaveCommand.ExecuteAsync(null);

        Assert.Equal(1, editor.Saves);
        Assert.False(editor.IsDirty);
    }

    [AvaloniaFact]
    public void ClosingADirtyEditor_Asks_AndCancelKeepsItOpen()
    {
        var editor = new Editor();
        var (shell, tab, dialogs) = Open(editor, UnsavedChangesChoice.Cancel);
        editor.Add();

        shell.CloseView("test.editor");

        Assert.Equal(["Part f-20"], dialogs.AskedAbout);
        Assert.Contains(tab, Tabs(shell.Layout));
    }

    [AvaloniaFact]
    public void ClosingADirtyEditor_DontSave_ClosesIt_AndAFailedSaveKeepsIt()
    {
        var discarded = new Editor();
        var (shell, tab, _) = Open(discarded, UnsavedChangesChoice.Discard);
        discarded.Add();
        shell.CloseView("test.editor");
        Assert.DoesNotContain(tab, Tabs(shell.Layout));

        var failing = new Editor { SaveSucceeds = false };
        var (other, otherTab, _) = Open(failing, UnsavedChangesChoice.Save);
        failing.Add();
        other.CloseView("test.editor");
        Assert.Equal(1, failing.Saves);
        Assert.Contains(otherTab, Tabs(other.Layout));
    }

    [AvaloniaFact]
    public async Task ClosingTheApp_AsksTheDirtyEditorFirst_AndItsCancelKeepsEverything()
    {
        var editor = new Editor();
        var (shell, _, dialogs) = Open(editor, UnsavedChangesChoice.Cancel);
        editor.Add();

        Assert.False(await shell.ResolveEverythingAsync());
        Assert.Equal(["Part f-20"], dialogs.AskedAbout);
        Assert.NotNull(shell.Session.Store);
    }

    [AvaloniaFact]
    public async Task ClosingTheProject_DoesNotAskAboutAnEditorThatStaysOpen()
    {
        // The test editor is not a per-item tab of the project: it outlives the project (like a library part's editor).
        var editor = new Editor();
        var (shell, _, dialogs) = Open(editor, UnsavedChangesChoice.Cancel);
        editor.Add();

        Assert.True(await shell.Session.ResolveUnsavedChangesAsync());
        Assert.Empty(dialogs.AskedAbout);
    }
}
