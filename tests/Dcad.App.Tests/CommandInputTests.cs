// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Headless.XUnit;
using Dcad.App.Settings;
using Dcad.App.ViewModels;

namespace Dcad.App.Tests;

/// <summary>docs/ui SH-14 (on-canvas command input) and SH-15 (command palette).</summary>
public sealed class CommandInputTests
{
    private static MainWindowViewModel NewViewModel() =>
        new(new AppSettingsStore(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "settings.json")));

    [AvaloniaFact]
    public void TypingALetter_OpensTheInput_WithTheMatchingCommandsFirst()
    {
        var input = NewViewModel().CommandInput;

        input.Open("w");

        Assert.True(input.IsOpen);
        Assert.Equal("WIRE", input.Suggestions[0].Name); // alias W matches exactly
        Assert.Same(input.Suggestions[0], input.SelectedSuggestion);
        Assert.Contains("Wire", input.Suggestions[0].Text, StringComparison.Ordinal); // ribbon label
    }

    [AvaloniaFact]
    public void Enter_OnAPartialName_RunsTheSelectedSuggestion_AndClosesTheInput()
    {
        var vm = NewViewModel();
        vm.CommandInput.Open("wi");

        vm.CommandInput.Submit();

        Assert.False(vm.CommandInput.IsOpen);
        Assert.Contains("WIRE", vm.CommandLine.History);
    }

    [AvaloniaFact]
    public void Enter_KeepsTypedArguments_AfterTheCompletedName()
    {
        var vm = NewViewModel();
        vm.CommandInput.Open("zoo e");

        vm.CommandInput.Submit();

        Assert.Contains("ZOOM e", vm.CommandLine.History);
    }

    [AvaloniaFact]
    public void Tab_CompletesToTheSelectedSuggestion()
    {
        var input = NewViewModel().CommandInput;
        input.Open("mi");

        input.Complete();

        Assert.Equal("MIRROR", input.Text);
    }

    [AvaloniaFact]
    public void EmptyEnter_RepeatsTheLastCommand()
    {
        var vm = NewViewModel();
        vm.CommandInput.Open("ZOOM E");
        vm.CommandInput.Submit();
        var before = vm.CommandLine.History.Count(h => h == "ZOOM E");

        vm.CommandInput.Submit(); // the box is closed: Enter on the canvas

        Assert.Equal(before + 1, vm.CommandLine.History.Count(h => h == "ZOOM E"));
    }

    [AvaloniaFact]
    public void WhileACommandRuns_ItsPromptShows_TypedTextAnswersIt_AndEscCancelsIt()
    {
        var vm = NewViewModel();
        vm.CommandInput.AsksInDialog = false; // the command input on (CR-20: off by default, the question is a dialog)
        string? answered = null;
        vm.CommandLine.Ask("WIRE", "[S]plice / [A]llow / [C]ancel", a =>
        {
            answered = a;
            return null;
        });

        Assert.Equal("WIRE · [S]plice / [A]llow / [C]ancel", vm.CommandInput.Prompt);
        Assert.True(vm.CommandInput.IsPromptVisible);

        vm.CommandInput.Open("s");
        Assert.False(vm.CommandInput.HasSuggestions); // the text is an answer, not a command name
        Assert.False(vm.CommandInput.IsPromptVisible); // the prompt shows again once the box closes
        vm.CommandInput.Submit();
        Assert.Equal("s", answered);
    }

    [AvaloniaFact]
    public void Esc_ClosesTheBoxFirst_ThenCancelsTheRunningCommand()
    {
        var vm = NewViewModel();
        vm.CommandLine.Ask("WIRE", "pick", _ => null);
        vm.CommandInput.Open("x");

        Assert.True(vm.CommandInput.Escape());
        Assert.False(vm.CommandInput.IsOpen);
        Assert.NotNull(vm.CommandLine.ActiveCommandName);

        Assert.False(vm.CommandInput.Escape());
        Assert.Null(vm.CommandLine.ActiveCommandName);
    }

    [AvaloniaFact]
    public void UpDown_MoveThroughTheSuggestions()
    {
        var input = NewViewModel().CommandInput;
        input.Open("m");
        Assume(input.Suggestions.Count >= 2);

        input.Move(+1);

        Assert.Same(input.Suggestions[1], input.SelectedSuggestion);
        Assert.Single(input.Suggestions, s => s.IsSelected);
    }

    [AvaloniaFact]
    public void Enter_RunsThePickedSuggestion_EvenWhenTheTypedWordIsACommand()
    {
        var vm = NewViewModel();
        vm.CommandInput.Open("m"); // M is MOVE's alias; MIRROR (MI) comes next
        Assume(vm.CommandInput.Suggestions.Count >= 2);
        vm.CommandInput.Move(+1);
        var picked = vm.CommandInput.SelectedSuggestion!.Name;

        vm.CommandInput.Submit();

        Assert.Equal("MIRROR", picked);
        Assert.Contains("MIRROR", vm.CommandLine.History);
    }

    [AvaloniaFact]
    public void Up_WalksBackThroughTheHistory_AndEscLeavesNoRecalledText()
    {
        var vm = NewViewModel();
        foreach (var command in new[] { "UNDO", "REDO" })
        {
            vm.CommandInput.Open(command);
            vm.CommandInput.Submit();
        }

        vm.CommandInput.Open("q");
        vm.CommandInput.Move(-1);
        Assert.Equal("REDO", vm.CommandInput.Text);
        vm.CommandInput.Move(-1); // still the history, although REDO has suggestions
        Assert.Equal("UNDO", vm.CommandInput.Text);

        vm.CommandInput.Escape();

        Assert.Equal(string.Empty, vm.CommandLine.InputText);
    }

    [AvaloniaFact]
    public void Palette_FindsARibbonItem_ByItsVietnameseLabel_InTheEnglishUi()
    {
        var palette = NewViewModel().Palette;
        palette.OpenCommand.Execute(null);

        palette.Query = "trang mới";

        var entry = Assert.Single(palette.Results);
        Assert.Equal("New page", entry.Label); // listed once although Insert and Page both have it
    }

    [AvaloniaFact]
    public void Palette_ListsTypedCommandsWithoutARibbonItem_AndRunsTheSelectedEntry()
    {
        var vm = NewViewModel();
        vm.Palette.OpenCommand.Execute(null);
        vm.Palette.Query = "undo";

        Assert.Contains(vm.Palette.Results, e => e.Label == "UNDO");
        vm.Palette.SelectedEntry = vm.Palette.Results.First(e => e.Label == "UNDO");
        vm.Palette.RunSelectedCommand.Execute(null);

        Assert.False(vm.Palette.IsOpen);
        Assert.Contains("UNDO", vm.CommandLine.History);
    }

    [AvaloniaFact]
    public void Palette_LeavesOutItemsOfLaterSteps()
    {
        var palette = NewViewModel().Palette;
        palette.OpenCommand.Execute(null);

        palette.Query = "assign to harness"; // SR-WT-10, plan step U4

        Assert.Empty(palette.Results);
    }

    private static void Assume(bool condition) => Assert.True(condition, "test precondition");
}
