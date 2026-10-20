// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.App.Commands;

/// <summary>
/// One in-progress invocation of a <see cref="CommandDescriptor"/>. Models docs/07-ui-ux.md section 4's
/// "Commands print prompts in the command line and accept typed coordinates where relevant": a command
/// that needs no further input completes in <see cref="Start"/> (returns null); one that prompts (e.g.
/// future "Pick start pin:") returns the prompt text, and <see cref="HandleInput"/> is then called with
/// each subsequent line until it too returns null.
/// </summary>
public interface ICommandSession
{
    string? Start();

    string? HandleInput(string input);
}
