// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.App.ViewModels;
using Dcad.Modules.Schematic;
using Dcad.Modules.Schematic.Pages;

namespace Dcad.App.Commands;

/// <summary>
/// The command/alias table from docs/07-ui-ux.md section 4, acting on <see cref="ISchematicHost.ActiveSheet"/>
/// (M5-T7). Tools (WIRE, MOVE, PLACEDEVICE, LABEL, TEXT) switch the active sheet's tool; selection commands
/// (ROTATE, MIRROR, DELETE) act at once on what is selected there; DRC runs the rules into the DRC panel. COPY
/// and RENUMBER belong to later tasks and still report that they are not available, rather than silently doing nothing.
/// </summary>
public static class CadCommands
{
    /// <summary>Scope of the Schematic workspace's typed commands (docs/ui SH-25).</summary>
    public const string SchematicScope = SchematicModule.WorkspaceId;

    /// <summary>The scope a built-in command is registered in: global for the commands every workspace has
    /// (undo / redo, zoom, DRC), the Schematic workspace for the drawing commands.</summary>
    public static string? ScopeOf(string commandName) =>
        commandName is "UNDO" or "REDO" or "ZOOM" or "DRC" ? null : SchematicScope;

    public static IReadOnlyList<CommandDescriptor> CreateAll(ProjectSessionViewModel session, Action<string> report, ISchematicHost? host = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(report);

        CommandDescriptor Immediate(string name, string[] aliases, Action execute) =>
            new(name, aliases, () => new ActionCommandSession(execute));

        CommandDescriptor Pending(string name, string[] aliases) =>
            Immediate(name, aliases, () => report($"{name}: not available yet."));

        // The active sheet, or null after reporting why the command cannot run.
        SheetEditorViewModel? Sheet(string name)
        {
            if (host?.ActiveSheet is { IsRemoved: false } sheet)
            {
                return sheet;
            }

            report($"{name}: open a sheet first.");
            return null;
        }

        CommandDescriptor OnSheet(string name, string[] aliases, Action<SheetEditorViewModel> execute) =>
            Immediate(name, aliases, () =>
            {
                if (Sheet(name) is { } sheet)
                {
                    execute(sheet);
                }
            });

        CommandDescriptor Asking(string name, string[] aliases, string prompt, Action<SheetEditorViewModel, string> answer) =>
            new(name, aliases, () =>
            {
                SheetEditorViewModel? sheet = null;
                return new PromptSession(
                    () => (sheet = Sheet(name)) is null ? null : prompt,
                    input =>
                    {
                        if (input.Trim().Length == 0)
                        {
                            report($"{name}: cancelled.");
                        }
                        else
                        {
                            answer(sheet!, input.Trim());
                        }

                        return null;
                    });
            });

        void WithProject(string name, Action action)
        {
            if (session.Store is null)
            {
                report($"{name}: open or create a project first.");
            }
            else if (host is null)
            {
                report($"{name}: not available in this context.");
            }
            else
            {
                action();
            }
        }

        void PlaceDevice(SheetEditorViewModel sheet, string input)
        {
            // "K1" or "K1 coil": the device tag, then optionally one of its part's symbol ids.
            var parts = input.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var device = session.Store?.Current.Devices.Values.FirstOrDefault(d => string.Equals(d.Tag.Trim(), parts[0], StringComparison.OrdinalIgnoreCase));
            if (device is null)
            {
                report($"PLACEDEVICE: no device with tag '{parts[0]}'.");
                return;
            }

            sheet.UsePlaceDevice(device.Id, parts.Length > 1 ? parts[1] : null);
            report($"PLACEDEVICE: click to place {device.Tag}.");
        }

        void OffSheet(SheetEditorViewModel sheet, string input)
        {
            // "TAG.PORT.PIN", split from the right so a tag may itself contain dots.
            var pinDot = input.LastIndexOf('.');
            var portDot = pinDot > 0 ? input.LastIndexOf('.', pinDot - 1) : -1;
            var document = session.Store?.Current;
            if (portDot <= 0 || document is null)
            {
                report($"OFFSHEET: expected TAG.PORT.PIN, got '{input}'.");
                return;
            }

            var tag = input[..portDot];
            var device = document.Devices.Values.FirstOrDefault(d => string.Equals(d.Tag.Trim(), tag, StringComparison.OrdinalIgnoreCase));
            if (device is null)
            {
                report($"OFFSHEET: no device with tag '{tag}'.");
                return;
            }

            sheet.FinishWireOffSheet(new Dcad.Core.PinRef(device.Id, input[(portDot + 1)..pinDot], input[(pinDot + 1)..]));
        }

        // OFFSHEET (docs/07-ui-ux.md section 6): Enter = pending, finished on another sheet; L = pick the pin from a
        // list; or the other end typed as TAG.PORT.PIN (e.g. "O SP1.P.1").
        CommandDescriptor OffSheetCommand() => new("OFFSHEET", ["O"], () =>
        {
            SheetEditorViewModel? sheet = null;
            return new PromptSession(
                () => (sheet = Sheet("OFFSHEET")) is null ? null : "Other end: Enter = continue on another sheet, [L]ist, or TAG.PORT.PIN <Enter>:",
                input =>
                {
                    var text = input.Trim();
                    if (text.Length == 0)
                    {
                        host!.BeginPendingWire();
                    }
                    else if (text is "L" or "l")
                    {
                        host!.PickPin(pin => sheet!.FinishWireOffSheet(pin));
                    }
                    else
                    {
                        OffSheet(sheet!, text);
                    }

                    return null;
                });
        });

        CommandDescriptor Delete() => new("DELETE", ["E"], () =>
        {
            SheetEditorViewModel? sheet = null;
            return new PromptSession(
                () =>
                {
                    sheet = Sheet("DELETE");
                    if (sheet is null)
                    {
                        return null;
                    }

                    if (sheet.SelectedSymbols.Count == 0)
                    {
                        // Only wires (or nothing) selected: no device question to ask.
                        if (!sheet.DeleteSelection(withDevices: false))
                        {
                            report("DELETE: nothing selected.");
                        }

                        return null;
                    }

                    return "Delete the devices too? [Y/N] <N>:";
                },
                input =>
                {
                    sheet!.DeleteSelection(withDevices: input.Trim().StartsWith('Y') || input.Trim().StartsWith('y'));
                    return null;
                });
        });

        CommandDescriptor[] all =
        [
            OnSheet("SELECT", [], s => s.UseSelect()),
            OnSheet("WIRE", ["W"], s => s.UseWire()),
            OffSheetCommand(),
            Asking("PLACEDEVICE", ["PD"], "Device tag [symbol]:", PlaceDevice),
            Immediate("NEWDEVICE", ["ND"], () => WithProject("NEWDEVICE", () => host!.NewDevice())),
            Immediate("NEWSHEET", [], () => WithProject("NEWSHEET", () => host!.NewSheet())),
            Immediate("NEXTPAGE", [], () => WithProject("NEXTPAGE", () => host!.StepSheet(+1))),
            Immediate("PREVPAGE", [], () => WithProject("PREVPAGE", () => host!.StepSheet(-1))),
            OnSheet("MOVE", ["M"], s => s.UseMove()),
            Pending("COPY", ["CO"]),
            OnSheet("ROTATE", ["RO"], s =>
            {
                if (!s.RotateSelection())
                {
                    report("ROTATE: select symbols first.");
                }
            }),
            OnSheet("MIRROR", ["MI"], s =>
            {
                if (!s.MirrorSelection())
                {
                    report("MIRROR: select symbols first.");
                }
            }),
            Delete(),
            OnSheet("SPLICE", ["SP"], s => s.UseSplice()),
            Asking("LABEL", ["L"], "Signal name:", (s, name) => s.UseLabel(name)),
            Asking("TEXT", ["T"], "Text:", (s, text) => s.UseText(text)),
            Asking("ZOOM", ["Z"], "[E]xtents:", (s, option) =>
            {
                if (option.StartsWith('E') || option.StartsWith('e'))
                {
                    s.ZoomToSheet();
                }
                else
                {
                    report($"ZOOM: unknown option '{option}'.");
                }
            }),
            Immediate("UNDO", [], session.Undo),
            Immediate("REDO", [], session.Redo),
            Pending("RENUMBER", ["RN"]),
            Immediate("DRC", [], () => WithProject("DRC", () => report($"DRC: {host!.RunDrc()}"))),
        ];
        return [.. all.Select(d => d with { Scope = ScopeOf(d.Name) })];
    }
}
