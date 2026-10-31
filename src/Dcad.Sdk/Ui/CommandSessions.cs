// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Sdk.Ui;

/// <summary>
/// One run of a typed command (docs/07-ui-ux.md section 4: "Commands print prompts in the command line"). A command
/// that needs nothing more finishes in <see cref="Start"/> (returns null); one that asks returns its prompt, and every
/// line typed next goes to <see cref="HandleInput"/> until it too returns null. Escape ends the run without a call.
/// The host reports an exception thrown here as the command's failure and ends the run; it never reaches the app.
/// </summary>
public interface ICommandSession
{
    /// <summary>Starts the run with the text typed after the command name ("" when none, e.g. "PD K1" gives "K1").
    /// Returns the first prompt, or null when done.</summary>
    string? Start(string arguments);

    /// <summary>Handles one typed line (possibly empty: Enter accepts a default); returns the next prompt, or null when done.</summary>
    string? HandleInput(string input);
}

/// <summary>
/// The run of a one-step <see cref="ICommandContribution"/>: with arguments typed after its name it executes at once;
/// without, it first asks its <see cref="ICommandContribution.Prompt"/> if it has one. Feedback goes to
/// <see cref="IUiHost.Report"/>.
/// </summary>
public sealed class PromptedCommandSession(ICommandContribution command, IUiHost host) : ICommandSession
{
    public string? Start(string arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        if (arguments.Length == 0 && command.Prompt is { } prompt)
        {
            return prompt;
        }

        Run(arguments);
        return null;
    }

    public string? HandleInput(string input)
    {
        ArgumentNullException.ThrowIfNull(input);
        Run(input);
        return null;
    }

    private void Run(string arguments)
    {
        if (command.Execute(host, arguments) is { } feedback)
        {
            host.Report(feedback);
        }
    }
}
