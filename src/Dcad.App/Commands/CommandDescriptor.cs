// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Sdk.Ui;

namespace Dcad.App.Commands;

/// <summary>
/// One entry of docs/07-ui-ux.md section 4's command table: a canonical <see cref="Name"/> (e.g.
/// "WIRE") plus its typed <see cref="Aliases"/> (e.g. "W"). <see cref="CreateSession"/> builds a fresh
/// <see cref="ICommandSession"/> per invocation, since a command may be invoked again while its
/// previous run is still open to further input. Contributed commands come from
/// <see cref="ICommandContribution.CreateSession"/>.
/// </summary>
/// <param name="Scope">The workspace the command belongs to (a workspace id, e.g. "schematic"), or null for a
/// global command that every workspace can type (docs/ui SH-25).</param>
/// <param name="IsTransparent">Runs beside a command waiting for input (<see cref="ICommandContribution.IsTransparent"/>).</param>
/// <param name="Hotkey">The letter that runs the command at once on a drawing (<see cref="ICommandContribution.Hotkey"/>), or null.</param>
/// <param name="Values">CR-30: the values its argument or question takes (<see cref="ICommandContribution.Values"/>), or null.</param>
public sealed record CommandDescriptor(
    string Name,
    IReadOnlyList<string> Aliases,
    Func<ICommandSession> CreateSession,
    string? Scope = null,
    bool IsTransparent = false,
    string? Hotkey = null,
    Func<IReadOnlyList<CommandValue>>? Values = null);
