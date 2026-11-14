// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Dcad.App.Localization;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.App.Views;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;

namespace Dcad.App.Tests;

/// <summary>U2 gate, slice g4: the History tab of the Properties panel (SH-29).</summary>
public sealed class HistoryTabTests
{
    /// <summary>A project whose history is Add sheet 1, 2, 3 (the first page opens with the project).</summary>
    private static (MainWindowViewModel Shell, DocumentStore Store) WithThreeSteps()
    {
        var shell = new MainWindowViewModel(new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")));
        var store = new DocumentStore(ProjectDocument.Create("Test", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        for (var number = 1; number <= 3; number++)
        {
            AddPage(store, number);
        }

        shell.Session.Store = store;
        return (shell, store);
    }

    private static void AddPage(DocumentStore store, int number) =>
        Assert.True(store.Execute(new AddSheet(new Sheet { Id = SheetId.New(), Number = number, TemplateId = SheetTemplateDefaults.A3LandscapeId })).Succeeded);

    private static int[] Offsets(MainWindowViewModel shell) => [.. shell.History.Steps.Select(step => step.Offset)];

    [AvaloniaFact]
    public void TheRows_AreNewestOnTop_WithTheCurrentMarked_AndTheStartAtTheBottom()
    {
        var (shell, store) = WithThreeSteps();

        shell.ShowHistoryTabCommand.Execute(null);

        var steps = shell.History.Steps;
        Assert.Equal([.. store.UndoSteps, Strings.HistoryStart], steps.Select(step => step.Description));
        Assert.Equal([0, -1, -2, -3], Offsets(shell));
        Assert.True(steps[0].IsCurrent);
        Assert.False(steps[1].IsCurrent);
        Assert.False(steps[0].IsRedo);
    }

    [AvaloniaFact]
    public void ClickingAnOlderStep_UndoesToIt_AndANewerOne_RedoesToIt()
    {
        var (shell, store) = WithThreeSteps();
        var latest = store.Current;
        var changes = 0;
        store.DocumentChanged += (_, _) => changes++;
        shell.ShowHistoryTabCommand.Execute(null);

        shell.History.GoToCommand.Execute(shell.History.Steps[3]); // the start

        Assert.Empty(store.Current.Sheets);
        Assert.Equal(1, changes); // one change of the drawing, however far
        Assert.Equal([3, 2, 1, 0], Offsets(shell));
        Assert.True(shell.History.Steps[3].IsCurrent);
        Assert.True(shell.History.Steps[0].IsRedo);

        shell.History.GoToCommand.Execute(shell.History.Steps[1]);

        Assert.Equal(2, store.Current.Sheets.Count);
        Assert.Equal([1, 0, -1, -2], Offsets(shell));

        shell.History.GoToCommand.Execute(shell.History.Steps[0]);

        Assert.Same(latest, store.Current);
        Assert.Equal([0, -1, -2, -3], Offsets(shell));
    }

    [AvaloniaFact]
    public void ClickingTheCurrentStep_DoesNothing()
    {
        var (shell, store) = WithThreeSteps();
        var linesBefore = shell.CommandLine.History.Count;
        var current = store.Current;
        shell.ShowHistoryTabCommand.Execute(null);

        shell.History.GoToCommand.Execute(shell.History.Steps[0]);

        Assert.Same(current, store.Current);
        Assert.Equal(linesBefore, shell.CommandLine.History.Count);
    }

    [AvaloniaFact]
    public void ANewEdit_AddsItsRowOnTop_AndDropsTheUndoneOnes_KeepingTheRowObjects()
    {
        var (shell, store) = WithThreeSteps();
        shell.ShowHistoryTabCommand.Execute(null);
        var bottomRow = shell.History.Steps[3];

        shell.History.GoToCommand.Execute(shell.History.Steps[2]); // back to page 1: two undone
        AddPage(store, 7);

        Assert.Equal([0, -1, -2], Offsets(shell));
        Assert.Equal(store.UndoSteps, shell.History.Steps.Take(2).Select(step => step.Description));
        Assert.Same(bottomRow, shell.History.Steps[2]); // the list keeps its rows, so it keeps its scroll position
    }

    [AvaloniaFact]
    public void AClick_EndsARunningCommand_LikeTheUndoButton()
    {
        var (shell, _) = WithThreeSteps();
        shell.ShowHistoryTabCommand.Execute(null);
        shell.CommandLine.Ask("WIRE", "Waiting", _ => null);
        Assert.NotNull(shell.CommandLine.ActiveCommandName);

        shell.History.GoToCommand.Execute(shell.History.Steps[1]);

        Assert.Null(shell.CommandLine.ActiveCommandName);
        Assert.Equal(2, shell.Session.Store!.Current.Sheets.Count);
    }

    [AvaloniaFact]
    public void WhileHidden_NoRowsAreKept_AndShowingTheTabCatchesUp()
    {
        var (shell, store) = WithThreeSteps();
        Assert.Empty(shell.History.Steps);

        AddPage(store, 4);
        Assert.Empty(shell.History.Steps);

        shell.ShowHistoryTabCommand.Execute(null);
        Assert.Equal(5, shell.History.Steps.Count);

        shell.ShowPropsTabCommand.Execute(null);
        AddPage(store, 5);
        Assert.Equal(5, shell.History.Steps.Count); // stale, and off screen

        shell.ShowHistoryTabCommand.Execute(null);
        Assert.Equal(6, shell.History.Steps.Count);
    }

    [AvaloniaFact]
    public void TheTabInAHiddenPanelOrColumn_IsNotOnScreen_AndCatchesUpWhenItReturns()
    {
        var (shell, store) = WithThreeSteps();
        shell.ShowHistoryTabCommand.Execute(null);
        Assert.True(shell.History.IsShown);

        shell.IsPropertiesPaneVisible = false;
        Assert.False(shell.History.IsShown);
        AddPage(store, 4);
        Assert.Equal(4, shell.History.Steps.Count);

        shell.IsPropertiesPaneVisible = true;
        Assert.True(shell.History.IsShown);
        Assert.Equal(5, shell.History.Steps.Count);

        shell.IsProjectPaneVisible = false; // the left column holds no Properties (CR-10)
        Assert.True(shell.History.IsShown);

        shell.IsPropertiesPaneVisible = false;
        shell.SlideOutPropertiesCommand.Execute(null); // the collapsed right column slides out
        shell.ShowHistoryTabCommand.Execute(null);
        Assert.True(shell.History.IsShown);

        shell.HideSlidOutColumns();
        Assert.False(shell.History.IsShown);

        shell.IsPropertiesPaneVisible = true;
        Assert.True(shell.History.IsShown);
    }

    [AvaloniaFact]
    public void AnotherProject_ShowsItsOwnHistory_AndNoProjectNone()
    {
        var (shell, store) = WithThreeSteps();
        shell.ShowHistoryTabCommand.Execute(null);

        var other = new DocumentStore(ProjectDocument.Create("Other", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        shell.Session.Store = other;
        Assert.Equal([0], Offsets(shell));
        Assert.Equal(Strings.HistoryStart, shell.History.Steps[0].Description);

        AddPage(store, 9); // the old store no longer reaches the tab
        Assert.Single(shell.History.Steps);

        shell.Session.Store = null;
        Assert.Empty(shell.History.Steps);
    }

    [AvaloniaFact]
    public void UndoAndRedo_TakeANumberOfSteps_WhenTyped()
    {
        var (shell, store) = WithThreeSteps();

        shell.CommandLine.Invoke("UNDO 2");
        Assert.Single(store.Current.Sheets);

        shell.CommandLine.Invoke("REDO 5"); // stops at the end
        Assert.Equal(3, store.Current.Sheets.Count);

        shell.CommandLine.Invoke("UNDO");
        Assert.Equal(2, store.Current.Sheets.Count);
    }

    [AvaloniaTheory]
    [InlineData("UNDO x")]
    [InlineData("UNDO 0")]
    [InlineData("UNDO -1")]
    [InlineData("UNDO 1.5")]
    [InlineData("UNDO 99999999999")]
    public void ABadNumberOfSteps_IsReported_AndUndoesNothing(string line)
    {
        var (shell, store) = WithThreeSteps();
        var current = store.Current;

        shell.CommandLine.Invoke(line);

        Assert.Same(current, store.Current);
        Assert.Equal(Strings.CommandExpectedSteps.Replace("{0}", "UNDO", StringComparison.Ordinal), shell.CommandLine.History[^1]);
    }

    [AvaloniaFact]
    public void ThePropertiesCommand_AndResetLayout_ReturnToTheProps()
    {
        var (shell, _) = WithThreeSteps();

        shell.ShowHistoryTabCommand.Execute(null);
        shell.ShowPropertiesCommand.Execute(null);
        Assert.False(shell.IsHistoryTabSelected);
        Assert.False(shell.History.IsShown);

        shell.ShowHistoryTabCommand.Execute(null);
        shell.ResetLayoutCommand.Execute(null);
        Assert.False(shell.IsHistoryTabSelected);
    }

    [AvaloniaFact]
    public void InTheWindow_TheTabShowsARowPerStep_AndARowIsClickable()
    {
        var (shell, store) = WithThreeSteps();
        var window = new MainWindow { DataContext = shell, Width = 1366, Height = 768 };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var pane = window.GetVisualDescendants().OfType<HistoryPaneView>().Single();
            Assert.False(pane.IsEffectivelyVisible);

            shell.ShowHistoryTabCommand.Execute(null);
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();

            Assert.True(pane.IsEffectivelyVisible);
            Assert.False(window.GetVisualDescendants().OfType<PropertiesPaneView>().Single().IsEffectivelyVisible);
            var rows = pane.GetVisualDescendants().OfType<Button>().ToList();
            Assert.Equal(4, rows.Count);
            Assert.Contains("current", rows[0].Classes);

            rows[2].Command!.Execute(rows[2].CommandParameter);
            Dispatcher.UIThread.RunJobs();

            Assert.Single(store.Current.Sheets);
            Assert.Contains("redo", rows[0].Classes);
            Assert.Contains("current", rows[2].Classes);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void InTheWindow_TheCurrentRow_IsScrolledIntoView_WhenTheUndoCameFromElsewhere()
    {
        var (shell, store) = WithThreeSteps();
        for (var number = 4; number <= 120; number++)
        {
            AddPage(store, number);
        }

        var window = new MainWindow { DataContext = shell, Width = 1366, Height = 768 };
        try
        {
            window.Show();
            shell.ShowHistoryTabCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var pane = window.GetVisualDescendants().OfType<HistoryPaneView>().Single();

            store.Undo(100); // Ctrl+Z, with the marked row far below the top of the list
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();

            Assert.Contains(pane.GetVisualDescendants().OfType<Button>(), row => row.Classes.Contains("current"));
        }
        finally
        {
            window.Close();
        }
    }
}
