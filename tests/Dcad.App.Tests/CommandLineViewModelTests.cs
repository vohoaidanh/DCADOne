// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.App.Commands;
using Dcad.App.Services;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Pages;
using Dcad.Sdk.Ui;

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

    private sealed class FakeHost : IShellCommands
    {
        public int DrcCount { get; private set; }

        public (string Summary, MessageSeverity Severity) RunDrc()
        {
            DrcCount++;
            return ("0 error(s), 0 warning(s), 0 info", MessageSeverity.Success);
        }

        public void ShowProperties()
        {
        }

        public List<bool> PdfExports { get; } = [];

        public Task ExportPdfAsync(bool print)
        {
            PdfExports.Add(print);
            return Task.CompletedTask;
        }

        public int Releases { get; private set; }

        public Task ReleaseAsync()
        {
            Releases++;
            return Task.CompletedTask;
        }

        public List<string?> TableExports { get; } = [];

        public Task ExportTablesAsync(string? only)
        {
            TableExports.Add(only);
            return Task.CompletedTask;
        }
    }

    /// <summary>The shell's command line over a project with one lamp "E1" and one open page (the schematic commands are
    /// the Schematic module's, registered by the shell).</summary>
    private static (CommandLineViewModel CommandLine, SheetEditorViewModel Sheet, DocumentStore Store) WithAnOpenSheet()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "settings.json");
        var context = new CommandContext(TestParts.Catalog);
        var document = ProjectDocument.Create("Test", DateTimeOffset.UtcNow);
        document = new Dcad.Core.Commands.Devices.AddDevice(new Device { Id = DeviceId.New(), Tag = "E1", Parts = DeviceParts.Only(TestParts.Lamp.Id) }).Apply(document, context).Document!;
        document = new Dcad.Core.Commands.Sheets.AddSheet(new Sheet { Id = SheetId.New(), Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId }).Apply(document, context).Document!;
        var store = new DocumentStore(document, context);
        var shell = new MainWindowViewModel(new AppSettingsStore(path));
        shell.Session.Store = store; // opens the first page
        return (shell.CommandLine, shell.ActiveSheet!, store);
    }

    /// <summary>The device picker answered by searching <paramref name="filter"/> and accepting.</summary>
    private sealed class FakeDevicePicker(string filter) : IDialogService
    {
        public int Shown { get; private set; }

        public Task ShowAsync(object dialog)
        {
            var picker = Assert.IsType<Dcad.Modules.Schematic.Devices.DevicePickerViewModel>(Assert.IsType<Dcad.Modules.Schematic.Devices.DevicePickerDialog>(dialog).DataContext);
            Shown++;
            picker.Filter = filter;
            picker.AcceptCommand.Execute(null);
            return Task.CompletedTask;
        }
    }

    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void CR20_PlaceDevice_WithNothingTyped_PicksTheDeviceInADialog_AndPutsItInHand()
    {
        var picker = new FakeDevicePicker("e1");
        var context = new CommandContext(TestParts.Catalog);
        var document = ProjectDocument.Create("Test", DateTimeOffset.UtcNow);
        document = new Dcad.Core.Commands.Devices.AddDevice(new Device { Id = DeviceId.New(), Tag = "E1", Parts = DeviceParts.Only(TestParts.Lamp.Id) }).Apply(document, context).Document!;
        document = new Dcad.Core.Commands.Sheets.AddSheet(new Sheet { Id = SheetId.New(), Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId }).Apply(document, context).Document!;
        var shell = new MainWindowViewModel(new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")), dialogs: picker);
        shell.Session.Store = new DocumentStore(document, context);

        shell.CommandLine.Invoke("PD");

        Assert.Equal(1, picker.Shown);
        Assert.Null(shell.CommandLine.ActivePrompt); // nothing to type
        Assert.Equal("PLACEDEVICE", shell.ActiveSheet!.ActiveToolName);
        Assert.Equal("PLACEDEVICE E1", shell.CommandLine.LastCommand); // Enter takes it again
    }

    [Fact]
    public void PlaceDevice_WithAnUnknownTag_ReportsIt_AndKeepsSelect()
    {
        var (commandLine, sheet, _) = WithAnOpenSheet();

        commandLine.Invoke("PD X99");

        Assert.Contains("PLACEDEVICE: no device with tag 'X99'.", commandLine.History);
        Assert.Equal("SELECT", sheet.ActiveToolName);
    }

    [Fact]
    public void Wire_SwitchesTheActiveSheetToTheWireTool()
    {
        var (commandLine, sheet, _) = WithAnOpenSheet();

        commandLine.Invoke("W");

        Assert.Equal("WIRE", sheet.ActiveToolName);
    }

    [Fact]
    public void Rotate_WithNothingSelected_SaysSo()
    {
        var (commandLine, _, store) = WithAnOpenSheet();

        commandLine.Invoke("RO");

        Assert.Contains("ROTATE: select symbols first.", commandLine.History);
        Assert.False(store.CanUndo);
    }

    [Fact]
    public void Label_AsksForTheSignalName_ThenArmsTheLabelTool()
    {
        var (commandLine, sheet, _) = WithAnOpenSheet();

        commandLine.Invoke("L HEADLAMP");

        Assert.Equal("LABEL", sheet.ActiveToolName);
    }

    [Fact]
    public void NewSheet_AddsAPageAfterTheLast_AndOpensIt()
    {
        var (commandLine, sheet, store) = WithAnOpenSheet();

        commandLine.Invoke("NEWSHEET");

        var added = Assert.Single(store.Current.Sheets.Values, s => s.Id != sheet.SheetId);
        Assert.Equal(2, added.Number);
    }

    private sealed class ScriptedSession(Queue<string> prompts) : ICommandSession
    {
        public string? Start(string arguments)
        {
            var prompt = prompts.Count > 0 ? prompts.Dequeue() : null;
            return prompt is not null && arguments.Length > 0 ? HandleInput(arguments) : prompt;
        }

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
        foreach (var line in new[] { byAlias, byName })
        {
            line.Registry.Register(new CommandDescriptor("TESTHELLO", ["TH"], () => new ScriptedSession(new Queue<string>(["Say hello:"]))));
        }

        byAlias.InputText = "TH";
        byAlias.SubmitCommand.Execute(null);
        byName.InputText = "TESTHELLO";
        byName.SubmitCommand.Execute(null);

        // Both echo the typed text first ("TH" vs "TESTHELLO"), but the resolved command is the same one, waiting.
        Assert.Equal("TESTHELLO", byAlias.ActiveCommandName);
        Assert.Equal(byName.ActiveCommandName, byAlias.ActiveCommandName);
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

        commandLine.Invoke("DRC");

        Assert.Contains("DRC: open or create a project first.", commandLine.History);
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
            () => new PromptSession(start: () => "Pick next point or Enter to finish:", answer: input =>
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
    public void Drc_WithNoProjectOpen_SaysSo_AndRunsNothing()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "settings.json");
        var host = new FakeHost();
        var commandLine = new CommandLineViewModel(new ProjectSessionViewModel(new FakeProjectDialogService(), new AppSettingsStore(path)), host);

        commandLine.Invoke("DRC");

        Assert.Equal(0, host.DrcCount);
        Assert.Contains("DRC: open or create a project first.", commandLine.History);
        Assert.False(commandLine.Registry.TryResolve("NEWDEVICE", out _)); // D-74: the Schematic module's command, not the shell's
    }

    [Fact]
    public void Drc_WithAProjectOpen_RunsTheRules_AndReportsTheSummary()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "settings.json");
        var session = new ProjectSessionViewModel(new FakeProjectDialogService(), new AppSettingsStore(path))
        {
            Store = new DocumentStore(ProjectDocument.Create("Test", DateTimeOffset.UtcNow), CommandContext.Default),
        };
        var host = new FakeHost();
        var commandLine = new CommandLineViewModel(session, host);

        commandLine.Invoke("DRC");

        Assert.Equal(1, host.DrcCount);
        Assert.Contains("DRC: 0 error(s), 0 warning(s), 0 info", commandLine.History);
    }

    [Fact]
    public void ExportTables_TakesATableId_AndOpensTheShellsDialog()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "settings.json");
        var session = new ProjectSessionViewModel(new FakeProjectDialogService(), new AppSettingsStore(path))
        {
            Store = new DocumentStore(ProjectDocument.Create("Test", DateTimeOffset.UtcNow), CommandContext.Default),
        };
        var host = new FakeHost();
        var commandLine = new CommandLineViewModel(session, host);

        commandLine.Invoke("EXPORTTABLES BOM");
        commandLine.Invoke("EXPORTEXCEL");

        Assert.Equal(["bom", null], host.TableExports);
    }
}
