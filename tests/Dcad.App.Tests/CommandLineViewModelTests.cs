// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.App.Commands;
using Dcad.App.Services;
using Dcad.App.Settings;
using Dcad.App.ViewModels;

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
}
