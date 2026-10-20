// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.App.Commands;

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
    private ICommandSession? _activeSession;

    [ObservableProperty]
    private string _inputText = string.Empty;

    [ObservableProperty]
    private string? _activePrompt;

    [ObservableProperty]
    private string? _activeCommandName;

    public CommandLineViewModel(ProjectSessionViewModel session)
    {
        foreach (var descriptor in CadCommands.CreateAll(session, Echo))
        {
            _registry.Register(descriptor);
        }
    }

    public ObservableCollection<string> History { get; } = [];

    public IReadOnlyList<CommandDescriptor> Commands => _registry.Commands;

    /// <summary>The registry backing this command line, for registering further commands (e.g. a future plugin contribution) or for prompt-flow tests.</summary>
    public CommandRegistry Registry => _registry;

    [RelayCommand]
    private void Submit()
    {
        var text = InputText.Trim();
        InputText = string.Empty;
        if (text.Length == 0)
        {
            return;
        }

        if (_activeSession is { } session)
        {
            Echo(text);
            Continue(session, text);
            return;
        }

        Invoke(text);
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

    /// <summary>Resolves and starts <paramref name="nameOrAlias"/>, the same path a typed command line submission uses.</summary>
    public void Invoke(string nameOrAlias)
    {
        ArgumentNullException.ThrowIfNull(nameOrAlias);
        Echo(nameOrAlias);
        if (!_registry.TryResolve(nameOrAlias, out var descriptor) || descriptor is null)
        {
            Echo($"Unknown command: {nameOrAlias}");
            return;
        }

        var session = descriptor.CreateSession();
        ActiveCommandName = descriptor.Name;
        var prompt = session.Start();
        SetPromptState(session, prompt);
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

    private void Echo(string text) => History.Add(text);
}
