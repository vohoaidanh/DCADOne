// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Library.Catalog;
using Dcad.Modules.Library.PartEditor.Editor;
using Dcad.Modules.Library.PartEditor.Views;
using Dock.Model.Core;

namespace Dcad.App.Tests;

/// <summary>PE-01, PE-02 through the shell (S4 b): NEWPART, the editor tab, its own Undo and Save, the project target.</summary>
public sealed class PartEditorShellTests
{
    private const string PartEditorKind = "library.part";

    /// <summary>Answers the New part dialog like a user: maker, number, This project, Create.</summary>
    private sealed class NewPartAnswers(string maker, string number) : Dcad.App.Services.IDialogService
    {
        public int Asked { get; private set; }

        public Task ShowAsync(object dialog)
        {
            if (dialog is NewPartDialog { DataContext: NewPartViewModel viewModel })
            {
                Asked++;
                viewModel.Maker = maker;
                viewModel.PartNumber = number;
                viewModel.SelectedCategory = viewModel.Categories.Single(c => c.Value == PartCategory.Fuse.Value);
                viewModel.SelectedTarget = viewModel.Targets.Single(t => t.Value == LibraryIndex.ProjectId);
                viewModel.CreateCommand.Execute(null);
            }

            return Task.CompletedTask;
        }
    }

    private static MainWindowViewModel Shell(Dcad.App.Services.IDialogService dialogs)
    {
        var shell = new MainWindowViewModel(
            new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")),
            dialogs: dialogs);
        shell.Session.Store = new DocumentStore(ProjectDocument.Create("t", DateTimeOffset.UnixEpoch), CommandContext.Default);
        Assert.True(shell.Session.Store.Execute(new AddSheet(new Sheet { Id = SheetId.New(), Number = 1, TemplateId = SheetTemplateDefaults.A3LandscapeId })).Succeeded);
        return shell;
    }

    private static PartEditorViewModel EditorTab(MainWindowViewModel shell, string key)
    {
        var tab = Tabs(shell.Layout).Single(d => d.Id == $"View:{PartEditorKind}:{key}");
        var content = Assert.IsType<Func<IServiceProvider, object>>(((Dock.Model.Avalonia.Controls.Document)tab).Content)(null!);
        return Assert.IsType<PartEditorViewModel>(((PartEditorView)content).DataContext);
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
    public async Task NewPart_OpensTheEditor_ItsUndoIsTheEditors_AndSavingPutsThePartInTheProject()
    {
        var dialogs = new NewPartAnswers("ACME", "F-20");
        var shell = Shell(dialogs);
        var store = shell.Session.Store!;
        var projectCouldUndo = store.CanUndo;

        shell.CommandLine.Invoke("NEWPART");
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(1, dialogs.Asked);
        var editor = EditorTab(shell, "@project|acme/f-20");
        Assert.Equal("● F-20", editor.Title);
        Assert.Contains(shell.Ribbon.VisibleContextTabs, t => t.Id == Dcad.Modules.Library.PartEditor.Editor.PartEditorRibbon.DrawTabId); // D-84
        editor.Sections.OfType<GeneralSection>().Single().Fields.Single(f => f.Key == "description").Value = "Blade fuse 20 A";

        Assert.True(shell.UndoCommand.CanExecute(null)); // the editor's step, not the project's
        shell.UndoCommand.Execute(null);
        Assert.Equal(string.Empty, editor.Session.Draft.Description);
        Assert.Equal(projectCouldUndo, store.CanUndo);

        await shell.SaveCommand.ExecuteAsync(null);
        Assert.True(store.Current.LocalParts.ContainsKey(PartId.Parse("acme/f-20")));
        Assert.Equal("F-20", editor.Title);
    }

    [AvaloniaFact]
    public void EditPart_OnABuiltInPart_OpensItReadOnly()
    {
        var shell = Shell(new NewPartAnswers("x", "y"));

        shell.CommandLine.Invoke("EDITPART dcad/splice");

        var editor = EditorTab(shell, "@builtin|dcad/splice");
        Assert.True(editor.IsReadOnly);
    }

    [AvaloniaFact]
    public void AnEditorOfAProjectPart_ClosesWithTheProject_OneOfALibraryPartStays()
    {
        var shell = Shell(new NewPartAnswers("x", "y"));
        Assert.True(shell.Session.Store!.Execute(new Dcad.Core.Commands.Parts.AddLocalPart(BuiltInParts.All.First(p => p.Id == BuiltInParts.Splice) with { Id = PartId.Parse("acme/sp"), Mpn = "SP" })).Succeeded);
        shell.CommandLine.Invoke("EDITPART acme/sp");
        shell.CommandLine.Invoke("EDITPART dcad/splice");

        shell.Session.Store = null;

        Assert.DoesNotContain(Tabs(shell.Layout), d => d.Id == $"View:{PartEditorKind}:@project|acme/sp");
        Assert.Contains(Tabs(shell.Layout), d => d.Id == $"View:{PartEditorKind}:@builtin|dcad/splice");
    }

    [AvaloniaFact]
    public void TheLibraryAndTheEditor_ShowOnlyTheirOwnRibbonTabs_AndAPageBringsTheWorkbenchTabsBack()
    {
        var shell = Shell(new NewPartAnswers("x", "y"));
        var all = shell.Ribbon.VisibleTabs.Select(t => t.Id).ToList();
        Assert.Contains("home", all);

        shell.CommandLine.Invoke("LIBRARY");
        Assert.Equal(["library", "view", "help"], shell.Ribbon.VisibleTabs.Select(t => t.Id)); // D-91
        Assert.Equal("library", shell.Ribbon.SelectedTab?.Id);

        shell.CommandLine.Invoke("EDITPART dcad/splice");
        Assert.Equal(["view", "help"], shell.Ribbon.VisibleTabs.Select(t => t.Id));
        Assert.Equal(2, shell.Ribbon.VisibleContextTabs.Count); // Component, Draw
        Assert.True(shell.Ribbon.SelectedTab?.IsContextual);
        Assert.DoesNotContain("·", shell.Ribbon.ContextCaption, StringComparison.Ordinal); // one caption, not two

        shell.OpenView("schematic.page", shell.Session.Store!.Current.Sheets.Keys.First().ToString());
        Assert.Equal(all, shell.Ribbon.VisibleTabs.Select(t => t.Id));
        Assert.Empty(shell.Ribbon.VisibleContextTabs);
    }

    [AvaloniaFact]
    public void TheEditorHeader_NamesThePart_SaysWhatIsLeft_AndGoesToIt()
    {
        var shell = Shell(new NewPartAnswers("ACME", "F-20"));
        shell.CommandLine.Invoke("NEWPART");
        Dispatcher.UIThread.RunJobs();
        var editor = EditorTab(shell, "@project|acme/f-20");

        Assert.Equal("F-20", editor.HeaderTitle); // D-92
        Assert.EndsWith("acme/f-20", editor.Breadcrumb, StringComparison.Ordinal);
        Assert.Equal(editor.Checks.Count == 0, editor.IsComplete);
        if (!editor.IsComplete)
        {
            var asked = 0;
            editor.ChecksRequested += (_, _) => asked++;
            editor.GoToFirstCheckCommand.Execute(null);
            Assert.Equal(1, asked);
        }
    }
}
