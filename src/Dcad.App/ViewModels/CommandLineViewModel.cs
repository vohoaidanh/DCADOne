// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.App.Commands;
using Dcad.Sdk.Ui;

namespace Dcad.App.ViewModels;

/// <summary>
/// The command line (M5-T4): resolves typed text against a <see cref="CommandRegistry"/> seeded from
/// docs/07-ui-ux.md's command/alias table, and the same <see cref="Invoke"/> entry point a menu or
/// toolbar item calls - "Command line and toolbar invoke the same command objects" (same doc, section
/// 4). While a command's session is open, typed input is forwarded to it instead of being re-resolved
/// as a new command name, so a multi-step command (e.g. a future "Pick start pin:" / "Pick end pin:")
/// can read its own arguments.
/// </summary>
public sealed partial class CommandLineViewModel : ObservableObject
{
    private readonly CommandRegistry _registry = new();
    private readonly List<string> _submittedHistory = [];
    private ICommandSession? _activeSession;
    private string? _lastSubmittedCommand;
    private int _historyIndex = -1;

    [ObservableProperty]
    private string _inputText = string.Empty;

    [ObservableProperty]
    private string? _activePrompt;

    [ObservableProperty]
    private string? _activeCommandName;

    /// <param name="session">The open project (UNDO/REDO, and whether NEWDEVICE can run).</param>
    /// <param name="host">The shell's active sheet and dialogs the schematic commands act on; null where there is no UI.</param>
    public CommandLineViewModel(ProjectSessionViewModel session, ISchematicHost? host = null)
    {
        foreach (var descriptor in CadCommands.CreateAll(session, Echo, host))
        {
            _registry.Register(descriptor);
        }
    }

    public ObservableCollection<string> History { get; } = [];

    /// <summary>The last command line submitted (what an empty Enter repeats), or null.</summary>
    public string? LastCommand => _lastSubmittedCommand;

    public IReadOnlyList<CommandDescriptor> Commands => _registry.Commands;

    /// <summary>The registry backing this command line, for registering further commands (e.g. a future plugin contribution) or for prompt-flow tests.</summary>
    public CommandRegistry Registry => _registry;

    [RelayCommand]
    private void Submit()
    {
        var text = InputText.Trim();
        InputText = string.Empty;
        _historyIndex = -1;

        // An active session's own prompt decides what an empty line means (accept a default, finish
        // a point list, ...); checked before the "no session" empty-input handling below, which is
        // for Enter-with-nothing-typed at the idle command line instead (repeat the last command).
        if (_activeSession is { } session)
        {
            Echo(text);
            Continue(session, text);
            return;
        }

        if (text.Length == 0)
        {
            if (_lastSubmittedCommand is { } last)
            {
                Invoke(last);
            }

            return;
        }

        _submittedHistory.Add(text);
        _lastSubmittedCommand = text;
        Invoke(text);
    }

    [RelayCommand]
    private void HistoryPrevious()
    {
        if (_submittedHistory.Count == 0)
        {
            return;
        }

        _historyIndex = _historyIndex < 0 ? _submittedHistory.Count - 1 : Math.Max(0, _historyIndex - 1);
        InputText = _submittedHistory[_historyIndex];
    }

    [RelayCommand]
    private void HistoryNext()
    {
        if (_historyIndex < 0)
        {
            return;
        }

        if (_historyIndex < _submittedHistory.Count - 1)
        {
            _historyIndex++;
            InputText = _submittedHistory[_historyIndex];
        }
        else
        {
            _historyIndex = -1;
            InputText = string.Empty;
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        if (_activeSession is null)
        {
            return;
        }

        _activeSession = null;
        ActivePrompt = null;
        ActiveCommandName = null;
        Echo("Cancelled.");
    }

    /// <summary>
    /// Resolves and starts <paramref name="input"/> (the same path a typed command line submission
    /// uses), splitting off a leading command/alias token from any trailing argument text (e.g.
    /// "Z E", "M 10,20") and forwarding that argument straight into the new session, so it does not
    /// take a second round trip through the prompt to use it.
    /// </summary>
    public void Invoke(string input)
    {
        ArgumentNullException.ThrowIfNull(input);
        Echo(input);
        var (token, argument) = SplitFirstToken(input);
        if (!_registry.TryResolve(token, out var descriptor) || descriptor is null)
        {
            Echo($"Unknown command: {token}");
            return;
        }

        var session = descriptor.CreateSession();
        ActiveCommandName = descriptor.Name;
        if (session is IArgumentCommandSession withArgument)
        {
            SetPromptState(session, withArgument.Start(argument));
            return;
        }

        var prompt = session.Start();
        SetPromptState(session, prompt);

        if (_activeSession is not null && argument.Length > 0)
        {
            Continue(session, argument);
        }
    }

    /// <summary>Registers plugin commands (M5-T13); a name or alias clash with an existing command throws.</summary>
    public void RegisterContributions(IEnumerable<ICommandContribution> commands, IUiHost host)
    {
        ArgumentNullException.ThrowIfNull(commands);
        ArgumentNullException.ThrowIfNull(host);
        foreach (var command in commands)
        {
            // A blank scope means global, as everywhere else in the registry (VisibleCommands tests Scope for null).
            var scope = string.IsNullOrWhiteSpace(command.Scope) ? null : command.Scope;
            _registry.Register(new CommandDescriptor(command.Name, command.Aliases, () => new ContributionCommandSession(command, host, Echo), scope));
        }
    }

    /// <summary>Clears the typed text and ends a history walk, so the next Up starts from the newest entry again.</summary>
    internal void ResetInput()
    {
        InputText = string.Empty;
        _historyIndex = -1;
    }

    /// <summary>Splits "Z E" into the command token ("Z") and its argument text ("E").</summary>
    internal static (string Token, string Argument) SplitFirstToken(string input)
    {
        var trimmed = input.Trim();
        var spaceIndex = trimmed.IndexOf(' ');
        return spaceIndex < 0 ? (trimmed, string.Empty) : (trimmed[..spaceIndex], trimmed[(spaceIndex + 1)..].TrimStart());
    }

    private void Continue(ICommandSession session, string input)
    {
        var prompt = session.HandleInput(input);
        SetPromptState(session, prompt);
    }

    private void SetPromptState(ICommandSession session, string? prompt)
    {
        ActivePrompt = prompt;
        if (prompt is null)
        {
            _activeSession = null;
            ActiveCommandName = null;
        }
        else
        {
            _activeSession = session;
        }
    }

    /// <summary>Feedback from elsewhere in the shell (e.g. a sheet editor rejecting a command), shown in the history.</summary>
    public void Report(string message) => Echo(message);

    /// <summary>
    /// Asks a question on behalf of <paramref name="commandName"/> (e.g. WIRE's second-wire prompt): the next
    /// typed line goes to <paramref name="answer"/>, which returns a follow-up prompt or null when done.
    /// </summary>
    public void Ask(string commandName, string prompt, Func<string, string?> answer)
    {
        ArgumentNullException.ThrowIfNull(prompt);
        Echo(prompt);
        ActiveCommandName = commandName;
        SetPromptState(new PromptSession(() => prompt, answer), prompt);
    }

    private void Echo(string text) => History.Add(text);
}
