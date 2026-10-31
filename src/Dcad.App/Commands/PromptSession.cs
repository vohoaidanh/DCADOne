// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Sdk.Ui;

namespace Dcad.App.Commands;

/// <summary>
/// A command that asks one question and acts on the typed answer (e.g. PLACEDEVICE's "Device tag:").
/// <paramref name="start"/> returns the prompt, or null when the command cannot run (it reported why);
/// <paramref name="answer"/> handles the reply and returns a follow-up prompt, or null when done. Arguments typed after
/// the command name ("PD K1") answer the first prompt straight away.
/// </summary>
public sealed class PromptSession(Func<string?> start, Func<string, string?> answer) : ICommandSession
{
    public string? Start(string arguments)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        var prompt = start();
        return prompt is not null && arguments.Length > 0 ? answer(arguments) : prompt;
    }

    public string? HandleInput(string input) => answer(input);
}
