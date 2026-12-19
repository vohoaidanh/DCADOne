// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Immutable;
using Avalonia.Headless.XUnit;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Pages;
using Dcad.Modules.Schematic.Ribbon;
using Dcad.Sdk.Ui;

namespace Dcad.App.Tests;

/// <summary>U2.5 slice f1: the ribbon items of step U2.5 that ran no command yet - Ground point (GROUND / GND), Pick
/// target pin (PICKPIN), Rename tag (RENAMETAG) - run the existing M5 behaviour (Pins shown, CR-28, went with ADR 0023 §3).</summary>
public sealed class SchematicRibbonCommandsTests
{
    private sealed record Setup(MainWindowViewModel Shell, DocumentStore Store, SheetId Sheet, DeviceId E1, SymbolInstanceId E1Symbol);

    /// <summary>Lamp E1 drawn on the one open page.</summary>
    private static Setup NewSetup(bool withGround = true)
    {
        var (e1, sheet, symbol) = (DeviceId.New(), SheetId.New(), SymbolInstanceId.New());
        var store = new DocumentStore(ProjectDocument.Create("Test", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        var commands = new List<IDocumentCommand>
        {
            new AddDevice(new Device { Id = e1, Tag = "E1", Parts = DeviceParts.Only(TestParts.Lamp.Id) }),
            new AddSheet(new Sheet { Id = sheet, Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId }),
            new PlaceSymbol(sheet, new SymbolInstance { Id = symbol, DeviceId = e1, Position = new Point2(100, 150) }),
        };
        if (withGround)
        {
            commands.Add(new AddDevice(ConnectionDevices.New(DeviceId.New(), "GP2", FunctionTypes.GroundPoint, 1)));
            commands.Add(new AddDevice(ConnectionDevices.New(DeviceId.New(), "GP1", FunctionTypes.GroundPoint, 1)));
        }

        foreach (var command in commands)
        {
            Assert.True(store.Execute(command).Succeeded, command.Description);
        }

        var shell = new MainWindowViewModel(new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")));
        shell.Session.Store = store;
        return new Setup(shell, store, sheet, e1, symbol);
    }

    private static void Type(MainWindowViewModel shell, string line)
    {
        shell.CommandLine.InputText = line;
        shell.CommandLine.SubmitCommand.Execute(null);
    }

    [AvaloniaFact]
    public void TheRibbonItemsOfU25_AllDoSomething()
    {
        var s = NewSetup();
        var ids = new SchematicRibbon().Tabs.SelectMany(t => t.Groups).SelectMany(g => g.Items)
            .Where(i => i.AvailableIn == "U2.5").Select(i => i.Id).Distinct().ToList();
        Assert.NotEmpty(ids);

        var unbound = ids.Where(id => s.Shell.Ribbon.FindItem(id) is not { IsAvailable: true }).ToList();

        Assert.Empty(unbound); // the wire-default combos too (slice f2)
    }

    [AvaloniaFact]
    public void CR29_Gnd_PutsTheGroundPointInHandAtOnce_WithNoQuestion()
    {
        var s = NewSetup();

        s.Shell.CommandLine.Invoke("GND");
        Assert.Null(s.Shell.CommandLine.ActivePrompt); // no question: the symbol is in hand
        s.Shell.ActiveSheet!.PointerDown(new Point2(60, 60));

        var placed = Assert.Single(s.Store.Current.Sheets[s.Sheet].Symbols.Values, x => x.DeviceId != s.E1);
        Assert.Equal("GP1", s.Store.Current.Devices[placed.DeviceId].Tag);

        // CR-30: placed - then which ground point it is on, the project's listed with a new one; Enter keeps GP1.
        Assert.NotNull(s.Shell.CommandLine.ActivePrompt);
        Assert.Equal(["GP1", "GP2", "GP3"], s.Shell.CommandLine.ActiveValues.Select(v => v.Value)); // GP3 = a new one
        s.Shell.CommandLine.Answer(string.Empty);
        Assert.Equal("GP1", s.Store.Current.Devices[Assert.Single(s.Store.Current.Sheets[s.Sheet].Symbols.Values, x => x.DeviceId != s.E1).DeviceId].Tag);
    }

    [AvaloniaFact]
    public void CR30_TheCommandInput_OffersTheValuesACommandTakes()
    {
        var s = NewSetup();
        var input = s.Shell.CommandInput!;

        input.Open("GROUND G");
        Assert.Equal(["GROUND GP1", "GROUND GP2"], input.Suggestions.Select(x => x.Insert));

        input.Text = "GROUND P2";
        input.Submit(); // the one value the text matches runs
        s.Shell.ActiveSheet!.PointerDown(new Point2(60, 60));
        Assert.Contains(s.Store.Current.Sheets[s.Sheet].Symbols.Values, x => s.Store.Current.Devices[x.DeviceId].Tag == "GP2");

        s.Shell.CommandLine.Invoke("GOTOPAGE");
        input.Open(string.Empty);
        Assert.Equal("1", Assert.Single(input.Suggestions).Insert);
        Assert.Null(input.SelectedSuggestion); // nothing typed: Enter keeps the question's default
    }

    [AvaloniaFact]
    public void CR30_AQuestionAskedForACommand_OffersOnlyItsOwnValues_AndAnOpenBoxFollowsIt()
    {
        var s = NewSetup();
        s.Shell.CommandLine.Ask("GROUND", "Sure? [Y]es [N]o", _ => null);
        Assert.Empty(s.Shell.CommandLine.ActiveValues); // not the ground points GROUND itself takes

        var input = s.Shell.CommandInput;
        s.Shell.CommandLine.CancelCommand.Execute(null);
        input.Open("GO");
        s.Shell.CommandLine.Invoke("GOTOPAGE"); // a question starts while the box is open
        Assert.Equal("1", Assert.Single(input.Suggestions).Insert);
    }

    [Fact]
    public void CR30_TheQuestionDialog_ListsTheValues_AndNarrowsThemAsYouType()
    {
        var question = new CommandQuestionViewModel("SIGNALNAME", "Signal name:", null,
            [new Dcad.Sdk.Ui.CommandValue("+12V_BAT"), new Dcad.Sdk.Ui.CommandValue("CAN_H"), new Dcad.Sdk.Ui.CommandValue("CAN_L")]);
        Assert.True(question.HasValues);
        Assert.Equal(3, question.ShownValues.Count);

        question.Text = "can";
        Assert.Equal(["CAN_H", "CAN_L"], question.ShownValues.Select(v => v.Value));

        question.SelectedValue = question.ShownValues[1];
        Assert.Equal("CAN_L", question.Text);
        Assert.Equal(2, question.ShownValues.Count); // picking does not narrow the list
        question.AcceptCommand.Execute(null);
        Assert.Equal("CAN_L", question.Answer);
    }

    [AvaloniaFact]
    public void CR30_AGroundSymbolPlaced_MovesToTheGroundPointPicked_InOneUndoStep()
    {
        var s = NewSetup();
        var before = s.Store.Current;
        s.Shell.CommandLine.Invoke("GND");
        s.Shell.ActiveSheet!.PointerDown(new Point2(60, 60));

        s.Shell.CommandLine.Answer("GP9"); // a new ground point by its name

        var placed = Assert.Single(s.Store.Current.Sheets[s.Sheet].Symbols.Values, x => x.DeviceId != s.E1);
        Assert.Equal("GP9", s.Store.Current.Devices[placed.DeviceId].Tag);
        Assert.Equal(before.Devices.Count + 1, s.Store.Current.Devices.Count);
        s.Store.Undo();
        Assert.Equal(before, s.Store.Current);
    }

    [AvaloniaFact]
    public void CR30_AGroundAnswer_AfterAnotherStep_LeavesTheSymbolAsItIs()
    {
        var s = NewSetup();
        s.Shell.CommandLine.Invoke("GND");
        s.Shell.ActiveSheet!.PointerDown(new Point2(60, 60));
        var placed = Assert.Single(s.Store.Current.Sheets[s.Sheet].Symbols.Values, x => x.DeviceId != s.E1);
        Assert.True(s.Store.Execute(new UpdateDevice(s.Store.Current.Devices[s.E1] with { Description = "Lamp" })).Succeeded);
        var afterOther = s.Store.Current;

        s.Shell.CommandLine.Answer("GP2"); // the last step is no longer the placing: nothing undone, nothing doubled

        Assert.Equal(afterOther, s.Store.Current);
        Assert.Equal(placed, Assert.Single(s.Store.Current.Sheets[s.Sheet].Symbols.Values, x => x.DeviceId != s.E1));
    }

    [AvaloniaFact]
    public void CR29_Gnd_TakesATypedTag_AndMakesANewGroundPointOnlyWhenPlaced()
    {
        var s = NewSetup();
        s.Shell.CommandLine.Invoke("GROUND GP2");
        s.Shell.ActiveSheet!.PointerDown(new Point2(60, 60));
        Assert.Contains(s.Store.Current.Sheets[s.Sheet].Symbols.Values, x => s.Store.Current.Devices[x.DeviceId].Tag == "GP2");

        var none = NewSetup(withGround: false);
        var devices = none.Store.Current.Devices.Count;
        none.Shell.CommandLine.Invoke("GND");
        none.Shell.ActiveSheet!.Cancel(); // Esc
        Assert.Equal(devices, none.Store.Current.Devices.Count); // cancelled: no ground point left behind

        none.Shell.CommandLine.Invoke("GND");
        none.Shell.ActiveSheet!.PointerDown(new Point2(60, 60));
        var ground = Assert.Single(none.Store.Current.Devices.Values, d => d.Tag == "GP1");
        Assert.Equal(devices + 1, none.Store.Current.Devices.Count);

        // Placed again: another symbol of the same ground point, with a pin of its own.
        none.Shell.CommandLine.Invoke("GND");
        none.Shell.ActiveSheet!.PointerDown(new Point2(90, 60));
        none.Shell.CommandLine.Answer(string.Empty); // CR-30: on GP1
        Assert.Equal(devices + 1, none.Store.Current.Devices.Count);
        Assert.Equal(2, none.Store.Current.Sheets[none.Sheet].Symbols.Values.Count(x => x.DeviceId == ground.Id));
    }

    [AvaloniaFact]
    public void RenameTag_RenamesTheOneSelectedDevice_AsOneUndoStep()
    {
        var s = NewSetup();
        s.Shell.Host.Selection.SelectEntities(new SelectionTarget { Devices = ImmutableHashSet.Create(s.E1) });

        s.Shell.CommandLine.Invoke("RENAMETAG");
        Assert.Equal("New tag for E1:", s.Shell.CommandLine.ActivePrompt);
        Type(s.Shell, "E9");

        Assert.Equal("E9", s.Store.Current.Devices[s.E1].Tag);
        s.Store.Undo();
        Assert.Equal("E1", s.Store.Current.Devices[s.E1].Tag);
    }

    [AvaloniaFact]
    public void RenameTag_WithoutOneSelectedDevice_OrToATakenTag_ChangesNothing()
    {
        var s = NewSetup();
        s.Shell.CommandLine.Invoke("RENAMETAG");
        Assert.Contains("RENAMETAG: select one device first.", s.Shell.CommandLine.History);

        s.Shell.Host.Selection.SelectEntities(new SelectionTarget { Devices = ImmutableHashSet.Create(s.E1) });
        s.Shell.CommandLine.Invoke("RENAMETAG");
        Type(s.Shell, "GP1");

        Assert.Equal("E1", s.Store.Current.Devices[s.E1].Tag);
        Assert.Contains(s.Shell.CommandLine.History, l => l.StartsWith("RENAMETAG: ", StringComparison.Ordinal) && !l.Contains("select", StringComparison.Ordinal));
    }

    [AvaloniaFact]
    public void PickPin_WithoutAWireBeingDrawn_SaysSo()
    {
        var s = NewSetup();

        s.Shell.CommandLine.Invoke("PICKPIN");

        Assert.Contains("PICKPIN: start a wire on a pin first.", s.Shell.CommandLine.History);
    }

    private static WireId AddWire(Setup s, string number)
    {
        var wire = new Wire { Id = WireId.New(), Number = number, A = new PinRef(s.E1, "X1", "1"), B = new PinRef(s.E1, "X1", "2"), CsaMm2 = 0.5, Color = "BK" };
        Assert.True(s.Store.Execute(new Dcad.Core.Commands.Wires.AddWire(wire)).Succeeded);
        return wire.Id;
    }

    [AvaloniaFact]
    public void TheCsaCombo_SetsTheNewWireCsa_AndTheSelectedWires_AsOneUndoStep()
    {
        var s = NewSetup();
        var (w1, w2) = (AddWire(s, "1"), AddWire(s, "2"));
        var csa = s.Shell.Ribbon.FindItem("SR-WIRE-04")!;
        Assert.Equal("0.5 mm²", csa.Value);
        Assert.Contains(csa.Choices, c => c.Label == "1.5 mm²");
        s.Shell.Host.Selection.SelectEntities(new SelectionTarget { Wires = ImmutableHashSet.Create(w1, w2) });
        var changed = new List<string?>();
        csa.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        csa.Choices.Single(c => c.Label == "1.5 mm²").Run.Execute(null);

        Assert.Equal("1.5 mm²", csa.Value);
        Assert.Contains(nameof(RibbonItemViewModel.Value), changed);
        Assert.All([w1, w2], id => Assert.Equal(1.5, s.Store.Current.Wires[id].CsaMm2));
        s.Store.Undo();
        Assert.All([w1, w2], id => Assert.Equal(0.5, s.Store.Current.Wires[id].CsaMm2));
    }

    [AvaloniaFact]
    public void TheColourCombo_OffersTheProjectsColours_AndTypeAsksForAnyCodeOrPair()
    {
        var s = NewSetup();
        var w1 = AddWire(s, "1");
        var colour = s.Shell.Ribbon.FindItem("SR-WIRE-05")!;
        Assert.Equal("BK", colour.Value);
        Assert.Contains(colour.Choices, c => c.Label == "RD");
        Assert.Equal(Dcad.Modules.Schematic.SchematicStrings.RibbonTypeOption, colour.Choices[^1].Label);

        colour.Choices.Single(c => c.Label == "RD").Run.Execute(null);
        Assert.Equal("RD", colour.Value);
        Assert.Equal("BK", s.Store.Current.Wires[w1].Color); // nothing selected: only new wires

        s.Shell.Host.Selection.SelectEntities(new SelectionTarget { Wires = ImmutableHashSet.Create(w1) });
        colour.Choices[^1].Run.Execute(null);
        Assert.Equal("WIRECOLOR", s.Shell.CommandLine.ActiveCommandName);
        Type(s.Shell, "rd/wh");
        Assert.Equal("RD/WH", colour.Value);
        Assert.Equal("RD/WH", s.Store.Current.Wires[w1].Color);

        s.Shell.CommandLine.Invoke("WIRECOLOR");
        Type(s.Shell, "ZZ");
        Assert.Equal("RD/WH", colour.Value);
        Assert.Contains(s.Shell.CommandLine.History, l => l.StartsWith("WIRECOLOR: 'ZZ' is not a colour", StringComparison.Ordinal));
    }

    [AvaloniaFact]
    public void TheNumberCombo_ShowsAuto_UntilANumberIsTyped_WhichTheNextAddedWireTakes()
    {
        var s = NewSetup();
        AddWire(s, "7");
        var number = s.Shell.Ribbon.FindItem("SR-WIRE-06")!;
        Assert.Equal(Dcad.Modules.Schematic.SchematicStrings.WireNumberAuto, number.Value);

        s.Shell.CommandLine.Invoke("WIRENUMBER");
        Assert.Equal("Next wire number (A = auto) <8>:", s.Shell.CommandLine.ActivePrompt);
        Type(s.Shell, "7");
        Assert.Contains("WIRENUMBER: wire 7 already exists.", s.Shell.CommandLine.History);
        s.Shell.CommandLine.Invoke("WIRENUMBER");
        Type(s.Shell, "100");
        Assert.Equal("100", number.Value);

        var defaults = Dcad.Modules.Schematic.Pages.SchematicPages.For(s.Shell.Host).WireDefaults;
        var drawn = defaults.Create(s.Store.Current, s.Store.Context.Parts, new PinRef(s.E1, "X1", "1"), new PinRef(s.E1, "X1", "2"));
        Assert.Equal("100", drawn.Number);
        Assert.Equal("100", number.Value); // drawn, not yet added: still waiting
        Assert.True(s.Store.Execute(new Dcad.Core.Commands.Wires.AddWire(drawn)).Succeeded);

        Assert.Equal(Dcad.Modules.Schematic.SchematicStrings.WireNumberAuto, number.Value);
        Assert.Equal("101", defaults.NumberFor(s.Store.Current));

        s.Store.Undo(); // wire 100 gone again: the typed number was used, it does not come back
        Assert.Equal(Dcad.Modules.Schematic.SchematicStrings.WireNumberAuto, number.Value);
        Assert.Null(defaults.NextNumber);
    }

    [AvaloniaFact]
    public void AComboFollowsAChangeMadeElsewhere()
    {
        var s = NewSetup();
        var csa = s.Shell.Ribbon.FindItem("SR-WIRE-04")!;

        Dcad.Modules.Schematic.Pages.SchematicPages.For(s.Shell.Host).WireDefaults.LastCsaMm2 = 2.5; // e.g. a Properties edit

        Assert.Equal("2.5 mm²", csa.Value);
    }

    [AvaloniaFact]
    public void TheRibbonItemsForShapes_U36_AllAreBoundAndArmTools()
    {
        var s = NewSetup();
        var lineItem = s.Shell.Ribbon.FindItem("SR-INS-11");
        var rectItem = s.Shell.Ribbon.FindItem("SR-INS-12");
        var ellipseItem = s.Shell.Ribbon.FindItem("SR-INS-13");
        var polylineItem = s.Shell.Ribbon.FindItem("SR-INS-14");

        Assert.NotNull(lineItem);
        Assert.NotNull(rectItem);
        Assert.NotNull(ellipseItem);
        Assert.NotNull(polylineItem);

        Assert.Equal("LINE", lineItem.CommandName);
        Assert.Equal("RECTANGLE", rectItem.CommandName);
        Assert.Equal("ELLIPSE", ellipseItem.CommandName);
        Assert.Equal("POLYLINE", polylineItem.CommandName);

        lineItem.Command.Execute(null);
        Assert.Equal("LINE", s.Shell.ActiveSheet?.ActiveToolName);

        rectItem.Command.Execute(null);
        Assert.Equal("RECT", s.Shell.ActiveSheet?.ActiveToolName);

        ellipseItem.Command.Execute(null);
        Assert.Equal("ELLIPSE", s.Shell.ActiveSheet?.ActiveToolName);

        polylineItem.Command.Execute(null);
        Assert.Equal("POLYLINE", s.Shell.ActiveSheet?.ActiveToolName);
    }

    [AvaloniaFact]
    public void TheRibbonItemsForPages_U37_AreBoundAndExecute()
    {
        var s = NewSetup();
        var dupItem = s.Shell.Ribbon.FindItem("SR-PAGE-02");
        var delItem = s.Shell.Ribbon.FindItem("SR-PAGE-03");
        var rnItem = s.Shell.Ribbon.FindItem("SR-PAGE-04");
        var gotoItem = s.Shell.Ribbon.FindItem("SR-PAGE-07");
        var propItem = s.Shell.Ribbon.FindItem("SR-PAGE-08");

        Assert.NotNull(dupItem);
        Assert.NotNull(delItem);
        Assert.NotNull(rnItem);
        Assert.NotNull(gotoItem);
        Assert.NotNull(propItem);

        Assert.Equal("DUPSHEET", dupItem.CommandName);
        Assert.Equal("DELETEPAGE", delItem.CommandName);
        Assert.Equal("RENUMBERPAGES", rnItem.CommandName);
        Assert.Equal("GOTOPAGE", gotoItem.CommandName);
        Assert.Equal("PAGEPROPERTIES", propItem.CommandName);

        // 1. DUPSHEET creates second sheet
        dupItem.Command.Execute(null);
        Assert.Equal(2, s.Store.Current.Sheets.Count);

        // 2. RENUMBERPAGES renumbers starting from 10 (RENUMBER is the wires', RP-07)
        rnItem.Command.Execute(null);
        Assert.Equal("RENUMBERPAGES", s.Shell.CommandLine.ActiveCommandName);
        Type(s.Shell, "10");
        var sheetNumbers = s.Store.Current.Sheets.Values.Select(sheet => sheet.Number).OrderBy(n => n).ToList();
        Assert.Equal([10, 11], sheetNumbers);

        // 3. GOTOPAGE navigates to sheet 10
        gotoItem.Command.Execute(null);
        Assert.Equal("GOTOPAGE", s.Shell.CommandLine.ActiveCommandName);
        Type(s.Shell, "10");
        Assert.Equal(10, s.Shell.ActiveSheet?.Sheet?.Number);

        // 4. DELETEPAGE deletes the active sheet
        delItem.Command.Execute(null);
        Assert.Single(s.Store.Current.Sheets);
        Assert.Equal(11, s.Store.Current.Sheets.Values.Single().Number);
    }

    [AvaloniaFact]
    public void PagePropertiesViewModel_UpdatesSheetMetadata()
    {
        var s = NewSetup();
        var vm = new Dcad.Modules.Schematic.Pages.PagePropertiesViewModel(s.Store, s.Sheet);

        Assert.Equal(1, vm.Number);
        Assert.Equal(SheetKind.Schematic, vm.SelectedKind);
        Assert.NotEmpty(vm.AvailablePlotFrames);

        vm.Number = 5;
        vm.Description = "Power Supply Unit";
        vm.SelectedKind = SheetKind.Graphic;
        vm.Rows.Single(r => r.Field.Key == FrameFields.CreatedBy).Value = "Engineer A";
        vm.Rows.Single(r => r.Field.Key == FrameFields.CreatedBy).Date!.Value = "2026-12-10";
        vm.SelectedPlotFrameId = PlotFrameDefaults.A3LandscapePlainId; // a frame that prints nothing: what was typed stays with the page
        Assert.Equal([FrameFields.CreatedBy], vm.Rows.Select(r => r.Field.Key));
        vm.SelectedPlotFrameId = PlotFrameDefaults.A3LandscapeId;
        vm.Rows.Single(r => r.Field.Key == FrameFields.CheckedBy).Value = "Lead B";
        vm.DefaultWireCsa = "1.5";
        vm.DefaultWireColor = "RD";

        var applied = false;
        vm.Applied += (_, _) => applied = true;
        vm.ApplyCommand.Execute(null);

        Assert.True(applied);
        Assert.Null(vm.Error);

        var updated = s.Store.Current.Sheets[s.Sheet];
        Assert.Equal(5, updated.Number);
        Assert.Equal("Power Supply Unit", updated.Title);
        Assert.Equal(SheetKind.Graphic, updated.Kind);
        Assert.Equal("Engineer A", updated.TitleBlock["CreatedBy"]);
        Assert.Equal("Lead B", updated.TitleBlock["CheckedBy"]);
        Assert.Equal("2026-12-10", updated.TitleBlock["CreatedDate"]);
        Assert.Contains("csa=1.5;color=RD", updated.Ext["dcad.ui.wireDefaults"]);
    }

    /// <summary>CR-46: a page's values given to others in one step; only the ones ticked, and only to the pages named.</summary>
    [AvaloniaFact]
    public void ApplyToPages_GivesTheTickedValues_ToTheNamedPages_InOneStep()
    {
        var s = NewSetup();
        var first = s.Store.Current.Sheets[s.Sheet];
        Sheet Other(int number) => new() { Id = SheetId.New(), Number = number, Title = "Other", PlotFrameId = first.PlotFrameId };
        var (second, third) = (Other(first.Number + 1), Other(first.Number + 2));
        Assert.True(s.Store.Execute(new AddSheet(second)).Succeeded);
        Assert.True(s.Store.Execute(new AddSheet(third)).Succeeded);
        var checkedBy = FrameFields.Find(FrameFields.CheckedBy)!;
        Assert.True(s.Store.Execute(new UpdateSheet(FrameFields.WithPageValue(FrameFields.WithPageValue(first, checkedBy, "Lead B"), FrameFields.Find(FrameFields.Revision)!, "C"))).Succeeded);

        var vm = new Dcad.Modules.Schematic.Pages.ApplyPageValuesViewModel(s.Store, s.Sheet);
        Assert.Equal([FrameFields.Revision, FrameFields.CheckedBy], vm.Rows.Select(r => r.Field.Key)); // what differs, no title
        vm.ApplyCommand.Execute(null);
        Assert.NotNull(vm.Error); // nothing ticked

        vm.Rows.Single(r => r.Field.Key == FrameFields.CheckedBy).IsTaken = true;
        vm.RangeText = "99";
        Assert.True(vm.IsPageRange);
        vm.ApplyCommand.Execute(null);
        Assert.NotNull(vm.Error);

        vm.RangeText = $"{second.Number}";
        vm.ApplyCommand.Execute(null);
        Assert.Null(vm.Error);
        Assert.Equal("Lead B", FrameFields.PageValue(s.Store.Current.Sheets[second.Id], checkedBy));
        Assert.Empty(s.Store.Current.Sheets[third.Id].TitleBlock);
        Assert.Equal("Other", s.Store.Current.Sheets[second.Id].Title);
        Assert.False(s.Store.Current.Sheets[second.Id].TitleBlock.ContainsKey(FrameFields.Revision));
        s.Store.Undo();
        Assert.Empty(s.Store.Current.Sheets[second.Id].TitleBlock);
        _ = new Dcad.Modules.Schematic.Pages.ApplyPageValuesDialog { DataContext = vm };
    }

    /// <summary>TB-12: a smaller frame that leaves content outside its drawing area says so first; Keep changes the frame only,
    /// Move them inside moves the whole page content in, with the frame change as one step.</summary>
    [AvaloniaFact]
    public void PageProperties_ASmallerFrame_WarnsAboutContentOutside_ThenKeepsOrMovesItInside()
    {
        foreach (var moveInside in new[] { false, true })
        {
            var s = NewSetup(withGround: false);
            Assert.True(s.Store.Execute(new MoveSheetItems(s.Sheet, [EntityRef.Of(s.E1Symbol)], new Point2(280, 0))).Succeeded); // x = 380
            var vm = new Dcad.Modules.Schematic.Pages.PagePropertiesViewModel(s.Store, s.Sheet) { SelectedPlotFrameId = PlotFrameDefaults.A4LandscapeId };
            var applied = false;
            vm.Applied += (_, _) => applied = true;

            vm.ApplyCommand.Execute(null);
            Assert.False(applied);
            Assert.True(vm.HasFrameWarning);
            Assert.Contains("1", vm.FrameWarning, StringComparison.Ordinal);
            Assert.True(vm.CanMoveInside);
            Assert.Equal(PlotFrameDefaults.A3LandscapeId, s.Store.Current.Sheets[s.Sheet].PlotFrameId);

            (moveInside ? vm.MoveInsideCommand : vm.KeepOutsideCommand).Execute(null);

            Assert.True(applied);
            var sheet = s.Store.Current.Sheets[s.Sheet];
            Assert.Equal(PlotFrameDefaults.A4LandscapeId, sheet.PlotFrameId);
            var x = sheet.Symbols[s.E1Symbol].Position.X;
            Assert.True(moveInside ? x < 290 : x == 380, x.ToString(System.Globalization.CultureInfo.InvariantCulture));

            s.Store.Undo(1); // one step
            Assert.Equal(PlotFrameDefaults.A3LandscapeId, s.Store.Current.Sheets[s.Sheet].PlotFrameId);
            Assert.Equal(380, s.Store.Current.Sheets[s.Sheet].Symbols[s.E1Symbol].Position.X);
        }
    }

    [AvaloniaFact]
    public void NewPageViewModel_SuggestsNumber_ValidatesAndCreates()
    {
        var s = NewSetup();
        var vm = new Dcad.Modules.Schematic.Pages.NewPageViewModel(s.Store, s.Sheet);

        // Next number is 2 (since sheet 1 exists)
        Assert.Equal(2, vm.Number);
        Assert.Equal(SheetKind.Schematic, vm.SelectedKind);
        Assert.NotEmpty(vm.AvailablePlotFrames);

        // Duplicate number validation
        vm.Number = 1;
        vm.CreateCommand.Execute(null);
        Assert.NotNull(vm.Error);
        Assert.Contains("already exists", vm.Error);

        // Valid creation
        vm.Number = 2;
        vm.Description = "Overview Map";
        vm.SelectedKind = SheetKind.Overview;

        SheetId createdId = default;
        bool wasClosed = false;
        vm.PageCreated += (id, close) =>
        {
            createdId = id;
            wasClosed = close;
        };

        vm.CreateCommand.Execute(null);

        Assert.Null(vm.Error);
        Assert.True(wasClosed);
        Assert.True(s.Store.Current.Sheets.ContainsKey(createdId));
        Assert.Equal("Overview Map", s.Store.Current.Sheets[createdId].Title);
        Assert.Equal(SheetKind.Overview, s.Store.Current.Sheets[createdId].Kind);
        Assert.Equal(2, s.Store.Current.Sheets[createdId].Number);
    }

    [AvaloniaFact]
    public void NewPageViewModel_CreateAndNext_KeepsDialogOpenWithIncrementedNumber()
    {
        var s = NewSetup();
        var vm = new Dcad.Modules.Schematic.Pages.NewPageViewModel(s.Store, s.Sheet);

        Assert.Equal(2, vm.Number);
        vm.Description = "Page 2";

        bool wasClosed = true;
        var createdList = new List<SheetId>();
        vm.PageCreated += (id, close) =>
        {
            createdList.Add(id);
            wasClosed = close;
        };

        vm.CreateAndNextCommand.Execute(null);

        Assert.False(wasClosed);
        Assert.Single(createdList);
        Assert.Equal(3, vm.Number); // Automatically incremented to next free number
        Assert.Empty(vm.Description); // Cleared ready for typing next description
        Assert.Equal(2, s.Store.Current.Sheets.Count);
    }

    [AvaloniaFact]
    public void ProjectPropertiesViewModel_UpdatesMetaAndProperties()
    {
        var s = NewSetup();
        var vm = new Dcad.Modules.Schematic.Pages.ProjectPropertiesViewModel(s.Store);

        Assert.Equal("Test", vm.Name);
        Assert.Equal(1, vm.PageCount);
        Assert.True(vm.DeviceCount > 0);

        vm.Name = "Automotive Subsystem";
        vm.Description = "Body control module";
        vm.Author = "Lead Architect";
        vm.Company = "ACME Auto";
        vm.Customer = "Global Truck";
        vm.ProjectNumber = "PRJ-2026-X";
        vm.Vehicle = "Platform B";
        vm.ApprovedBy = "Director C";

        vm.AddCustomPropertyCommand.Execute(null);
        var lastCustom = vm.CustomProperties.Last();
        lastCustom.Key = "BatteryChemistry";
        lastCustom.Value = "LFP";

        var applied = false;
        vm.Applied += (_, _) => applied = true;
        vm.ApplyCommand.Execute(null);

        Assert.True(applied);
        Assert.Null(vm.Error);

        var meta = s.Store.Current.Meta;
        Assert.Equal("Automotive Subsystem", meta.Name);
        Assert.Equal("Body control module", meta.Description);
        Assert.Equal("Lead Architect", meta.Author);
        Assert.Equal("ACME Auto", meta.Properties["company"]);
        Assert.Equal("Global Truck", meta.Properties["customer"]);
        Assert.Equal("PRJ-2026-X", meta.Properties["number"]);
        Assert.Equal("Platform B", meta.Properties["vehicle"]);
        Assert.Equal("Director C", meta.Properties["approvedBy"]);
        Assert.Equal("LFP", meta.Properties["BatteryChemistry"]);
    }

    [AvaloniaFact]
    public void Ribbon_SR_DEV_15_IsBoundToProjectProperties()
    {
        var s = NewSetup();
        var item = s.Shell.Ribbon.FindItem("SR-DEV-15");
        Assert.NotNull(item);
        Assert.Equal("PROJECTPROPERTIES", item.CommandName);
    }

    [AvaloniaFact]
    public void LocationsViewModel_AddAndRemove_Works()
    {
        var s = NewSetup();
        var vm = new Dcad.Modules.Schematic.Pages.LocationsViewModel(s.Store);

        // Add
        vm.NewCode = "ENG";
        vm.NewName = "Engine compartment";
        vm.AddCommand.Execute(null);

        Assert.Null(vm.ErrorMessage);
        Assert.Contains(vm.Locations, l => l.Code == "ENG" && l.Name == "Engine compartment");
        Assert.True(s.Store.Current.Locations.ContainsKey("ENG"));

        // Duplicate rejection
        vm.NewCode = "ENG";
        vm.NewName = "Another";
        vm.AddCommand.Execute(null);
        Assert.NotNull(vm.ErrorMessage);

        // A location in use asks where its devices go first (CR-23); cancelled, it stays
        s.Store.Execute(new Dcad.Core.Commands.Devices.UpdateDevice(s.Store.Current.Devices[s.E1] with { Location = "ENG" }));
        var row = vm.Locations.First(l => l.Code == "ENG");
        vm.RemoveCommand.Execute(row);
        Assert.True(vm.IsRemoving);
        Assert.Contains("ENG", vm.RemovingText, StringComparison.Ordinal);
        vm.CancelRemoveCommand.Execute(null);
        Assert.True(s.Store.Current.Locations.ContainsKey("ENG"));

        // Disassociate device and remove successfully
        s.Store.Execute(new Dcad.Core.Commands.Devices.UpdateDevice(s.Store.Current.Devices[s.E1] with { Location = null }));
        vm.RemoveCommand.Execute(row);
        Assert.Null(vm.ErrorMessage);
        Assert.DoesNotContain(vm.Locations, l => l.Code == "ENG");
        Assert.False(s.Store.Current.Locations.ContainsKey("ENG"));
    }

    [AvaloniaFact]
    public void WireColoursViewModel_PresetsAndAdd_Works()
    {
        var s = NewSetup();
        var vm = new Dcad.Modules.Schematic.Pages.WireColoursViewModel(s.Store);

        // Apply IEC 60757 preset
        vm.SelectedPreset = ColorPresets.Iec60757Name;
        vm.ApplyPresetCommand.Execute(null);

        Assert.Null(vm.ErrorMessage);
        Assert.True(vm.Colours.Count >= 10);
        Assert.Contains(vm.Colours, c => c.Code == "BK");
        Assert.Contains(vm.Colours, c => c.Code == "BU");

        // Add custom color
        vm.NewCode = "CUSTOM_PURPLE";
        vm.NewHex = "#9900FF";
        vm.NewName = "Purple custom";
        vm.AddCommand.Execute(null);

        Assert.Null(vm.ErrorMessage);
        Assert.Contains(vm.Colours, c => c.Code == "CUSTOM_PURPLE");
        Assert.True(s.Store.Current.ColorTable.ContainsKey("CUSTOM_PURPLE"));

        // Invalid hex rejected
        vm.NewCode = "BAD";
        vm.NewHex = "not-a-color";
        vm.AddCommand.Execute(null);
        Assert.NotNull(vm.ErrorMessage);
    }

    [AvaloniaFact]
    public void Tooltip_OfSymbol_IncludesPageAndZone()
    {
        var s = NewSetup();
        var sheet = s.Store.Current.Sheets[s.Sheet];
        var tooltip = Dcad.Modules.Schematic.Pages.PageTooltip.OfSymbol(s.Store.Current, s.Store.Context, sheet, s.E1Symbol);

        Assert.NotNull(tooltip);
        Assert.Contains("E1", tooltip);
        Assert.Contains("page 1", tooltip);
        Assert.Contains("zone", tooltip);
    }

    [AvaloniaFact]
    public void EmptyPageHint_ReflectsItemPresence()
    {
        var s = NewSetup();
        var sheetWithSymbol = s.Store.Current.Sheets[s.Sheet];
        var emptySheetId = SheetId.New();
        s.Store.Execute(new AddSheet(new Sheet { Id = emptySheetId, Number = 2, PlotFrameId = PlotFrameDefaults.A3LandscapeId }));
        var emptySheet = s.Store.Current.Sheets[emptySheetId];

        var editorEmpty = new Dcad.Modules.Schematic.Pages.SheetEditorViewModel(s.Store, emptySheetId, new Dcad.Modules.Schematic.Pages.WireDefaults());
        Assert.True(editorEmpty.ShowEmptyHint);

        var editorWithSymbol = new Dcad.Modules.Schematic.Pages.SheetEditorViewModel(s.Store, s.Sheet, new Dcad.Modules.Schematic.Pages.WireDefaults());
        Assert.False(editorWithSymbol.ShowEmptyHint);
    }

    [AvaloniaFact]
    public void Ribbon_U3_7_ButtonsAreBoundCorrectly()
    {
        var s = NewSetup();
        Assert.Equal("LOCATIONS", s.Shell.Ribbon.FindItem("SR-DEV-13")?.CommandName);
        Assert.Equal("COLORTABLE", s.Shell.Ribbon.FindItem("SR-DEV-14")?.CommandName);
        Assert.Equal("PAGEPROPERTIES", s.Shell.Ribbon.FindItem("SR-PAGE-10")?.CommandName);
        Assert.Equal("NEWCOVER", s.Shell.Ribbon.FindItem("SR-PAGE-11")?.CommandName);
        Assert.Equal("NEWCONTENTS", s.Shell.Ribbon.FindItem("SR-PAGE-12")?.CommandName);
    }

    /// <summary>F6: the ribbon items that ran nothing.</summary>
    [AvaloniaFact]
    public void TheDeviceListPage_AndPromote_AreOnTheRibbon_AndTheListPageOpens()
    {
        var s = NewSetup();
        Assert.Equal("NEWDEVICELIST", s.Shell.Ribbon.FindItem("SR-PAGE-13")?.CommandName);
        Assert.Equal("PROMOTE", s.Shell.Ribbon.FindItem("SR-DEV-17")?.CommandName);
        Assert.Equal("PROMOTE", s.Shell.Ribbon.FindItem("SR-LIB-10")?.CommandName);

        s.Shell.CommandLine.Invoke("NEWDEVICELIST");

        var page = Assert.Single(s.Store.Current.Sheets.Values, p => p.Kind == SheetKind.DeviceList);
        Assert.Equal("Device list", page.Title);
        Assert.Equal(page.Id, SchematicPages.For(s.Shell.Host).Active?.SheetId);
        Assert.NotEmpty(SchematicPages.For(s.Shell.Host).Active!.Scene.Items);
    }
}
