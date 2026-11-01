// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Modules.Schematic.Devices;
using Dcad.Modules.Schematic.Wires;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>
/// The schematic's typed commands (docs/07-ui-ux.md section 4), acting on the active page of
/// <see cref="SchematicPages"/>. Tools (WIRE, MOVE, PLACEDEVICE, LABEL, TEXT) switch the active page's tool; selection
/// commands (ROTATE, MIRROR, DELETE) act at once on what is selected there. COPY and RENUMBER belong to later tasks and
/// still say that they are not available, rather than silently doing nothing. DEVICES and WIRES open the tables (the
/// ribbon's Tables group). ZOOM is global (every workspace has it),
/// the others are scoped to the Schematic workspace (SH-25).
/// </summary>
public static class PageCommands
{
    /// <summary>Command name and its first alias, as shown next to a menu item (the context menu, SH-28).</summary>
    public static IReadOnlyDictionary<string, string> FirstAliases { get; } =
        All().Where(c => c.Aliases.Count > 0).ToDictionary(c => c.Name, c => c.Aliases[0], StringComparer.OrdinalIgnoreCase);

    public static IReadOnlyList<ICommandContribution> All()
    {
        PageCommand Immediate(string name, string[] aliases, Action<IUiHost> execute) =>
            new(name, aliases, host => new StepSession(
                () =>
                {
                    execute(host);
                    return null;
                },
                _ => null));

        PageCommand Pending(string name, string[] aliases) => Immediate(name, aliases, host => host.Report($"{name}: not available yet."));

        PageCommand OnPage(string name, string[] aliases, Action<IUiHost, SheetEditorViewModel> execute) =>
            Immediate(name, aliases, host =>
            {
                if (Page(host, name) is { } page)
                {
                    execute(host, page);
                }
            });

        PageCommand Asking(string name, string[] aliases, string prompt, Action<IUiHost, SheetEditorViewModel, string> answer) =>
            new(name, aliases, host =>
            {
                SheetEditorViewModel? page = null;
                return new StepSession(
                    () => (page = Page(host, name)) is null ? null : prompt,
                    input =>
                    {
                        if (input.Trim().Length == 0)
                        {
                            host.Report($"{name}: cancelled.");
                        }
                        else
                        {
                            answer(host, page!, input.Trim());
                        }

                        return null;
                    });
            });

        PageCommand WithProject(string name, Action<SchematicPages> action) =>
            Immediate(name, [], host =>
            {
                if (host.Store is null)
                {
                    host.Report($"{name}: open or create a project first.");
                }
                else
                {
                    action(SchematicPages.For(host));
                }
            });

        PageCommand[] all =
        [
            OnPage("SELECT", [], (_, p) => p.UseSelect()),
            OnPage("WIRE", ["W"], (_, p) => p.UseWire()),
            OffSheetCommand(),
            Asking("PLACEDEVICE", ["PD"], "Device tag [symbol]:", PlaceDevice),
            WithProject("NEWSHEET", pages => pages.NewPage()),
            WithProject("NEXTPAGE", pages => pages.Step(+1)) with { IsTransparent = true },
            WithProject("PREVPAGE", pages => pages.Step(-1)) with { IsTransparent = true },
            Immediate("DEVICES", [], host => host.OpenView(DevicesDocumentKind.KindId)),
            Immediate("WIRES", [], host => host.OpenView(WiresDocumentKind.KindId)),
            OnPage("MOVE", ["M"], (_, p) => p.UseMove()),
            Pending("COPY", ["CO"]),
            OnPage("ROTATE", ["RO"], (host, p) =>
            {
                if (!p.RotateSelection())
                {
                    host.Report("ROTATE: select symbols first.");
                }
            }),
            OnPage("MIRROR", ["MI"], (host, p) =>
            {
                if (!p.MirrorSelection())
                {
                    host.Report("MIRROR: select symbols first.");
                }
            }),
            DeleteCommand(),
            OnPage("SPLICE", ["SP"], (_, p) => p.UseSplice()),
            Asking("LABEL", ["L"], "Signal name:", (_, p, name) => p.UseLabel(name)),
            Asking("TEXT", ["T"], "Text:", (_, p, text) => p.UseText(text)),
            Asking("ZOOM", ["Z"], "[E]xtents:", (host, p, option) =>
            {
                if (option.StartsWith('E') || option.StartsWith('e'))
                {
                    p.ZoomToSheet();
                }
                else
                {
                    host.Report($"ZOOM: unknown option '{option}'.");
                }
            }) with { IsGlobal = true },
            Pending("RENUMBER", ["RN"]),
        ];
        return all;
    }

    // The active page, or null after saying why the command cannot run.
    private static SheetEditorViewModel? Page(IUiHost host, string name)
    {
        if (SchematicPages.For(host).Active is { } page)
        {
            return page;
        }

        host.Report($"{name}: open a sheet first.");
        return null;
    }

    private static void PlaceDevice(IUiHost host, SheetEditorViewModel page, string input)
    {
        // "K1" or "K1 coil": the device tag, then optionally one of its part's symbol ids.
        var parts = input.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var device = host.Store?.Current.Devices.Values.FirstOrDefault(d => string.Equals(d.Tag.Trim(), parts[0], StringComparison.OrdinalIgnoreCase));
        if (device is null)
        {
            host.Report($"PLACEDEVICE: no device with tag '{parts[0]}'.");
            return;
        }

        page.UsePlaceDevice(device.Id, parts.Length > 1 ? parts[1] : null);
        host.Report($"PLACEDEVICE: click to place {device.Tag}.");
    }

    private static void OffSheet(IUiHost host, SheetEditorViewModel page, string input)
    {
        // "TAG.PORT.PIN", split from the right so a tag may itself contain dots.
        var pinDot = input.LastIndexOf('.');
        var portDot = pinDot > 0 ? input.LastIndexOf('.', pinDot - 1) : -1;
        var document = host.Store?.Current;
        if (portDot <= 0 || document is null)
        {
            host.Report($"OFFSHEET: expected TAG.PORT.PIN, got '{input}'.");
            return;
        }

        var tag = input[..portDot];
        var device = document.Devices.Values.FirstOrDefault(d => string.Equals(d.Tag.Trim(), tag, StringComparison.OrdinalIgnoreCase));
        if (device is null)
        {
            host.Report($"OFFSHEET: no device with tag '{tag}'.");
            return;
        }

        page.FinishWireOffSheet(new PinRef(device.Id, input[(portDot + 1)..pinDot], input[(pinDot + 1)..]));
    }

    // OFFSHEET (docs/07-ui-ux.md section 6): Enter = pending, finished on another page; L = pick the pin from a list; or
    // the other end typed as TAG.PORT.PIN (e.g. "O SP1.P.1").
    private static PageCommand OffSheetCommand() => new("OFFSHEET", ["O"], host =>
    {
        SheetEditorViewModel? page = null;
        return new StepSession(
            () => (page = Page(host, "OFFSHEET")) is null ? null : "Other end: Enter = continue on another sheet, [L]ist, or TAG.PORT.PIN <Enter>:",
            input =>
            {
                var text = input.Trim();
                var pages = SchematicPages.For(host);
                if (text.Length == 0)
                {
                    pages.BeginPendingWire();
                }
                else if (text is "L" or "l")
                {
                    _ = PickPinAsync(host, pages, page!);
                }
                else
                {
                    OffSheet(host, page!, text);
                }

                return null;
            });
    });

    /// <summary>OFFSHEET + L runs on after its command step returned (the dialog is awaited), so the command line's fault
    /// barrier no longer covers it: a failure is reported here instead of vanishing in a discarded task.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031", Justification = "Fault barrier around a step that outlives its command.")]
    private static async Task PickPinAsync(IUiHost host, SchematicPages pages, SheetEditorViewModel target)
    {
        try
        {
            await pages.PickPinAsync(pin => target.FinishWireOffSheet(pin)).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or StackOverflowException))
        {
            host.Report($"OFFSHEET: {ex.Message}");
        }
    }

    private static PageCommand DeleteCommand() => new("DELETE", ["E"], host =>
    {
        SheetEditorViewModel? page = null;
        return new StepSession(
            () =>
            {
                page = Page(host, "DELETE");
                if (page is null)
                {
                    return null;
                }

                if (page.SelectedSymbols.Count == 0)
                {
                    // Only wires (or nothing) selected: no device question to ask.
                    if (!page.DeleteSelection(withDevices: false))
                    {
                        host.Report("DELETE: nothing selected.");
                    }

                    return null;
                }

                return "Delete the devices too? [Y/N] <N>:";
            },
            input =>
            {
                page!.DeleteSelection(withDevices: input.Trim().StartsWith('Y') || input.Trim().StartsWith('y'));
                return null;
            });
    });

    /// <summary>One schematic command; every run gets a fresh session.</summary>
    private sealed record PageCommand(string Name, IReadOnlyList<string> Aliases, Func<IUiHost, ICommandSession> Start) : ICommandContribution
    {
        /// <summary>A command every workspace can type (ZOOM).</summary>
        public bool IsGlobal { get; init; }

        /// <summary>Runs beside a waiting command (NEXTPAGE / PREVPAGE from the ribbon).</summary>
        public bool IsTransparent { get; init; }

        public string? Scope => IsGlobal ? null : SchematicModule.WorkspaceId;

        public ICommandSession CreateSession(IUiHost host) => Start(host);
    }

    /// <summary>A command asking one question and acting on the answer: <paramref name="start"/> returns the prompt (null
    /// when the command already finished or cannot run), <paramref name="answer"/> handles each reply and returns a
    /// follow-up prompt or null. Arguments typed after the name ("PD K1") answer the first prompt straight away.</summary>
    private sealed class StepSession(Func<string?> start, Func<string, string?> answer) : ICommandSession
    {
        public string? Start(string arguments)
        {
            ArgumentNullException.ThrowIfNull(arguments);
            var prompt = start();
            return prompt is not null && arguments.Length > 0 ? answer(arguments) : prompt;
        }

        public string? HandleInput(string input) => answer(input);
    }
}
