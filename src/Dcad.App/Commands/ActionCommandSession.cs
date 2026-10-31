// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Sdk.Ui;

namespace Dcad.App.Commands;

/// <summary>A command with no prompt: runs once and completes immediately (e.g. UNDO, REDO); typed arguments are ignored.</summary>
public sealed class ActionCommandSession(Action execute) : ICommandSession
{
    public string? Start(string arguments)
    {
        execute();
        return null;
    }

    public string? HandleInput(string input) => null;
}
