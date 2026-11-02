// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Sdk.Ui;

namespace Dcad.App.Commands;

/// <summary>A command with no prompt: runs once and completes immediately (e.g. DRC, or UNDO with its typed arguments).</summary>
public sealed class ActionCommandSession(Action<string> execute) : ICommandSession
{
    /// <summary>A command that ignores typed arguments.</summary>
    public ActionCommandSession(Action execute)
        : this(_ => execute())
    {
    }

    public string? Start(string arguments)
    {
        execute(arguments);
        return null;
    }

    public string? HandleInput(string input) => null;
}
