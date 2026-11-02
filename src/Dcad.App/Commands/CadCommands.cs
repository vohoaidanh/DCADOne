// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.App.Localization;
using Dcad.App.ViewModels;
using Dcad.Modules.Schematic;
using Dcad.Sdk.Ui;

namespace Dcad.App.Commands;

/// <summary>
/// The shell's own typed commands (docs/07-ui-ux.md section 4): UNDO / REDO, DRC, PROPERTIES - global, every workspace
/// has them - and NEWDEVICE (Schematic workspace, its dialog is the shell's until the device editor moves). The drawing
/// commands are the Schematic module's (<c>Dcad.Modules.Schematic.Pages.PageCommands</c>).
/// </summary>
public static class CadCommands
{
    /// <summary>Scope of the Schematic workspace's typed commands (docs/ui SH-25).</summary>
    public const string SchematicScope = SchematicModule.WorkspaceId;

    public static IReadOnlyList<CommandDescriptor> CreateAll(ProjectSessionViewModel session, Action<string, MessageSeverity> report, IShellCommands? shell = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(report);

        CommandDescriptor Immediate(string name, string[] aliases, Action execute, string? scope = null) =>
            new(name, aliases, () => new ActionCommandSession(execute), scope);

        // UNDO 3 goes back three steps as one change (the History tab's click, SH-29).
        CommandDescriptor Stepped(string name, Action<int> step) =>
            new(name, [], () => new ActionCommandSession(arguments =>
            {
                if (arguments.Length == 0)
                {
                    step(1);
                }
                else if (int.TryParse(arguments, NumberStyles.None, CultureInfo.InvariantCulture, out var steps) && steps > 0)
                {
                    step(steps);
                }
                else
                {
                    report(Strings.CommandExpectedSteps.Replace("{0}", name, StringComparison.Ordinal), MessageSeverity.Warning);
                }
            }));

        void WithProject(string name, Action action)
        {
            if (session.Store is null)
            {
                report($"{name}: open or create a project first.", MessageSeverity.Warning);
            }
            else if (shell is null)
            {
                report($"{name}: not available in this context.", MessageSeverity.Warning);
            }
            else
            {
                action();
            }
        }

        return
        [
            Immediate("NEWDEVICE", ["ND"], () => WithProject("NEWDEVICE", () => shell!.NewDevice()), SchematicScope),
            Stepped("UNDO", session.Undo),
            Stepped("REDO", session.Redo),
            Immediate("DRC", [], () => WithProject("DRC", () =>
            {
                var (summary, severity) = shell!.RunDrc();
                report($"DRC: {summary}", severity);
            })),
            Immediate("PROPERTIES", [], () => shell?.ShowProperties()),
        ];
    }
}
