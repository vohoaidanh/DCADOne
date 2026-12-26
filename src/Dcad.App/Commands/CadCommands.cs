// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.App.Localization;
using Dcad.App.ViewModels;
using Dcad.Core;
using Dcad.Sdk.Ui;

namespace Dcad.App.Commands;

/// <summary>
/// The shell's own typed commands (docs/07-ui-ux.md section 4): UNDO / REDO, DRC, PROPERTIES, EXPORTPDF / PRINT (RP-01,
/// RP-02: every page kind of the project, so the shell's), EXPORTTABLES (RP-05), RELEASE (CR-48) - global, every workspace has them. NEWDEVICE and the drawing
/// commands are the Schematic module's (its page commands).
/// </summary>
public static class CadCommands
{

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
            Stepped("UNDO", session.Undo),
            Stepped("REDO", session.Redo),
            Immediate("DRC", [], () => WithProject("DRC", () =>
            {
                var (summary, severity) = shell!.RunDrc();
                report($"DRC: {summary}", severity);
            })),
            Immediate("PROPERTIES", [], () => shell?.ShowProperties()),
            Immediate("EXPORTPDF", [], () => WithProject("EXPORTPDF", () => BackgroundTask.Run(shell!.ExportPdfAsync(print: false)))),
            Immediate("PRINT", [], () => WithProject("PRINT", () => BackgroundTask.Run(shell!.ExportPdfAsync(print: true)))),
            Immediate("RELEASE", [], () => WithProject("RELEASE", () => BackgroundTask.Run(shell!.ReleaseAsync()))),
            new("EXPORTTABLES", ["EXPORTEXCEL"], () => new ActionCommandSession(arguments =>
                WithProject("EXPORTTABLES", () => BackgroundTask.Run(shell!.ExportTablesAsync(arguments.Trim().Length == 0 ? null : arguments.Trim().ToLowerInvariant()))))),
        ];
    }
}
