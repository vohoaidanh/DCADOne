// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Dcad.App.ViewModels;

/// <summary>
/// The on-canvas command input (SH-14): typing a letter on a canvas opens a small box next to the cursor with an
/// autocomplete list of commands and aliases; Tab completes, Enter runs, Up / Down pick a suggestion (or recall
/// earlier input when there is none). While a command runs, its prompt follows the cursor in the same place and
/// typed text answers it. It drives the existing <see cref="CommandLineViewModel"/> (sessions, Ask, history) -
/// the behaviour of every command is unchanged, only where the user types moved.
/// </summary>
public sealed partial class CommandInputViewModel : ObservableObject
{
    /// <summary>Most rows the autocomplete list shows.</summary>
    public const int MaxSuggestions = 8;

    private readonly CommandLineViewModel _commandLine;
    private readonly Func<string, string?> _labelOf;

    // Up / Down walk the history (instead of the suggestions) once a recall started, until the user types again.
    private bool _browsingHistory;

    // Text set by Move itself (a history recall), not typed: it must not end the history walk.
    private bool _settingText;

    // The user moved the selection with Up / Down: Enter runs that suggestion even when the typed word is a command.
    private bool _picked;

    [ObservableProperty]
    private bool _isOpen;

    [ObservableProperty]
    private string _text = string.Empty;

    [ObservableProperty]
    private CommandSuggestion? _selectedSuggestion;

    /// <param name="commandLine">The command engine the input feeds.</param>
    /// <param name="labelOf">The UI-language label of a command name (from the ribbon), or null.</param>
    public CommandInputViewModel(CommandLineViewModel commandLine, Func<string, string?> labelOf)
    {
        _commandLine = commandLine;
        _labelOf = labelOf;
        _commandLine.PropertyChanged += OnCommandLineChanged;
    }

    public ObservableCollection<CommandSuggestion> Suggestions { get; } = [];

    public bool HasSuggestions => Suggestions.Count > 0;

    /// <summary>"WIRE · pick end pin" while a command runs; null otherwise.</summary>
    public string? Prompt => _commandLine.ActiveCommandName is { } name
        ? (string.IsNullOrEmpty(_commandLine.ActivePrompt) ? name : $"{name} · {_commandLine.ActivePrompt}")
        : null;

    private bool _showsPrompt = true;

    /// <summary>ST-03 *Prompt near the cursor*: false keeps a running command's prompt on the command line only.</summary>
    public bool ShowsPrompt
    {
        get => _showsPrompt;
        set
        {
            if (SetProperty(ref _showsPrompt, value))
            {
                OnPropertyChanged(nameof(IsPromptVisible));
            }
        }
    }

    /// <summary>The prompt shows near the cursor while a command runs and nothing is being typed.</summary>
    public bool IsPromptVisible => ShowsPrompt && !AsksInDialog && !IsOpen && Prompt is not null;

    private bool _asksInDialog;

    /// <summary>CR-20: the command input is off and the window asks a command's question in a dialog: nothing by the pointer.</summary>
    public bool AsksInDialog
    {
        get => _asksInDialog;
        set
        {
            if (SetProperty(ref _asksInDialog, value))
            {
                OnPropertyChanged(nameof(IsPromptVisible));
            }
        }
    }

    /// <summary>A key was typed on the canvas: open the box with it.</summary>
    public void Open(string initialText)
    {
        ArgumentNullException.ThrowIfNull(initialText);
        IsOpen = true;
        Text = initialText;
        UpdateSuggestions();
    }

    public void Close()
    {
        if (_browsingHistory)
        {
            _commandLine.ResetInput(); // the recalled text must not linger in the command line
        }

        _browsingHistory = false;
        _picked = false;
        IsOpen = false;
        Text = string.Empty;
        Suggestions.Clear();
        SelectedSuggestion = null;
        OnPropertyChanged(nameof(HasSuggestions));
    }

    /// <summary>Tab: completes the text to the selected (or first) suggestion's command name.</summary>
    public void Complete()
    {
        if ((SelectedSuggestion ?? Suggestions.FirstOrDefault()) is { } suggestion)
        {
            Text = suggestion.Insert;
        }
    }

    /// <summary>
    /// Enter: runs the typed text through the command line - a command (an unknown name, or any name once Up / Down
    /// picked a suggestion, takes the selected suggestion), an answer to the running command, or, when empty, "repeat the last command" / "accept the
    /// prompt's default" exactly as the command line does.
    /// </summary>
    public void Submit()
    {
        var text = Text.Trim();
        if (_offersValues)
        {
            // CR-30: a value picked (or the only one the typed text matches) runs; what was typed runs when it is a value
            // itself or nothing was picked.
            if (SelectedSuggestion is { } value && (_picked || (text.Length > 0 && Suggestions.Count == 1 && !string.Equals(value.Insert, text, StringComparison.OrdinalIgnoreCase))))
            {
                text = value.Insert;
            }
        }
        else if (_commandLine.ActiveCommandName is null && text.Length > 0 && SelectedSuggestion is { } suggestion)
        {
            var (token, argument) = CommandLineViewModel.SplitFirstToken(text);
            if (_picked || !_commandLine.Registry.TryResolve(token, out _))
            {
                text = argument.Length == 0 ? suggestion.Name : $"{suggestion.Name} {argument}";
            }
        }

        Close();
        _commandLine.InputText = text;
        _commandLine.SubmitCommand.Execute(null);
    }

    /// <summary>Up / Down: moves through the suggestions; without suggestions (or once a recall started), walks
    /// through earlier input.</summary>
    public void Move(int delta)
    {
        if (_browsingHistory || Suggestions.Count == 0)
        {
            _browsingHistory = true;
            if (delta < 0)
            {
                _commandLine.HistoryPreviousCommand.Execute(null);
            }
            else
            {
                _commandLine.HistoryNextCommand.Execute(null);
            }

            _settingText = true;
            try
            {
                Text = _commandLine.InputText;
            }
            finally
            {
                _settingText = false;
            }

            Suggestions.Clear(); // the recalled line runs as it is
            SelectedSuggestion = null;
            OnPropertyChanged(nameof(HasSuggestions));
            return;
        }

        _picked = true;
        var index = SelectedSuggestion is null ? -1 : Suggestions.IndexOf(SelectedSuggestion);
        SelectedSuggestion = Suggestions[Math.Clamp(index + delta, 0, Suggestions.Count - 1)];
    }

    /// <summary>
    /// Esc (SH-14: cancel the step, then the command, then close): an open box closes first; otherwise a running
    /// command is cancelled. Returns true when the key was used here, false when the canvas should also handle it
    /// (it cancels its tool).
    /// </summary>
    public bool Escape()
    {
        if (IsOpen)
        {
            Close();
            return true;
        }

        if (_commandLine.ActiveCommandName is not null)
        {
            _commandLine.CancelCommand.Execute(null);
        }

        return false;
    }

    partial void OnTextChanged(string value)
    {
        if (IsOpen && !_settingText)
        {
            _browsingHistory = false;
            _picked = false;
            UpdateSuggestions();
        }
    }

    partial void OnIsOpenChanged(bool value) => OnPropertyChanged(nameof(IsPromptVisible));

    partial void OnSelectedSuggestionChanged(CommandSuggestion? oldValue, CommandSuggestion? newValue)
    {
        if (oldValue is not null)
        {
            oldValue.IsSelected = false;
        }

        if (newValue is not null)
        {
            newValue.IsSelected = true;
        }
    }

    private void OnCommandLineChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(CommandLineViewModel.ActiveCommandName) or nameof(CommandLineViewModel.ActivePrompt))
        {
            OnPropertyChanged(nameof(Prompt));
            OnPropertyChanged(nameof(IsPromptVisible));
            if (IsOpen)
            {
                // A question started (or ended) while the box is open: what was typed was for something else - its
                // values show from scratch.
                Text = string.Empty;
                UpdateSuggestions();
            }
        }
    }

    // CR-30: the list shows values (of the waiting question, or of the command typed before a space), not commands.
    private bool _offersValues;

    /// <summary>Commands whose name or an alias starts with the first typed word: exact matches first, then
    /// aliases, then names, alphabetically. CR-30: while a command waits, or once a command and a space are typed, the
    /// values it takes instead.</summary>
    private void UpdateSuggestions()
    {
        Suggestions.Clear();
        _offersValues = false;
        var (token, argument) = CommandLineViewModel.SplitFirstToken(Text);
        if (_commandLine.ActiveCommandName is not null)
        {
            OfferValues(_commandLine.ActiveValues, Text.Trim(), prefix: null);
            return;
        }

        if (Text.TrimStart().Contains(' ', StringComparison.Ordinal) && _commandLine.Registry.TryResolve(token, out var typed))
        {
            OfferValues(_commandLine.ValuesOf(typed!.Name), argument, prefix: typed.Name);
            return;
        }

        if (token.Length > 0)
        {
            var ranked = _commandLine.Registry.VisibleCommands
                .Select(c => (Command: c, Rank: Rank(c, token)))
                .Where(x => x.Rank < int.MaxValue)
                .OrderBy(x => x.Rank)
                .ThenBy(x => x.Command.Name.Length)
                .ThenBy(x => x.Command.Name, StringComparer.Ordinal)
                .Take(MaxSuggestions);
            foreach (var (command, _) in ranked)
            {
                Suggestions.Add(new CommandSuggestion(command.Name, string.Join(", ", command.Aliases), _labelOf(command.Name)));
            }
        }

        SelectedSuggestion = Suggestions.FirstOrDefault();
        OnPropertyChanged(nameof(HasSuggestions));
    }

    /// <summary>CR-30: the values that contain the typed text, those that start with it first; none picked while nothing
    /// is typed (Enter keeps the question's default).</summary>
    private void OfferValues(IReadOnlyList<Dcad.Sdk.Ui.CommandValue> values, string typed, string? prefix)
    {
        _offersValues = values.Count > 0;
        foreach (var value in values
            .Where(v => typed.Length == 0 || v.Value.Contains(typed, StringComparison.OrdinalIgnoreCase) || (v.Detail?.Contains(typed, StringComparison.OrdinalIgnoreCase) ?? false))
            .OrderBy(v => v.Value.StartsWith(typed, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .Take(MaxSuggestions))
        {
            Suggestions.Add(new CommandSuggestion(value.Value, string.Empty, value.Detail, prefix is null ? value.Value : $"{prefix} {value.Value}"));
        }

        SelectedSuggestion = typed.Length == 0 ? null : Suggestions.FirstOrDefault();
        OnPropertyChanged(nameof(HasSuggestions));
    }

    private static int Rank(Commands.CommandDescriptor command, string token)
    {
        if (string.Equals(command.Name, token, StringComparison.OrdinalIgnoreCase)
            || command.Aliases.Any(a => string.Equals(a, token, StringComparison.OrdinalIgnoreCase)))
        {
            return 0;
        }

        if (command.Name.StartsWith(token, StringComparison.OrdinalIgnoreCase))
        {
            return 1;
        }

        return command.Aliases.Any(a => a.StartsWith(token, StringComparison.OrdinalIgnoreCase)) ? 2 : int.MaxValue;
    }
}
