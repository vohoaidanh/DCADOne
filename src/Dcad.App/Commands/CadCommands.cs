// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.App.ViewModels;

namespace Dcad.App.Commands;

/// <summary>
/// The command/alias table from docs/07-ui-ux.md section 4. UNDO/REDO (via
/// <see cref="ProjectSessionViewModel"/>) and NEWDEVICE (M5-T6, opens the new-device dialog through
/// <c>newDevice</c>) are real. The schematic-editing tools (WIRE, PLACEDEVICE, MOVE, ...) need a canvas
/// and an open sheet that don't exist until M5-T7, so for now they register their name and aliases and
/// report that they're not available yet, rather than silently doing nothing or faking a result.
/// </summary>
public static class CadCommands
{
    public static IReadOnlyList<CommandDescriptor> CreateAll(ProjectSessionViewModel session, Action<string> report, Action? newDevice = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(report);

        CommandDescriptor Immediate(string name, string[] aliases, Action execute) =>
            new(name, aliases, () => new ActionCommandSession(execute));

        CommandDescriptor Pending(string name, string[] aliases) =>
            Immediate(name, aliases, () => report($"{name}: not available yet (needs an open sheet)."));

        void NewDevice()
        {
            if (session.Store is null)
            {
                report("NEWDEVICE: open or create a project first.");
            }
            else if (newDevice is null)
            {
                report("NEWDEVICE: not available in this context.");
            }
            else
            {
                newDevice();
            }
        }

        return
        [
            Immediate("SELECT", [], () => report("SELECT: default tool.")),
            Pending("WIRE", ["W"]),
            Pending("PLACEDEVICE", ["PD"]),
            Immediate("NEWDEVICE", ["ND"], NewDevice),
            Pending("MOVE", ["M"]),
            Pending("COPY", ["CO"]),
            Pending("ROTATE", ["RO"]),
            Pending("MIRROR", ["MI"]),
            Pending("DELETE", ["E"]),
            Pending("SPLICE", ["SP"]),
            Pending("LABEL", ["L"]),
            Pending("TEXT", ["T"]),
            Pending("ZOOM", ["Z"]),
            Immediate("UNDO", [], session.Undo),
            Immediate("REDO", [], session.Redo),
            Pending("RENUMBER", ["RN"]),
            Pending("DRC", []),
        ];
    }
}
