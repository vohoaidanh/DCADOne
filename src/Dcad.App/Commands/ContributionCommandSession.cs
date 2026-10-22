// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Sdk.Ui;

namespace Dcad.App.Commands;

/// <summary>A command session that takes the text typed after the command name at start (e.g. "HELLO world").</summary>
public interface IArgumentCommandSession : ICommandSession
{
    /// <summary>Starts with <paramref name="argument"/> ("" when none was typed); returns a prompt, or null when done.</summary>
    string? Start(string argument);
}

/// <summary>
/// Runs a plugin's <see cref="ICommandContribution"/> (M5-T13): with arguments typed after its name, at once; without,
/// after its <see cref="ICommandContribution.Prompt"/> if it has one. Its feedback goes to the command line.
/// </summary>
public sealed class ContributionCommandSession(ICommandContribution command, IUiHost host, Action<string> report) : IArgumentCommandSession
{
    public string? Start() => Start(string.Empty);

    public string? Start(string argument)
    {
        ArgumentNullException.ThrowIfNull(argument);
        if (argument.Length == 0 && command.Prompt is { } prompt)
        {
            return prompt;
        }

        Run(argument);
        return null;
    }

    public string? HandleInput(string input)
    {
        Run(input);
        return null;
    }

    private void Run(string arguments)
    {
        if (command.Execute(host, arguments) is { } feedback)
        {
            report(feedback);
        }
    }
}
