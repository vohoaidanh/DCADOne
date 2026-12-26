// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Devices;
using Dcad.Modules.Schematic.Ribbon;
using Dcad.Modules.Schematic.Wires;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>
/// The schematic's typed commands (docs/07-ui-ux.md section 4), acting on the active page of
/// <see cref="SchematicPages"/>. Tools (WIRE, MOVE, PLACEDEVICE, LABEL, TEXT) switch the active page's tool; selection
/// commands (ROTATE, MIRROR, DELETE) act at once on what is selected there. COPY belongs to a later task and
/// still say that they are not available, rather than silently doing nothing. DEVICES and WIRES open the tables (the
/// ribbon's Tables group). ZOOM is global (every workspace has it),
/// the others are scoped to the Schematic workspace (SH-25).
/// </summary>
public static class PageCommands
{
    /// <summary>Command name and its one-key shortcut, else its first alias, as shown next to a menu item (the context menu, SH-28).</summary>
    public static IReadOnlyDictionary<string, string> FirstAliases { get; } =
        All().Where(c => c.Hotkey is not null || c.Aliases.Count > 0).ToDictionary(c => c.Name, c => c.Hotkey ?? c.Aliases[0], StringComparer.OrdinalIgnoreCase);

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
                            host.Report(SchematicStrings.Said(name, SchematicStrings.MsgCancelled));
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
                    host.Report(SchematicStrings.Said(name, SchematicStrings.MsgNeedProject), MessageSeverity.Warning);
                }
                else
                {
                    action(SchematicPages.For(host));
                }
            });

        // A command that needs an open project and takes what was typed after its name at once (no prompt): PLACEPART
        // <part id> is how another module places by name (D-70).
        PageCommand WithProjectArguments(string name, Action<SchematicPages, string> action) =>
            new(name, [], host => new ArgumentSession(arguments =>
            {
                if (host.Store is null)
                {
                    host.Report(SchematicStrings.Said(name, SchematicStrings.MsgNeedProject), MessageSeverity.Warning);
                }
                else
                {
                    action(SchematicPages.For(host), arguments.Trim());
                }
            }));

        // A command that needs an open project (not a page) and asks one question; a null prompt ends it (it has said
        // why), and an empty answer keeps the value unless the command takes it as an answer (SIGNALNAME clears).
        PageCommand WithProjectAsking(string name, Func<IUiHost, string?> prompt, Action<IUiHost, string> answer, bool emptyIsAnswer = false) =>
            new(name, [], host => new StepSession(
                () =>
                {
                    if (host.Store is null)
                    {
                        host.Report(SchematicStrings.Said(name, SchematicStrings.MsgNeedProject), MessageSeverity.Warning);
                        return null;
                    }

                    return prompt(host);
                },
                input =>
                {
                    if (emptyIsAnswer || input.Trim().Length > 0)
                    {
                        answer(host, input.Trim());
                    }

                    return null;
                }));

        PageCommand[] all =
        [
            OnPage("SELECT", [], (_, p) => p.UseSelect()),
            OnPage("WIRE", ["W"], (_, p) => p.UseWire()) with { Hotkey = "W" },
            OffSheetCommand(),
            OnPage("PICKPIN", [], (host, p) =>
            {
                // Pick target pin (SR-WIRE-03): the searchable pin list for the wire being drawn - OFFSHEET's [L]ist.
                if (p.RoutingStartPin is null)
                {
                    host.Report(SchematicStrings.Said("PICKPIN", SchematicStrings.MsgStartWireOnPin), MessageSeverity.Warning);
                }
                else
                {
                    BackgroundTask.Run(PickPinAsync(host, "PICKPIN", SchematicPages.For(host), p));
                }
            }),
            GroundCommand(),
            RenameTagCommand(),
            WithProjectAsking("WIRECOLOR", host => SchematicStrings.Format(SchematicStrings.PromptWireColour, SchematicPages.For(host).WireDefaults.LastColor),
                (host, color) => WireDefaultEdits.SetColor(host, color)) with { ValuesFrom = ColourValues },
            // The prompt runs only with a project open (WithProjectAsking checks first).
            WithProjectAsking("WIRENUMBER", host => SchematicStrings.Format(SchematicStrings.PromptNextWireNumber, SchematicPages.For(host).WireDefaults.NumberFor(host.Store!.Current)),
                SetNextNumber),
            // CR-20: PD K1 [coil] places by tag; with nothing typed (the ribbon's Place device) the device is picked in a list.
            new PageCommand("PLACEDEVICE", ["PD"], host => new ArgumentSession(arguments =>
            {
                if (Page(host, "PLACEDEVICE") is not { } page)
                {
                    return;
                }

                if (arguments.Trim().Length > 0)
                {
                    PlaceDevice(host, page, arguments.Trim());
                }
                else if (host.Store?.Current.Devices.Count is null or 0)
                {
                    host.Report(SchematicStrings.Said("PLACEDEVICE", SchematicStrings.MsgNoDevicesYet), MessageSeverity.Warning);
                }
                else
                {
                    BackgroundTask.Run(PickDeviceAsync(host, SchematicPages.For(host), page));
                }
            })) with { ValuesFrom = DeviceTags },
            WithProject("NEWSHEET", pages => pages.List.NewPage()),
            WithProject("NEWPAGEDLG", pages => BackgroundTask.Run(pages.Dialogs.ShowNewPageDialogAsync())) with { Aliases = ["NEWPAGE", "NP"] },
            WithProject("DUPSHEET", pages => pages.List.DuplicatePage()) with { Aliases = ["DUPP", "DUPLICATEPAGE"] },
            WithProject("DELETEPAGE", pages => pages.List.DeletePage()) with { Aliases = ["DELPAGE"] },
            WithProject("PAGEPROPERTIES", pages => BackgroundTask.Run(pages.Dialogs.ShowPagePropertiesAsync())),
            WithProject("PAGEVALUES", pages => BackgroundTask.Run(pages.Dialogs.ShowApplyPageValuesAsync())), // CR-46
            // CR-36 a: the Plot frame dialog; PLOTFRAME <id> starts on that frame.
            WithProjectArguments("PLOTFRAME", (pages, id) => BackgroundTask.Run(pages.Dialogs.ShowPlotFrameDialogAsync(id.Length == 0 ? null : id))) with { ValuesFrom = ProjectFrames },
            WithProject("PROJECTPROPERTIES", pages => BackgroundTask.Run(pages.Dialogs.ShowProjectPropertiesAsync())) with { Aliases = ["PRJPROP"] },
            WithProject("REVISIONS", pages => BackgroundTask.Run(pages.Dialogs.ShowProjectPropertiesAsync(ProjectPropertiesViewModel.HistoryPage))),
            WithProject("NEXTPAGE", pages => pages.List.Step(+1)) with { IsTransparent = true },
            WithProject("PREVPAGE", pages => pages.List.Step(-1)) with { IsTransparent = true },
            Immediate("DEVICES", [], host => host.OpenView(DevicesDocumentKind.KindId)),
            Immediate("WIRES", [], host => host.OpenView(WiresDocumentKind.KindId)),
            Immediate("IOLIST", [], host => host.OpenView(Electrical.IoListDocumentKind.KindId)), // CR-31
            Immediate("PINOUT", [], host => host.OpenView(Electrical.PinoutDocumentKind.KindId)),
            Immediate("NETWORKS", [], host => host.OpenView(Electrical.NetworksDocumentKind.KindId)),
            Immediate("BOM", [], host => host.OpenView(Bom.BomDocumentKind.KindId)),
            OnPage("MOVE", ["M"], (_, p) => p.UseMove()),
            OnPage("COPY", ["CO"], (host, p) => Copy(host, p, cut: false)),
            OnPage("CUT", [], (host, p) => Copy(host, p, cut: true)),
            OnPage("PASTE", [], (host, p) =>
            {
                if (SchematicPages.For(host).Clipboard is { } clipboard)
                {
                    p.UsePaste(clipboard);
                }
                else
                {
                    host.Report(SchematicStrings.Format(SchematicStrings.CopyFirst, "PASTE"), MessageSeverity.Warning);
                }
            }),
            // SE-12: a copy of the selection at +10 mm / +10 mm, with no preview; the clipboard is left as it was.
            OnPage("DUPLICATE", [], (host, p) =>
            {
                if (p.CopySelection() is not { } copy)
                {
                    host.Report(SchematicStrings.Said("DUPLICATE", SchematicStrings.MsgSelectItems), MessageSeverity.Warning);
                }
                else
                {
                    p.PasteNow(copy, [new Point2(10, 10)]);
                }
            }),
            // SE-11: "3 10,0" = three more copies, each 10 mm further right.
            // DP-G3: an empty answer opens the Paste multiple dialog, "?" too (the menu's, CR-58); the typed form stays.
            new PageCommand("PASTEMULTIPLE", [], host =>
            {
                SheetEditorViewModel? page = null;
                return new StepSession(
                    () => (page = Page(host, "PASTEMULTIPLE")) is null ? null : SchematicStrings.PasteMultiplePrompt,
                    input =>
                    {
                        if (input.Trim() is "" or "?")
                        {
                            BackgroundTask.Run(ShowPasteMultipleAsync(host, page!));
                        }
                        else
                        {
                            PasteMultiple(host, page!, input.Trim());
                        }

                        return null;
                    });
            }),
            OnPage("ROTATE", ["RO"], (host, p) =>
            {
                if (!p.RotateSelection())
                {
                    host.Report(SchematicStrings.Format(p.SelectionIsLocked ? SchematicStrings.SymbolsAreLocked : SchematicStrings.SelectSymbolsFirst, "ROTATE"), MessageSeverity.Warning);
                }
            }) with { Hotkey = "R" },
            OnPage("MIRROR", ["MI"], (host, p) =>
            {
                if (!p.MirrorSelection())
                {
                    host.Report(SchematicStrings.Format(p.SelectionIsLocked ? SchematicStrings.SymbolsAreLocked : SchematicStrings.SelectSymbolsFirst, "MIRROR"), MessageSeverity.Warning);
                }
            }) with { Hotkey = "M" },
            OnPage("PLACEAGAIN", [], (host, p) =>
            {
                if (SchematicPages.For(host).LastPlacedDevice is { } last && host.Store?.Current.Devices.ContainsKey(last) == true)
                {
                    p.UsePlaceDevice(last);
                }
                else
                {
                    host.Report(SchematicStrings.Said("PLACEAGAIN", SchematicStrings.MsgPlaceDeviceFirst), MessageSeverity.Warning);
                }
            }),
            WithProject("CHANNELBOX", pages => BackgroundTask.Run(pages.Placing.ChannelBoxAsync())) with { Aliases = ["PLCBOX"] }, // CR-50
            WithProjectArguments("PLACEPART", (pages, id) =>
            {
                if (id.Length == 0)
                {
                    BackgroundTask.Run(pages.Placing.ChoosePartAsync());
                }
                else
                {
                    pages.Placing.PlaceById("PLACEPART", id, symbol: false);
                }
            }) with { Hotkey = "P" },
            WithProjectArguments("PLACESYM", (pages, id) =>
            {
                if (id.Length == 0)
                {
                    BackgroundTask.Run(pages.Placing.ChooseSymbolAsync());
                }
                else
                {
                    pages.Placing.PlaceById("PLACESYM", id, symbol: true);
                }
            }) with { Hotkey = "Y" },
            WithProject("INSERT", pages => pages.FindInPalette()) with { Hotkey = "I" }, // CR-55: the palette, ready to type in
            WithProject("CHANGEPART", pages => BackgroundTask.Run(pages.Devices.ChangePartAsync())),
            // D-74: New device is the module's (NEWDEVICE <part id> opens it with that part; IUiHost.NewDevice lands here).
            WithProjectArguments("NEWDEVICE", (pages, id) => BackgroundTask.Run(pages.Placing.NewDeviceAsync(id))) with { Aliases = ["ND"] },
            JoinCommand(),
            ResetRoutingCommand(),
            OnPage("RESETTEXTS", [], (host, p) =>
            {
                if (!p.ResetTextsOfSelection())
                {
                    host.Report(SchematicStrings.Format(SchematicStrings.SelectSymbolsFirst, "RESETTEXTS"), MessageSeverity.Warning);
                }
            }),
            // SE-18: the matches go to the Output panel, where a device tag or "wire N" is a link that jumps to it.
            WithProjectAsking("FIND", _ => SchematicStrings.PromptFind, FindInProject),
            new PageCommand("REPLACE", [], host =>
            {
                string? find = null;
                return new StepSession(
                    () =>
                    {
                        if (host.Store is not null)
                        {
                            return SchematicStrings.ReplaceFindPrompt;
                        }

                        host.Report(SchematicStrings.Said("REPLACE", SchematicStrings.MsgNeedProject), MessageSeverity.Warning);
                        return null;
                    },
                    input =>
                    {
                        if (find is null)
                        {
                            find = input.Trim();
                            if (find.Length > 0)
                            {
                                return SchematicStrings.Format(SchematicStrings.ReplaceWithPrompt, find);
                            }

                            BackgroundTask.Run(ShowReplaceAsync(host, null)); // DP-G3: an empty answer opens the dialog
                            return null;
                        }

                        ReplaceInProject(host, find, input.Trim());
                        return null;
                    });
            }),
            OnPage("PINNUMBERS", [], (_, p) => p.TogglePinNumbers()),
            Immediate("HIGHLIGHTNET", [], WireNetEdits.HighlightNet),
            Immediate("APPLYTONET", [], WireNetEdits.ApplyToNet),
            Immediate("NETPINS", [], WireNetEdits.ShowConnections),
            Immediate("TWIST", [], WireNetEdits.TwistTogether),
            WithProjectAsking("SIGNALNAME", host => WireNetEdits.Selected(host, "SIGNALNAME") is null ? null : SchematicStrings.SignalNamePrompt, WireNetEdits.SetSignalName, emptyIsAnswer: true) with { ValuesFrom = SignalValues },
            WithProjectAsking("WIRENO", host => WireNetEdits.OneSelected(host, "WIRENO") is null ? null : SchematicStrings.WireNumberPrompt, WireNetEdits.SetNumber),
            OnPage("WIRENUMBERS", [], (_, p) => p.ToggleWireNumbers()),
            OnPage("SIGNALNAMES", [], (_, p) => p.ToggleSignalNames()),
            OnPage("WIRECOLOURS", [], (_, p) => p.ToggleWireColours()),
            OnPage("WIRESPECS", [], (_, p) => p.ToggleWireSpecs()),
            // DELETE (CR-06): deletes what is selected on the page for real, with no question - a device goes with its last
            // symbol, wires with the symbols they are drawn to. Ctrl+Z brings it all back in one step.
            OnPage("DELETE", ["E"], (host, p) =>
            {
                if (!p.DeleteSelection(withDevices: false))
                {
                    host.Report(SchematicStrings.Said("DELETE", SchematicStrings.MsgNothingSelected), MessageSeverity.Warning);
                }
            }),
            // SE-09: Shift+Del - the devices of the selected symbols go even when other symbols draw them.
            OnPage("DELETEDEVICE", [], (host, p) =>
            {
                if (!p.DeleteSelection(withDevices: true))
                {
                    host.Report(SchematicStrings.Said("DELETEDEVICE", SchematicStrings.MsgNothingSelected), MessageSeverity.Warning);
                }
            }),
            OnPage("SELECTDEVICE", [], (host, p) => SelectLike(host, "SELECTDEVICE", p.SelectSameDevice())),
            OnPage("SELECTSAME", [], (host, p) => SelectLike(host, "SELECTSAME", p.SelectSamePart())),
            OnPage("LOCK", [], (host, p) => LockSelection(host, p, locked: true, "LOCK")),
            OnPage("UNLOCK", [], (host, p) => LockSelection(host, p, locked: false, "UNLOCK")),
            // SE-13: one key picks how the selected symbols line up.
            OnPage("ALIGN", ["AL"], (host, p) =>
            {
                if (p.SelectedSymbols.Count < 2)
                {
                    host.Report(SchematicStrings.Said("ALIGN", SchematicStrings.MsgSelectTwoSymbols), MessageSeverity.Warning);
                    return;
                }

                host.Ask("ALIGN", SchematicStrings.AlignPrompt, "LCRTMBHV", answer =>
                {
                SymbolAlignment? how = answer.Trim().ToUpperInvariant() switch
                {
                    "L" => SymbolAlignment.Left,
                    "C" => SymbolAlignment.Centre,
                    "R" => SymbolAlignment.Right,
                    "T" => SymbolAlignment.Top,
                    "M" => SymbolAlignment.Middle,
                    "B" => SymbolAlignment.Bottom,
                    "H" => SymbolAlignment.DistributeHorizontally,
                    "V" => SymbolAlignment.DistributeVertically,
                    _ => null,
                };
                if (how is null)
                {
                    host.Report(SchematicStrings.Said("ALIGN", SchematicStrings.MsgCancelled));
                }
                else if (!p.AlignSelection(how.Value) && p.SelectedSymbols.Count == 0)
                {
                    host.Report(SchematicStrings.Format(SchematicStrings.SelectSymbolsFirst, "ALIGN"), MessageSeverity.Warning);
                }

                return null;
                });
            }),
            OnPage("SPLICE", ["SP"], (_, p) => p.UseSplice()) with { Hotkey = "S" },
            // CR-32: one way to name a signal - the selected wires at once, else the wire clicked next; drawn as their labels.
            Asking("LABEL", ["L"], SchematicStrings.EditSignalPrompt, (host, p, name) =>
            {
                if (p.SelectedWires.Count > 0)
                {
                    WireNetEdits.SetSignalName(host, name);
                }
                else
                {
                    p.UseLabel(name);
                }
            }) with { Hotkey = "L", ValuesFrom = SignalValues },
            Asking("TEXT", ["T"], SchematicStrings.EditTextPrompt, (_, p, text) => p.UseText(text)) with { Hotkey = "T" },
            OnPage("LINE", ["LI"], (_, p) => p.UseLine()),
            OnPage("RECTANGLE", ["RECT", "REC"], (_, p) => p.UseRectangle()),
            OnPage("ELLIPSE", ["EL"], (_, p) => p.UseEllipse()),
            OnPage("POLYLINE", ["PL"], (_, p) => p.UsePolyline()),
            Asking("ZOOM", ["Z"], SchematicStrings.ZoomPrompt, Zoom) with { IsGlobal = true, IsTransparent = true },
            WithProject("RENUMBER", pages => BackgroundTask.Run(pages.Numbering.RenumberWiresAsync())) with { Aliases = ["RN"] },
            WithProject("LOCKNUMBERS", pages => pages.Numbering.LockNumbers()) with { Aliases = ["LOCKWIRES"] },
            WithProjectAsking("RENUMBERPAGES",
                _ => SchematicStrings.PromptStartNumber,
                (host, input) =>
                {
                    var start = 1;
                    if (!string.IsNullOrWhiteSpace(input) && (!int.TryParse(input, System.Globalization.CultureInfo.InvariantCulture, out start) || start < 1))
                    {
                        host.Report(SchematicStrings.Said("RENUMBERPAGES", SchematicStrings.MsgBadStartNumber), MessageSeverity.Warning);
                        return;
                    }

                    SchematicPages.For(host).List.RenumberPages(start);
                }) with { Aliases = ["RNP"] },
            WithProjectAsking("GOTOPAGE",
                _ => SchematicStrings.PromptGoToPage,
                (host, input) =>
                {
                    if (!SchematicPages.For(host).Navigation.GoToPage(input))
                    {
                        host.Report(SchematicStrings.Said("GOTOPAGE", SchematicStrings.MsgPageNotFound, input), MessageSeverity.Warning);
                    }
                }) with { Aliases = ["GP", "G"], ValuesFrom = PageValues },
            WithProject("NEWCOVER", pages => pages.List.CreateCoverPage()) with { Aliases = ["COVERPAGE"] },
            WithProject("NEWCONTENTS", pages => pages.List.CreateGeneratedPage(SheetKind.Contents, "NEWCONTENTS")) with { Aliases = ["CONTENTSPAGE"] },
            WithProject("NEWDEVICELIST", pages => pages.List.CreateGeneratedPage(SheetKind.DeviceList, "NEWDEVICELIST")) with { Aliases = ["DEVICELISTPAGE"] },
            WithProject("LOCATIONS", pages => BackgroundTask.Run(pages.Dialogs.ShowLocationsDialogAsync())) with { Aliases = ["LOC", "LOCATIONSMANAGER"] },
            WithProject("COLORTABLE", pages => BackgroundTask.Run(pages.Dialogs.ShowWireColoursDialogAsync())) with { Aliases = ["COLOURTABLE", "COLORTBL", "COLORS"] },
            WithProject("NAVIGATEBACK", pages => pages.Navigation.NavigateBack()) with { Aliases = ["BACK"] },
            WithProject("NAVIGATEFORWARD", pages => pages.Navigation.NavigateForward()) with { Aliases = ["FORWARD"] },
            WithProject("SHOWLOCATIONS", pages => BackgroundTask.Run(pages.Navigation.ShowAllLocationsAsync())) with { Aliases = ["ALLLOCATIONS"] },
            WithProject("SHOWINDESIGN", pages => pages.Navigation.ShowInDesign()) with { Aliases = ["DESIGNTAB"] },
            WithProject("DEVICEPROPERTIES", pages => BackgroundTask.Run(pages.Dialogs.ShowDevicePropertiesAsync())) with { Aliases = ["DEVPROP", "DEVICEPROP"] },
            WithProject("WIREPROPERTIES", pages => BackgroundTask.Run(pages.Dialogs.ShowWirePropertiesAsync())) with { Aliases = ["WIREPROP"] },
            WithProject("OPENPINS", pages => pages.Checks.FilterOpenPins()) with { Aliases = ["CHECKOPENPINS"] },
            WithProject("DRCRULES", pages => pages.Checks.ShowRules()) with { Aliases = ["RULES"] },
            WithProject("UNPLACED", pages => pages.Checks.FilterUnplaced()) with { Aliases = ["CHECKUNPLACED"] },
            Immediate("LIBRELOAD", ["RELOADLIB"], host => BackgroundTask.Run(ReloadLibrariesAsync(host))) with { IsGlobal = true },
            WithProject("GENERICPARTS", pages => pages.Checks.SelectGenericParts()) with { Aliases = ["NOREALPART"] },
            WithProject("DANGLINGOFFSHEET", pages => pages.Checks.FindDanglingOffSheet()) with { Aliases = ["DANGLING"] },
            WithProject("DUPLICATEDEVICE", pages => pages.Devices.DuplicateDevice()) with { Aliases = ["DUPDEVICE"] },
            WithProject("GOTORELATED", pages => pages.Navigation.GoToRelated()) with { Aliases = ["RELATED"] },
            WithProject("GOTOOTHEREND", pages => pages.Navigation.GoToOtherEnd()) with { Aliases = ["OTHEREND"] },

            // S7 DP-G1: the ribbon items that ran nothing.
            OnPage("SELECTALL", [], (host, p) =>
            {
                if (!p.SelectAll())
                {
                    host.Report(SchematicStrings.SelectAllNothing, MessageSeverity.Warning);
                }
            }),
            Immediate("SELFILTER", [], AskSelectionFilter),
            WithProject("RETAG", pages => BackgroundTask.Run(pages.Numbering.RetagAsync())) with { Aliases = ["RENUMBERTAGS"] },
            WithProject("FINDREPLACE", pages => BackgroundTask.Run(ShowReplaceAsync(pages.Host, null))) with { Aliases = ["FR"] },
            OnPage("MATCHPROP", ["MA"], (host, p) =>
            {
                if (p.UseMatchProperties())
                {
                    host.Report(SchematicStrings.MatchPick);
                }
                else
                {
                    host.Report(SchematicStrings.MatchSelectFirst, MessageSeverity.Warning);
                }
            }),
            WithProjectAsking("SHIELD", WireNetEdits.ShieldPrompt, WireNetEdits.SetShieldGroup, emptyIsAnswer: true) with { ValuesFrom = ShieldValues },
            OnPage("LOCKPOSITION", [], (host, p) => LockSelection(host, p, locked: !p.SelectionIsLocked, "LOCKPOSITION")),
            Immediate("XREFS", [], host =>
            {
                var pages = SchematicPages.For(host);
                pages.ShowCrossReferences = !pages.ShowCrossReferences;
                host.Report(pages.ShowCrossReferences ? SchematicStrings.XrefsShown : SchematicStrings.XrefsHidden);
            }),
            OnPage("EDITTEXT", [], EditText),
            OnPage("ADDBEND", [], (host, p) => Bend(host, p, remove: false)),
            OnPage("TURNTEXT", [], (host, p) => TextAt(host, p, hide: false)),
            OnPage("TEXTSTYLE", [], (host, p) => BackgroundTask.Run(TextStyleAsync(host, p))),
            OnPage("HIDETEXT", [], (host, p) => TextAt(host, p, hide: true)),
            OnPage("REMOVEBEND", [], (host, p) => Bend(host, p, remove: true)),
            OnPage("TEXTBOLD", [], (host, p) => TextStyle(host, p, frame: false, "TEXTBOLD")),
            OnPage("TEXTFRAME", [], (host, p) => TextStyle(host, p, frame: true, "TEXTFRAME")),
        ];
        return all;
    }

    /// <summary>DP-G3 *Find and replace* (FINDREPLACE, Ctrl+H, or REPLACE with nothing typed).</summary>
    public static async Task ShowReplaceAsync(IUiHost host, string? find)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (host.Store is null)
        {
            return;
        }

        var viewModel = new ReplaceViewModel(host, SchematicPages.For(host).Active?.SheetId, find);
        await host.ShowDialogAsync(new ReplaceDialog { DataContext = viewModel }).ConfigureAwait(true);
    }

    private static async Task ShowPasteMultipleAsync(IUiHost host, SheetEditorViewModel page)
    {
        if (SchematicPages.For(host).Clipboard is not { } clipboard)
        {
            host.Report(SchematicStrings.Format(SchematicStrings.CopyFirst, "PASTEMULTIPLE"), MessageSeverity.Warning);
            return;
        }

        await host.ShowDialogAsync(new PasteMultipleDialog { DataContext = new PasteMultipleViewModel(page, clipboard) }).ConfigureAwait(true);
    }

    private static void FindInProject(IUiHost host, string query)
    {
        // DP-G3: every match in the Find results tab, where a click shows it; the first lines also go to the Output.
        var hits = ProjectSearch.Hits(host.Store!.Current, query);
        SchematicPages.For(host).FindResults.Show(query, hits);
        host.ShowNavigationTab(FindResultsViewModel.PanelId);
        var lines = hits.Select(h => h.Text).ToList();
        host.Report(SchematicStrings.Said("FIND", SchematicStrings.MsgFindCount, lines.Count, query));
        foreach (var line in lines.Take(ProjectSearch.MaxLines))
        {
            host.Report(line);
        }

        if (lines.Count > ProjectSearch.MaxLines)
        {
            host.Report(SchematicStrings.Format(SchematicStrings.MsgAndMore, lines.Count - ProjectSearch.MaxLines));
        }
    }

    private static void ReplaceInProject(IUiHost host, string find, string replacement)
    {
        if (ProjectSearch.Replace(host.Store!.Current, find, replacement) is not { } replaced)
        {
            host.Report(SchematicStrings.Said("REPLACE", SchematicStrings.MsgReplaceNone, find), MessageSeverity.Warning);
            return;
        }

        if (host.Store.Execute(replaced.Command) is { Succeeded: false } result)
        {
            host.Report(SchematicStrings.Said("REPLACE", string.Join("; ", result.Errors.Select(e => e.Message))), MessageSeverity.Error);
            return;
        }

        host.Report(SchematicStrings.Format(SchematicStrings.ReplaceDone, replaced.Count));
    }

    private static void SelectLike(IUiHost host, string command, bool selected)
    {
        if (!selected)
        {
            host.Report(SchematicStrings.Said(command, SchematicStrings.MsgSelectASymbol), MessageSeverity.Warning);
        }
    }

    private static void LockSelection(IUiHost host, SheetEditorViewModel page, bool locked, string command)
    {
        if (!page.LockSelection(locked))
        {
            host.Report(SchematicStrings.Format(SchematicStrings.SelectSymbolsFirst, command), MessageSeverity.Warning);
        }
    }

    /// <summary>TURNTEXT / HIDETEXT (CR-19): the symbol text the context menu was opened on.</summary>
    private static void TextAt(IUiHost host, SheetEditorViewModel page, bool hide)
    {
        if (page.ContextPoint is not { } at || !(hide ? page.HideTextAt(at) : page.TurnTextAt(at)))
        {
            host.Report(SchematicStrings.TextAtNothing, MessageSeverity.Warning);
        }

        page.ContextPoint = null;
    }

    /// <summary>TEXTSTYLE (CR-21, CR-22): Text properties - the dialog for the symbol text the context menu was opened on, or the
    /// one double-clicked.</summary>
    private static async Task TextStyleAsync(IUiHost host, SheetEditorViewModel page)
    {
        try
        {
            if (page.ContextPoint is not { } at || page.TextPropertiesAt(at) is not { } input)
            {
                host.Report(SchematicStrings.TextAtNothing, MessageSeverity.Warning);
                page.ContextPoint = null;
                return;
            }

            page.ContextPoint = null;
            var dialog = new TextStyleViewModel(input);
            await host.ShowDialogAsync(new TextStyleDialog { DataContext = dialog }).ConfigureAwait(true);
            if (dialog.Result is { } chosen)
            {
                page.ApplyTextProperties(at, chosen.Edit, chosen.Scope, chosen.Offset); // nothing to do is no error
            }
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or StackOverflowException))
        {
            host.Report(SchematicStrings.Said("TEXTSTYLE", ex.Message), MessageSeverity.Error);
        }
    }

    /// <summary>ADDBEND / REMOVEBEND (WR-13): at once where the context menu was opened on a wire, else the next click picks.</summary>
    private static void Bend(IUiHost host, SheetEditorViewModel page, bool remove)
    {
        if (page.ContextPoint is { } at && (remove ? page.HasWireCornerAt(at) : page.HasWireAt(at)))
        {
            page.ContextPoint = null;
            if (!(remove ? page.RemoveBendAt(at) : page.AddBendAt(at)))
            {
                host.Report(remove ? SchematicStrings.RemoveBendNothing : SchematicStrings.AddBendNothing, MessageSeverity.Warning);
            }

            return;
        }

        page.UseBendTool(remove);
        host.Report(remove ? SchematicStrings.RemoveBendPick : SchematicStrings.AddBendPick);
    }

    private static void TextStyle(IUiHost host, SheetEditorViewModel page, bool frame, string command)
    {
        if (!page.ToggleTextStyle(frame))
        {
            host.Report(SchematicStrings.Format(SchematicStrings.SelectTextsFirst, command), MessageSeverity.Warning);
        }
    }

    /// <summary>SELFILTER (SR-HOME-08): one letter turns one kind on or off, A turns all on; the ribbon's drop-down does the same.</summary>
    private static void AskSelectionFilter(IUiHost host)
    {
        var pages = SchematicPages.For(host);
        host.Ask("SELFILTER", SchematicStrings.Format(SchematicStrings.SelFilterPrompt, SelectionFilterText(pages.SelectionFilter)), "SWLTGA", answer =>
        {
            pages.SelectionFilter = answer.Trim().ToUpperInvariant() switch
            {
                "S" => pages.SelectionFilter ^ SelectionFilterKinds.Symbols,
                "W" => pages.SelectionFilter ^ SelectionFilterKinds.Wires,
                "L" => pages.SelectionFilter ^ SelectionFilterKinds.Labels,
                "T" => pages.SelectionFilter ^ SelectionFilterKinds.Texts,
                "G" => pages.SelectionFilter ^ SelectionFilterKinds.Graphics,
                "A" => SelectionFilterKinds.All,
                _ => pages.SelectionFilter,
            };
            return null;
        });
    }

    /// <summary>What the selection filter lets through, as the ribbon box and SELFILTER say it ("All", "3 of 5").</summary>
    public static string SelectionFilterText(SelectionFilterKinds filter)
    {
        var on = System.Numerics.BitOperations.PopCount((uint)(filter & SelectionFilterKinds.All));
        return on switch
        {
            5 => SchematicStrings.FilterAll,
            0 => SchematicStrings.FilterNone,
            _ => SchematicStrings.Format(SchematicStrings.FilterSome, on),
        };
    }

    /// <summary>EDITTEXT (SR-TXT-01, TX-01; F2, a double click): the one selected text's words or label's signal name.</summary>
    private static void EditText(IUiHost host, SheetEditorViewModel page)
    {
        if (page.SelectedTextNotes is [var text] && page.SelectedLabels.Count == 0)
        {
            host.Ask("EDITTEXT", SchematicStrings.EditTextPrompt, answer =>
            {
                if (!string.IsNullOrEmpty(answer) && answer != text.Text)
                {
                    page.Execute(new UpdateText(page.SheetId, text with { Text = answer }));
                }

                return null;
            });
        }
        else if (page.SelectedSignalLabels is [var label] && page.SelectedTexts.Count == 0)
        {
            host.Ask("EDITTEXT", SchematicStrings.EditSignalPrompt, SignalValues(host.Store!.Current, host.Store.Context.Parts), answer =>
            {
                if (!string.IsNullOrWhiteSpace(answer) && answer.Trim() != label.SignalName)
                {
                    page.RenameLabel(label, answer); // CR-32: the wire and its other labels with it
                }

                return null;
            });
        }
        else if (!page.OpenInPlaceEdit()) // DP-03: a symbol's tag and description, a wire's number
        {
            host.Report(SchematicStrings.EditTextNothing, MessageSeverity.Warning);
        }
    }

    /// <summary>COPY / CUT (SE-10): the selection goes to the clipboard; CUT then deletes it (as DELETE does).</summary>
    private static void Copy(IUiHost host, SheetEditorViewModel page, bool cut)
    {
        var name = cut ? "CUT" : "COPY";
        if (page.CopySelection() is not { } clipboard)
        {
            host.Report(SchematicStrings.Said(name, SchematicStrings.MsgSelectItems), MessageSeverity.Warning);
            return;
        }

        SchematicPages.For(host).Clipboard = clipboard;
        if (cut)
        {
            // Only what went to the clipboard is cut: a selected wire it did not take stays where it is.
            page.State.ReplaceSelection(clipboard.Held);
            page.DeleteSelection(withDevices: false);
        }
    }

    /// <summary>PASTEMULTIPLE (SE-11): N copies of the clipboard, the k-th at k times the offset from where it was copied.</summary>
    private static void PasteMultiple(IUiHost host, SheetEditorViewModel page, string answer)
    {
        var parts = answer.Split([' ', ',', ';'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 3 || !int.TryParse(parts[0], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var count) || count is < 1 or > 500
            || !double.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var dx)
            || !double.TryParse(parts[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var dy))
        {
            host.Report(SchematicStrings.Said("PASTEMULTIPLE", SchematicStrings.MsgPasteMultipleBad, answer), MessageSeverity.Warning);
            return;
        }

        if (SchematicPages.For(host).Clipboard is not { } clipboard)
        {
            host.Report(SchematicStrings.Format(SchematicStrings.CopyFirst, "PASTEMULTIPLE"), MessageSeverity.Warning);
            return;
        }

        page.PasteNow(clipboard, [.. Enumerable.Range(1, count).Select(k => new Point2(k * dx, k * dy))]);
    }

    /// <summary>The view commands (docs/ui CV-01, CV-02). They run beside a waiting command: looking closer never ends a wire.</summary>
    private static void Zoom(IUiHost host, SheetEditorViewModel page, string option)
    {
        switch (char.ToUpperInvariant(option[0]))
        {
            case 'P':
                page.ZoomToPage();
                break;
            case 'E':
                page.ZoomToContent();
                break;
            case 'S':
                if (!page.ZoomToSelection())
                {
                    host.Report(SchematicStrings.ZoomNothingSelected, MessageSeverity.Warning);
                }

                break;
            case 'W':
                page.UseZoomWindow();
                break;
            case '1':
                page.ZoomToFullSize();
                break;
            case 'I':
                page.ZoomStep(closer: true);
                break;
            case 'O':
                page.ZoomStep(closer: false);
                break;
            default:
                host.Report(SchematicStrings.Said("ZOOM", SchematicStrings.MsgUnknownOption, option), MessageSeverity.Warning);
                break;
        }
    }

    // The active page, or null after saying why the command cannot run.
    private static SheetEditorViewModel? Page(IUiHost host, string name)
    {
        if (SchematicPages.For(host).Active is { } page)
        {
            return page;
        }

        host.Report(SchematicStrings.Format(SchematicStrings.OpenPageFirst, name), MessageSeverity.Warning);
        return null;
    }

    private static void PlaceDevice(IUiHost host, SheetEditorViewModel page, string input)
    {
        // "K1" or "K1 coil": the device tag, then optionally one of its part's symbol ids.
        var parts = input.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var device = host.Store?.Current.Devices.Values.FirstOrDefault(d => string.Equals(d.Tag.Trim(), parts[0], StringComparison.OrdinalIgnoreCase));
        if (device is null)
        {
            host.Report(SchematicStrings.Said("PLACEDEVICE", SchematicStrings.MsgNoDeviceTag, parts[0]), MessageSeverity.Warning);
            return;
        }

        if (SchematicPages.For(host).Placing.PlaceOn(page, device.Id, parts.Length > 1 ? parts[1] : null))
        {
            host.Report(SchematicStrings.Said("PLACEDEVICE", SchematicStrings.MsgClickToPlace, device.Tag));
        }
    }

    private static void OffSheet(IUiHost host, SheetEditorViewModel page, string input)
    {
        // "TAG.PORT.PIN", split from the right so a tag may itself contain dots.
        var pinDot = input.LastIndexOf('.');
        var portDot = pinDot > 0 ? input.LastIndexOf('.', pinDot - 1) : -1;
        var document = host.Store?.Current;
        if (portDot <= 0 || document is null)
        {
            host.Report(SchematicStrings.Said("OFFSHEET", SchematicStrings.MsgExpectedTagPortPin, input), MessageSeverity.Warning);
            return;
        }

        var tag = input[..portDot];
        var device = document.Devices.Values.FirstOrDefault(d => string.Equals(d.Tag.Trim(), tag, StringComparison.OrdinalIgnoreCase));
        if (device is null)
        {
            host.Report(SchematicStrings.Said("OFFSHEET", SchematicStrings.MsgNoDeviceTag, tag), MessageSeverity.Warning);
            return;
        }

        page.FinishWireOffSheet(new PinRef(device.Id, input[(portDot + 1)..pinDot], input[(pinDot + 1)..]));
    }

    // OFFSHEET (docs/07-ui-ux.md section 6): starts the 4-click off-sheet wire tool when idle,
    // or finishes the pending wire when a wire is already in progress.
    private static PageCommand OffSheetCommand() => new("OFFSHEET", ["O"], host =>
    {
        SheetEditorViewModel? page = null;
        var p = Page(host, "OFFSHEET");
        if (p is not null && p.RoutingStartPin is not null)
        {
            return new StepSession(
                () => (page = Page(host, "OFFSHEET")) is null ? null : SchematicStrings.PromptOffSheetOtherEnd,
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
                        BackgroundTask.Run(PickPinAsync(host, "OFFSHEET", pages, page!));
                    }
                    else
                    {
                        OffSheet(host, page!, text);
                    }

                    return null;
                });
        }

        return new StepSession(
            () =>
            {
                page = Page(host, "OFFSHEET");
                if (page is null)
                {
                    return null;
                }

                page.UseOffSheetWire();
                host.Report(SchematicStrings.Said("OFFSHEET", SchematicStrings.MsgOffSheetStart), MessageSeverity.Info);
                return null;
            },
            _ => null);
    });

    /// <summary>OFFSHEET + L / PICKPIN run on after their command step returned (the dialog is awaited), so the command
    /// line's fault barrier no longer covers it: a failure is reported here, under <paramref name="name"/>, instead of
    /// vanishing in a discarded task.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031", Justification = "Fault barrier around a step that outlives its command.")]
    private static async Task PickDeviceAsync(IUiHost host, SchematicPages pages, SheetEditorViewModel target)
    {
        try
        {
            await pages.Dialogs.PickDeviceAsync(target).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or StackOverflowException))
        {
            host.Report(SchematicStrings.Said("PLACEDEVICE", ex.Message), MessageSeverity.Error);
        }
    }

    private static async Task PickPinAsync(IUiHost host, string name, SchematicPages pages, SheetEditorViewModel target)
    {
        try
        {
            await pages.Dialogs.PickPinAsync(target).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or StackOverflowException))
        {
            host.Report(SchematicStrings.Said(name, ex.Message), MessageSeverity.Error);
        }
    }

    // RESETROUTING (WR-12): the selected wires; with none selected, the whole page after asking.
    private static PageCommand ResetRoutingCommand() => new("RESETROUTING", ["RR"], host =>
    {
        SheetEditorViewModel? page = null;
        return new StepSession(
            () =>
            {
                page = Page(host, "RESETROUTING");
                if (page is null)
                {
                    return null;
                }

                if (page.SelectedWires.Count == 0)
                {
                    return SchematicStrings.ResetRoutingWholePage;
                }

                if (!page.ResetRouting(wholePage: false))
                {
                    host.Report(SchematicStrings.ResetRoutingNothing, MessageSeverity.Info);
                }

                return null;
            },
            input =>
            {
                if ((input.Trim().StartsWith('Y') || input.Trim().StartsWith('y')) && !page!.ResetRouting(wholePage: true))
                {
                    host.Report(SchematicStrings.ResetRoutingNothing, MessageSeverity.Info);
                }

                return null;
            });
    });

    // GROUND / GND (SR-INS-07, CR-29, CR-30): a ground symbol in hand at once - of the ground point used last (the first
    // click then asks which one it is on) or the one typed (GROUND G2, offered in a list); PlacingActions.PlaceGround.
    private static PageCommand GroundCommand()
    {
        var command = new PageCommand("GROUND", ["GND"], host => new ArgumentSession(arguments =>
        {
            if (host.Store is null)
            {
                host.Report(SchematicStrings.Said("GROUND", SchematicStrings.MsgNeedProject), MessageSeverity.Warning);
                return;
            }

            SchematicPages.For(host).Placing.PlaceGround(arguments.Trim());
        }));
        return command with { ValuesFrom = GroundValues };
    }

    // RENAMETAG (SR-DEV-02): the one selected device's new tag; its connector tags follow (RenameDeviceTag).
    private static PageCommand RenameTagCommand() => new("RENAMETAG", [], host =>
    {
        Device? device = null;
        return new StepSession(
            () =>
            {
                if (host.Store?.Current is not { } document)
                {
                    host.Report(SchematicStrings.Said("RENAMETAG", SchematicStrings.MsgNeedProject), MessageSeverity.Warning);
                    return null;
                }

                if (host.Selection.Devices.Count != 1
                    || !document.Devices.TryGetValue(host.Selection.Devices.First(), out device))
                {
                    host.Report(SchematicStrings.Said("RENAMETAG", SchematicStrings.MsgSelectOneDevice), MessageSeverity.Warning);
                    return null;
                }

                return SchematicStrings.Format(SchematicStrings.NewTagPrompt, device.Tag);
            },
            input =>
            {
                var tag = input.Trim();
                if (tag.Length == 0 || tag == device!.Tag)
                {
                    host.Report(SchematicStrings.Said("RENAMETAG", SchematicStrings.MsgCancelled));
                }
                else
                {
                    Run(host, "RENAMETAG", new RenameDeviceTag(device.Id, tag));
                }

                return null;
            });
    });

    // MD-03: JOIN / JN - the selected symbol joins a free matching piece of the device whose tag is typed.
    private static PageCommand JoinCommand() => new("JOIN", ["JN"], host =>
    {
        SheetEditorViewModel? page = null;
        SymbolInstanceId symbol = default;
        return new StepSession(
            () =>
            {
                if ((page = Page(host, "JOIN")) is null)
                {
                    return null;
                }

                if (page.SelectedSymbols is not [var only])
                {
                    host.Report(SchematicStrings.JoinSelectSymbol, MessageSeverity.Warning);
                    return null;
                }

                symbol = only;
                return SchematicStrings.JoinPrompt;
            },
            input =>
            {
                var tag = input.Trim();
                if (tag.Length == 0)
                {
                    return null;
                }

                if (host.Store?.Current.Devices.Values.FirstOrDefault(d => string.Equals(d.Tag, tag, StringComparison.OrdinalIgnoreCase)) is not { } target)
                {
                    host.Report(SchematicStrings.Format(SchematicStrings.JoinNoDevice, tag), MessageSeverity.Warning);
                    return null;
                }

                SchematicPages.For(host).Devices.JoinSymbol(page!.SheetId, symbol, target.Id);
                return null;
            });
    });

    // WIRENUMBER (SR-WIRE-06's "Type…"): the number of the next new wire, or A for the next free one again.
    private static void SetNextNumber(IUiHost host, string input)
    {
        var defaults = SchematicPages.For(host).WireDefaults;
        if (input is "A" or "a" || string.Equals(input, "auto", StringComparison.OrdinalIgnoreCase))
        {
            defaults.NextNumber = null;
        }
        else if (host.Store?.Current.Wires.Values.Any(w => string.Equals(w.Number, input, StringComparison.Ordinal)) == true)
        {
            host.Report(SchematicStrings.Said("WIRENUMBER", SchematicStrings.MsgWireExists, input), MessageSeverity.Warning);
        }
        else
        {
            defaults.NextNumber = input;
        }
    }

    /// <summary>Runs <paramref name="command"/> as one undo step on the open project; a rejection is reported, never thrown.</summary>
    private static void Run(IUiHost host, string name, IDocumentCommand command)
    {
        if (host.Store?.Execute(command) is { Succeeded: false } result)
        {
            host.Report(SchematicStrings.Said(name, string.Join("; ", result.Errors.Select(e => e.Message))), MessageSeverity.Error);
        }
    }

    /// <summary>One schematic command; every run gets a fresh session.</summary>
    private sealed record PageCommand(string Name, IReadOnlyList<string> Aliases, Func<IUiHost, ICommandSession> Start) : ICommandContribution
    {
        /// <summary>A command every workspace can type (ZOOM).</summary>
        public bool IsGlobal { get; init; }

        /// <summary>Runs beside a waiting command (NEXTPAGE / PREVPAGE from the ribbon).</summary>
        public bool IsTransparent { get; init; }

        public string? Hotkey { get; init; }

        public string? Scope => IsGlobal ? null : SchematicModule.WorkspaceId;

        public ICommandSession CreateSession(IUiHost host) => Start(host);

        /// <summary>CR-30: the values its argument or question takes, from the open project.</summary>
        public Func<ProjectDocument, IPartCatalog, IReadOnlyList<CommandValue>>? ValuesFrom { get; init; }

        public IReadOnlyList<CommandValue> Values(IUiHost host) =>
            ValuesFrom is { } values && host.Store is { } store ? values(store.Current, store.Context.Parts) : [];
    }

    // CR-30: what the project already has, offered instead of typing it.
    private static IReadOnlyList<CommandValue> ProjectFrames(ProjectDocument document, IPartCatalog parts) =>
        [.. document.PlotFrames.Values.OrderBy(f => f.Id, StringComparer.Ordinal).Select(f => new CommandValue(f.Id, f.NameFor(null)))];

    private static IReadOnlyList<CommandValue> DeviceTags(ProjectDocument document, IPartCatalog parts)
    {
        var placed = document.Sheets.Values.SelectMany(s => s.Symbols.Values).Select(s => s.DeviceId).ToHashSet();
        return [.. document.Devices.Values
            .OrderBy(d => placed.Contains(d.Id))
            .ThenBy(d => d.Tag, StringComparer.OrdinalIgnoreCase)
            .Select(d => new CommandValue(d.Tag, string.IsNullOrWhiteSpace(d.Description) ? null : d.Description))];
    }

    private static IReadOnlyList<CommandValue> SignalValues(ProjectDocument document, IPartCatalog parts) =>
        [.. Properties.SchematicPropertyBuilder.SignalNames(document).Select(n => new CommandValue(n))];

    private static IReadOnlyList<CommandValue> ColourValues(ProjectDocument document, IPartCatalog parts) =>
        [.. Properties.SchematicPropertyBuilder.ColourSwatches(document).Select(c => new CommandValue(c.Value, c.Label))];

    private static IReadOnlyList<CommandValue> ShieldValues(ProjectDocument document, IPartCatalog parts) =>
        [.. document.Wires.Values.Select(w => w.ShieldGroup).OfType<string>().Where(g => g.Length > 0).Distinct(StringComparer.Ordinal)
            .Order(StringComparer.OrdinalIgnoreCase).Select(g => new CommandValue(g))];

    private static IReadOnlyList<CommandValue> PageValues(ProjectDocument document, IPartCatalog parts) =>
        [.. document.Sheets.Values.OrderBy(s => s.Number)
            .Select(s => new CommandValue(s.Number.ToString(System.Globalization.CultureInfo.InvariantCulture), string.IsNullOrWhiteSpace(s.Title) ? null : s.Title))];

    private static IReadOnlyList<CommandValue> GroundValues(ProjectDocument document, IPartCatalog parts) =>
        [.. PlacingActions.GroundValues(document, parts)];

    /// <summary>Runs once with the text typed after the command's name (empty when none) and ends.</summary>
    private sealed class ArgumentSession(Action<string> run) : ICommandSession
    {
        public string? Start(string arguments)
        {
            ArgumentNullException.ThrowIfNull(arguments);
            run(arguments);
            return null;
        }

        public string? HandleInput(string input) => null;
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

    /// <summary>LIBRELOAD (SR-LIB-06, LB-02): reads every library source again and says what is loaded. The command
    /// discards this task, so a failure is said here.</summary>
    private static async Task ReloadLibrariesAsync(IUiHost host)
    {
        try
        {
            await host.Library.ReloadAsync().ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            host.Report(SchematicStrings.Format(SchematicStrings.LibraryReloadFailed, ex.Message), MessageSeverity.Error);
            return;
        }

        var sources = host.Library.Sources.Where(s => s.Enabled && !s.Missing).ToList();
        var problems = host.Library.Problems.Count;
        host.Report(
            SchematicStrings.Format(SchematicStrings.LibraryReloaded, sources.Count, sources.Sum(s => s.PartCount), sources.Sum(s => s.SymbolCount), problems),
            problems > 0 ? MessageSeverity.Warning : MessageSeverity.Success);
    }
}
