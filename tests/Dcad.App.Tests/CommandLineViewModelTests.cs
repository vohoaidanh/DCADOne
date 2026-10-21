// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.App.Commands;
using Dcad.App.Services;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Core.Commands;
using Dcad.Core.Model;

namespace Dcad.App.Tests;

/// <summary>M5-T4: alias resolution and the prompt-flow state machine, shared by the typed command line and any menu/toolbar binding.</summary>
public sealed class CommandLineViewModelTests
{
    private sealed class FakeProjectDialogService : IProjectDialogService
    {
        public Task<string?> PickNewProjectFolderAsync() => Task.FromResult<string?>(null);

        public Task<string?> PickOpenFolderAsync() => Task.FromResult<string?>(null);

        public Task<string?> PickSaveAsFolderAsync() => Task.FromResult<string?>(null);

        public Task<UnsavedChangesChoice> ConfirmUnsavedChangesAsync() => Task.FromResult(UnsavedChangesChoice.Cancel);
    }

    private sealed class ScriptedSession(Queue<string> prompts) : ICommandSession
    {
        public string? Start() => prompts.Count > 0 ? prompts.Dequeue() : null;

        public string? HandleInput(string input) => prompts.Count > 0 ? prompts.Dequeue() : null;
    }

    private static CommandLineViewModel NewCommandLine()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "settings.json");
        var session = new ProjectSessionViewModel(new FakeProjectDialogService(), new AppSettingsStore(path));
        return new CommandLineViewModel(session);
    }

    [Fact]
    public void Submit_WithAnAlias_ResolvesTheSameCommandAsTheFullName()
    {
        var byAlias = NewCommandLine();
        var byName = NewCommandLine();

        byAlias.InputText = "W";
        byAlias.SubmitCommand.Execute(null);
        byName.InputText = "WIRE";
        byName.SubmitCommand.Execute(null);

        // Both echo the typed text first ("W" vs "WIRE"), but the resolved command's own message is identical either way.
        Assert.Contains("WIRE: not available yet (needs an open sheet).", byAlias.History);
        Assert.Equal(byName.History[^1], byAlias.History[^1]);
    }

    [Fact]
    public void Submit_UnknownCommand_LogsAnErrorWithoutThrowing()
    {
        var commandLine = NewCommandLine();

        commandLine.InputText = "NOSUCHCOMMAND";
        commandLine.SubmitCommand.Execute(null);

        Assert.Contains("Unknown command: NOSUCHCOMMAND", commandLine.History);
        Assert.Null(commandLine.ActiveCommandName);
    }

    [Fact]
    public void Submit_ClearsTheInputTextAfterEachSubmission()
    {
        var commandLine = NewCommandLine();

        commandLine.InputText = "UNDO";
        commandLine.SubmitCommand.Execute(null);

        Assert.Equal(string.Empty, commandLine.InputText);
    }

    [Fact]
    public void Invoke_IsTheSameEntryPointSubmitUses_SoAMenuItemGetsIdenticalBehavior()
    {
        var commandLine = NewCommandLine();

        commandLine.Invoke("WIRE");

        Assert.Contains("WIRE: not available yet (needs an open sheet).", commandLine.History);
    }

    [Fact]
    public void PromptFlow_MultiStepCommand_WalksThroughEachPromptAndCompletes()
    {
        var commandLine = NewCommandLine();
        commandLine.Registry.Register(new CommandDescriptor(
            "TESTWIRE",
            ["TW"],
            () => new ScriptedSession(new Queue<string>(["Pick start pin:", "Pick end pin:"]))));

        commandLine.InputText = "TW";
        commandLine.SubmitCommand.Execute(null);
        Assert.Equal("TESTWIRE", commandLine.ActiveCommandName);
        Assert.Equal("Pick start pin:", commandLine.ActivePrompt);

        commandLine.InputText = "0,0";
        commandLine.SubmitCommand.Execute(null);
        Assert.Equal("Pick end pin:", commandLine.ActivePrompt);
        Assert.Equal("TESTWIRE", commandLine.ActiveCommandName);

        commandLine.InputText = "100,0";
        commandLine.SubmitCommand.Execute(null);
        Assert.Null(commandLine.ActivePrompt);
        Assert.Null(commandLine.ActiveCommandName);
    }

    [Fact]
    public void PromptFlow_TypedArgumentsAreNotReResolvedAsNewCommands()
    {
        var commandLine = NewCommandLine();
        commandLine.Registry.Register(new CommandDescriptor(
            "TESTWIRE",
            ["TW"],
            () => new ScriptedSession(new Queue<string>(["Pick start pin:"]))));
        commandLine.Invoke("TW");

        // "UNDO" would resolve to a real command on its own; while TESTWIRE's prompt is active it
        // must be treated as that command's argument instead.
        commandLine.InputText = "UNDO";
        commandLine.SubmitCommand.Execute(null);

        Assert.DoesNotContain("Unknown command: UNDO", commandLine.History);
        Assert.Null(commandLine.ActiveCommandName);
    }

    [Fact]
    public void Cancel_DuringAnActivePrompt_ClearsItAndLogsCancelled()
    {
        var commandLine = NewCommandLine();
        commandLine.Registry.Register(new CommandDescriptor(
            "TESTWIRE",
            ["TW"],
            () => new ScriptedSession(new Queue<string>(["Pick start pin:"]))));
        commandLine.Invoke("TW");

        commandLine.CancelCommand.Execute(null);

        Assert.Null(commandLine.ActivePrompt);
        Assert.Null(commandLine.ActiveCommandName);
        Assert.Contains("Cancelled.", commandLine.History);
    }

    [Fact]
    public void Cancel_WithNoActivePrompt_DoesNothing()
    {
        var commandLine = NewCommandLine();

        commandLine.CancelCommand.Execute(null);

        Assert.DoesNotContain("Cancelled.", commandLine.History);
    }

    [Fact]
    public void Submit_WithArgumentsAfterTheCommandToken_ForwardsThemToTheNewSessionImmediately()
    {
        var commandLine = NewCommandLine();
        commandLine.Registry.Register(new CommandDescriptor(
            "TESTWIRE",
            ["TW"],
            () => new ScriptedSession(new Queue<string>(["Pick start pin:", "Pick end pin:"]))));

        commandLine.InputText = "TW 0,0";
        commandLine.SubmitCommand.Execute(null);

        // "0,0" was consumed as TESTWIRE's first argument, advancing straight to the second prompt,
        // rather than being left for a separate round trip through the command line.
        Assert.Equal("Pick end pin:", commandLine.ActivePrompt);
    }

    [Fact]
    public void Submit_EmptyInput_WhileASessionIsActive_IsForwardedAsAnEmptyArgument()
    {
        var commandLine = NewCommandLine();
        var handled = new List<string>();
        commandLine.Registry.Register(new CommandDescriptor(
            "TESTWIRE",
            ["TW"],
            () => new DelegateSession(start: () => "Pick next point or Enter to finish:", handleInput: input =>
            {
                handled.Add(input);
                return input.Length == 0 ? null : "Pick next point or Enter to finish:";
            })));
        commandLine.Invoke("TW");

        commandLine.InputText = "";
        commandLine.SubmitCommand.Execute(null);

        Assert.Equal([""], handled);
        Assert.Null(commandLine.ActivePrompt);
    }

    [Fact]
    public void Submit_EmptyInput_WithNoActiveSession_RepeatsTheLastSubmittedCommand()
    {
        var commandLine = NewCommandLine();

        commandLine.InputText = "UNDO";
        commandLine.SubmitCommand.Execute(null);
        commandLine.InputText = "";
        commandLine.SubmitCommand.Execute(null);

        // UNDO is logged (echoed) twice: once for the typed submission, once for the repeat.
        Assert.Equal(2, commandLine.History.Count(line => line == "UNDO"));
    }

    [Fact]
    public void Submit_EmptyInput_WithNothingSubmittedYet_DoesNothing()
    {
        var commandLine = NewCommandLine();

        commandLine.InputText = "";
        commandLine.SubmitCommand.Execute(null);

        Assert.Empty(commandLine.History);
    }

    [Fact]
    public void HistoryPreviousAndNext_NavigateSubmittedCommandsLikeATerminal()
    {
        var commandLine = NewCommandLine();
        foreach (var command in new[] { "WIRE", "ZOOM", "MOVE" })
        {
            commandLine.InputText = command;
            commandLine.SubmitCommand.Execute(null);
        }

        commandLine.HistoryPreviousCommand.Execute(null);
        Assert.Equal("MOVE", commandLine.InputText);
        commandLine.HistoryPreviousCommand.Execute(null);
        Assert.Equal("ZOOM", commandLine.InputText);
        commandLine.HistoryPreviousCommand.Execute(null);
        Assert.Equal("WIRE", commandLine.InputText);
        commandLine.HistoryPreviousCommand.Execute(null);
        Assert.Equal("WIRE", commandLine.InputText); // stops at the oldest entry

        commandLine.HistoryNextCommand.Execute(null);
        Assert.Equal("ZOOM", commandLine.InputText);
        commandLine.HistoryNextCommand.Execute(null);
        Assert.Equal("MOVE", commandLine.InputText);
        commandLine.HistoryNextCommand.Execute(null);
        Assert.Equal(string.Empty, commandLine.InputText); // past the newest entry: back to a blank line
    }

    [Fact]
    public void HistoryPrevious_WithNothingSubmittedYet_DoesNothing()
    {
        var commandLine = NewCommandLine();

        commandLine.HistoryPreviousCommand.Execute(null);

        Assert.Equal(string.Empty, commandLine.InputText);
    }

    [Fact]
    public void NewDevice_WithNoProjectOpen_SaysSo_AndOpensNothing()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "settings.json");
        var opened = 0;
        var commandLine = new CommandLineViewModel(new ProjectSessionViewModel(new FakeProjectDialogService(), new AppSettingsStore(path)), () => opened++);

        commandLine.Invoke("ND");

        Assert.Equal(0, opened);
        Assert.Contains("NEWDEVICE: open or create a project first.", commandLine.History);
    }

    [Fact]
    public void NewDevice_WithAProjectOpen_OpensTheDialog_ByNameOrAlias()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "settings.json");
        var session = new ProjectSessionViewModel(new FakeProjectDialogService(), new AppSettingsStore(path))
        {
            Store = new DocumentStore(ProjectDocument.Create("Test", DateTimeOffset.UtcNow), CommandContext.Default),
        };
        var opened = 0;
        var commandLine = new CommandLineViewModel(session, () => opened++);

        commandLine.Invoke("ND");
        commandLine.Invoke("NEWDEVICE");

        Assert.Equal(2, opened);
    }

    private sealed class DelegateSession(Func<string?> start, Func<string, string?> handleInput) : ICommandSession
    {
        public string? Start() => start();

        public string? HandleInput(string input) => handleInput(input);
    }
}
