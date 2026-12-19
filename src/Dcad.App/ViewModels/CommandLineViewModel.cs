// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.App.Commands;
using Dcad.App.Localization;
using Dcad.Sdk.Ui;

namespace Dcad.App.ViewModels;

/// <summary>
/// The command line (M5-T4): resolves typed text against a <see cref="CommandRegistry"/> seeded from
/// docs/07-ui-ux.md's command/alias table, and the same <see cref="Invoke"/> entry point a menu or
/// toolbar item calls - "Command line and toolbar invoke the same command objects" (same doc, section
/// 4). While a command's session is open, typed input is forwarded to it instead of being re-resolved
/// as a new command name, so a multi-step command (e.g. a future "Pick start pin:" / "Pick end pin:")
/// can read its own arguments. A command that throws - built in or contributed - is reported as failed and ended;
/// the exception never reaches the app.
/// </summary>
public sealed partial class CommandLineViewModel : ObservableObject
{
    private static System.Text.CompositeFormat CommandFailedFormat => System.Text.CompositeFormat.Parse(Strings.CommandFailed);
    private readonly CommandRegistry _registry = new();
    private readonly List<string> _submittedHistory = [];
    private ICommandSession? _activeSession;
    private string? _lastSubmittedCommand;
    private int _historyIndex = -1;
    private int _questionsAsked; // bumped by Ask, so a step that asked does not end the question it just opened

    [ObservableProperty]
    private string _inputText = string.Empty;

    [ObservableProperty]
    private string? _activePrompt;

    [ObservableProperty]
    private string? _activeCommandName;

    private readonly ProjectSessionViewModel _session;
    private readonly OutputEntityLinks _links = new();
    private string? _runningBeside; // the transparent command running while another waits

    /// <param name="session">The open project (UNDO/REDO, and whether NEWDEVICE can run).</param>
    /// <param name="host">What the shell's own commands act on (NEWDEVICE, DRC, PROPERTIES); null where there is no UI.</param>
    public CommandLineViewModel(ProjectSessionViewModel session, IShellCommands? host = null)
    {
        _session = session;
        foreach (var descriptor in CadCommands.CreateAll(session, Report, host))
        {
            _registry.Register(descriptor);
        }
    }

    /// <summary>The one-letter answers of the question that waits ("SAC"): pressing one on the drawing answers it with no
    /// Enter (<see cref="AnswerChoice"/>). Null when the waiting prompt is not such a question.</summary>
    public string? ActiveChoiceKeys { get; private set; }

    // CR-30: the answers offered by the question asked last (Ask with values); null = the running command's own.
    private IReadOnlyList<CommandValue>? _askedValues;

    /// <summary>CR-30: the answers the waiting command or question offers (empty when none or nothing waits).</summary>
    public IReadOnlyList<CommandValue> ActiveValues =>
        ActiveCommandName is null ? [] : _askedValues ?? ValuesOf(ActiveCommandName);

    /// <summary>CR-30: the values the command named <paramref name="token"/> (a name or alias) takes, behind the fault barrier
    /// (a plugin whose list throws offers none).</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031", Justification = "Fault barrier around a contribution's value list.")]
    public IReadOnlyList<CommandValue> ValuesOf(string token)
    {
        if (!_registry.TryResolve(token, out var command) || command?.Values is null)
        {
            return [];
        }

        try
        {
            return command.Values();
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or StackOverflowException))
        {
            return [];
        }
    }

    public ObservableCollection<string> History { get; } = [];

    /// <summary>The Output tab (SH-12): what <see cref="History"/> says, with time, source, severity and links.</summary>
    public OutputLogViewModel Log { get; } = new();

    /// <summary>The Command history tab (SH-12): every command run, typed or from a button, as its line was given (not what its prompts were answered).</summary>
    public OutputLogViewModel CommandLog { get; } = new();

    /// <summary>An error was reported: the Output panel opens for it (SH-12).</summary>
    public event EventHandler? ErrorReported;

    /// <summary>The last command line submitted (what an empty Enter repeats), or null.</summary>
    public string? LastCommand => _lastSubmittedCommand;

    /// <summary>DP-02 (D-107): an empty Enter repeats <paramref name="commandLine"/> from now on.</summary>
    public void RepeatWith(string commandLine)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(commandLine);
        _lastSubmittedCommand = commandLine.Trim();
    }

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
        ActiveChoiceKeys = null;
        Echo(Strings.CommandCancelled);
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
            Report(Strings.Format(Strings.UnknownCommand, token), MessageSeverity.Warning);
            return;
        }

        CommandLog.Lines.Add(new OutputLine(DateTime.Now, string.Empty, MessageSeverity.Info, [new OutputLinePart(input.Trim())]));

        // A transparent command started while another waits (NEXTPAGE from a button) runs beside it: the waiting command
        // stays the active one throughout (no ActiveCommandChanged flicker) unless the transparent one prompts itself.
        var beside = descriptor.IsTransparent && _activeSession is not null;
        if (!beside)
        {
            ActiveCommandName = descriptor.Name;
        }

        ICommandSession? session = null;
        var asked = _questionsAsked;
        _runningBeside = beside ? descriptor.Name : null;
        var prompt = Guarded(descriptor.Name, () => (session = descriptor.CreateSession()).Start(argument));
        _runningBeside = null;
        if (beside)
        {
            if (prompt is null || _questionsAsked != asked)
            {
                return; // finished at once (the waiting command keeps waiting), or asked a question that now waits
            }

            ActiveCommandName = descriptor.Name; // it asks for input: it takes over like any other command
        }

        SetPromptStateUnlessAsked(asked, session, prompt);
    }

    /// <summary>
    /// A letter typed on a drawing (CR-05): runs the command that claims it, at once. False, and nothing run, while a
    /// command waits for input (the letters are its answer) or when no command of the active scope claims the letter.
    /// </summary>
    public bool RunHotkey(string letter)
    {
        ArgumentNullException.ThrowIfNull(letter);
        if (_activeSession is not null || !_registry.TryResolveHotkey(letter, out var descriptor) || descriptor is null)
        {
            return false;
        }

        Invoke(descriptor.Name);
        return true;
    }

    /// <summary>A letter that answers the waiting question (<see cref="ActiveChoiceKeys"/>): the same as typing it and pressing
    /// Enter. False when the letter is not one of its answers.</summary>
    public bool AnswerChoice(char letter)
    {
        if (_activeSession is null || ActiveChoiceKeys is not { } keys || keys.IndexOf(letter, StringComparison.OrdinalIgnoreCase) < 0)
        {
            return false;
        }

        InputText = char.ToUpperInvariant(letter).ToString();
        Submit();
        return true;
    }

    /// <summary>CR-20: the waiting command's question answered (from its dialog): the same as typing <paramref name="answer"/>
    /// and pressing Enter; an empty answer takes the command's default.</summary>
    public void Answer(string answer)
    {
        ArgumentNullException.ThrowIfNull(answer);
        if (_activeSession is null)
        {
            return;
        }

        InputText = answer;
        Submit();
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
            _registry.Register(new CommandDescriptor(command.Name, command.Aliases, () => command.CreateSession(host), scope, command.IsTransparent, command.Hotkey,
                () => command.Values(host)));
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
        var asked = _questionsAsked;
        var prompt = Guarded(ActiveCommandName ?? string.Empty, () => session.HandleInput(input));
        SetPromptStateUnlessAsked(asked, session, prompt);
    }

    /// <summary>A step that called <see cref="Ask"/> (a plugin's Execute asking "Sure?") ended its own run: the asked
    /// question is what waits for input now, so the step's own result must not close it again.</summary>
    private void SetPromptStateUnlessAsked(int askedBefore, ICommandSession? session, string? prompt)
    {
        if (_questionsAsked == askedBefore)
        {
            SetPromptState(session, prompt);
        }
    }

    /// <summary>The fault barrier around every step of every command: a command that throws (a plugin's bug, a
    /// built-in tool on a document it did not expect) is reported and ends, and the app keeps running.</summary>
    private string? Guarded(string commandName, Func<string?> step)
    {
        try
        {
            return step();
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or StackOverflowException))
        {
            Report(string.Format(System.Globalization.CultureInfo.CurrentCulture, CommandFailedFormat, commandName, ex.Message), MessageSeverity.Error);
            return null;
        }
    }

    private void SetPromptState(ICommandSession? session, string? prompt)
    {
        ActiveChoiceKeys = null;
        _askedValues = null;
        ActivePrompt = prompt;
        if (prompt is null || session is null)
        {
            _activeSession = null;
            ActiveCommandName = null;
        }
        else
        {
            _activeSession = session;
        }
    }

    /// <summary>Feedback from a command or elsewhere in the shell (e.g. a sheet editor rejecting a command): its source is
    /// the running command, and what it names becomes links.</summary>
    public void Report(string message, MessageSeverity severity = MessageSeverity.Info) =>
        Write(message, severity, _runningBeside ?? ActiveCommandName ?? Strings.OutputSourceApp);

    /// <summary>Feedback that is the shell's own (a save ending, a link clicked): whichever command waits meanwhile did
    /// not say it.</summary>
    public void ReportFromApp(string message, MessageSeverity severity = MessageSeverity.Info) =>
        Write(message, severity, Strings.OutputSourceApp);

    private void Write(string message, MessageSeverity severity, string source)
    {
        ArgumentNullException.ThrowIfNull(message);
        History.Add(message);
        var prefix = source + ": ";
        var text = message.StartsWith(prefix, StringComparison.Ordinal) ? message[prefix.Length..] : message; // no "WIRE  WIRE: ..."
        Log.Lines.Add(new OutputLine(DateTime.Now, source, severity, _links.Split(text, _session.Store?.Current)));
        if (severity == MessageSeverity.Error)
        {
            ErrorReported?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// Asks a question on behalf of <paramref name="commandName"/> (e.g. WIRE's second-wire prompt): the next
    /// typed line goes to <paramref name="answer"/>, which returns a follow-up prompt or null when done.
    /// </summary>
    public void Ask(string commandName, string prompt, Func<string, string?> answer) => Ask(commandName, prompt, string.Empty, answer);

    /// <summary><see cref="Ask(string, string, Func{string, string?})"/> for a question with one-letter answers
    /// (<paramref name="choiceKeys"/>): pressing one of them on the drawing answers it with no Enter.</summary>
    public void Ask(string commandName, string prompt, string choiceKeys, Func<string, string?> answer)
    {
        ArgumentNullException.ThrowIfNull(prompt);
        ArgumentNullException.ThrowIfNull(choiceKeys);
        ArgumentNullException.ThrowIfNull(answer);
        Echo(prompt);
        _questionsAsked++;
        ActiveCommandName = commandName;
        SetPromptState(new PromptSession(() => prompt, answer), prompt);
        ActiveChoiceKeys = choiceKeys.Length == 0 ? null : choiceKeys;
        _askedValues = []; // a question asked on a command's behalf means something else than the command's own values
    }

    /// <summary>CR-30: <see cref="Ask(string, string, Func{string, string?})"/> with the answers to offer (<see cref="ActiveValues"/>).</summary>
    public void Ask(string commandName, string prompt, IReadOnlyList<CommandValue> values, Func<string, string?> answer)
    {
        ArgumentNullException.ThrowIfNull(values);
        Ask(commandName, prompt, answer);
        _askedValues = values;
    }

    /// <summary>What the user typed, or a prompt answered: said back as it is. An empty Enter at a prompt leaves no line
    /// in the Output tab.</summary>
    private void Echo(string text)
    {
        History.Add(text);
        if (text.Length > 0)
        {
            Log.Lines.Add(new OutputLine(DateTime.Now, Strings.OutputSourceCommand, MessageSeverity.Info, [new OutputLinePart(text)]));
        }
    }
}
