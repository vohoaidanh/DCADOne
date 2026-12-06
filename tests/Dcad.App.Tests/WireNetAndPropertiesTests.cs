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
using Dcad.Core.Commands.Wires;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Sdk.Ui;

namespace Dcad.App.Tests;

/// <summary>U3.4: the Wiring tab's net commands (WR-20, SR-WIRE-10…14) and the Properties of a wire, a splice and an off-sheet end (SC-PROP-03…05).</summary>
public sealed class WireNetAndPropertiesTests
{
    private static readonly SheetId Page = SheetId.New();
    private static readonly WireGraphicId Drawing = WireGraphicId.New();

    private sealed record Project(MainWindowViewModel Shell, DocumentStore Store, DeviceId E1, DeviceId Sp, DeviceId E2, WireId In, WireId Out);

    /// <summary>E1.2 to a splice (SP.1), and SP.2 to E2.1: two wires on one net, through the splice's short.</summary>
    private static async Task<Project> NewProject(InMemoryPartCatalog? library = null)
    {
        var folder = Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString());
        var dialogs = new Dialogs(folder);
        var shell = new MainWindowViewModel(new AppSettingsStore(Path.Combine(folder + "-settings.json")), dialogs, library: library ?? TestParts.Catalog);
        await shell.Session.NewProjectCommand.ExecuteAsync(null);
        var store = shell.Session.Store!;
        var (e1, sp, e2) = (DeviceId.New(), DeviceId.New(), DeviceId.New());
        var (wireIn, wireOut) = (WireId.New(), WireId.New());
        var (s1, s2, s3) = (SymbolInstanceId.New(), SymbolInstanceId.New(), SymbolInstanceId.New());
        Assert.True(store.Execute(new Transaction("Set up",
        [
            new DeleteSheet(store.Current.Sheets.Keys.Single()), // the new project's page 1, replaced by this test's own
            new AddSheet(new Sheet { Id = Page, Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId }),
            new AddDevice(new Device { Id = e1, Tag = "E1", Parts = DeviceParts.Only(TestParts.Lamp.Id) }),
            new AddDevice(new Device { Id = sp, Tag = "SP1", Parts = DeviceParts.Only(BuiltInParts.Splice), DynamicPinCount = 3 }),
            new AddDevice(new Device { Id = e2, Tag = "E2", Parts = DeviceParts.Only(TestParts.Lamp.Id) }),
            new PlaceSymbol(Page, new SymbolInstance { Id = s1, DeviceId = e1, Position = new Point2(50, 100) }),
            new PlaceSymbol(Page, new SymbolInstance { Id = s2, DeviceId = sp, Position = new Point2(150, 100) }),
            new PlaceSymbol(Page, new SymbolInstance { Id = s3, DeviceId = e2, Position = new Point2(250, 100) }),
            new AddWire(new Wire { Id = wireIn, Number = "5", A = new PinRef(e1, "X1", "2"), B = new PinRef(sp, "P", "1"), CsaMm2 = 1.5, Color = "RD" }),
            new AddWire(new Wire { Id = wireOut, Number = "6", A = new PinRef(sp, "P", "2"), B = new PinRef(e2, "X1", "1"), CsaMm2 = 0.5, Color = "BK" }),
            new AddWireGraphic(Page, new WireGraphic { Id = Drawing, WireId = wireIn, Start = new PinGraphicAnchor(s1, new("X1", "2")), End = new PinGraphicAnchor(s2, new("P", "1")) }),
        ])).Succeeded);
        return new Project(shell, store, e1, sp, e2, wireIn, wireOut);
    }

    private static void SelectWires(Project p, params WireId[] wires) =>
        p.Shell.Host.Selection.SelectEntities(new SelectionTarget { Wires = wires.ToImmutableHashSet() });

    private static void Run(Project p, string command) => p.Shell.CommandLine.Invoke(command);

    private static string LastLine(Project p) => string.Concat(p.Shell.CommandLine.Log.Lines[^1].Parts.Select(part => part.Text));

    private static void Answer(Project p, string text)
    {
        p.Shell.CommandLine.InputText = text;
        p.Shell.CommandLine.SubmitCommand.Execute(null);
    }

    [AvaloniaFact]
    public async Task ApplyToNet_GivesEveryWireOfTheNetThisCsaAndColour_OneUndoStep()
    {
        var p = await NewProject();
        SelectWires(p, p.In);
        var steps = p.Store.UndoSteps.Count;

        Run(p, "APPLYTONET");

        Assert.Equal(1.5, p.Store.Current.Wires[p.Out].CsaMm2);
        Assert.Equal("RD", p.Store.Current.Wires[p.Out].Color);
        Assert.Equal(steps + 1, p.Store.UndoSteps.Count);
    }

    [AvaloniaFact]
    public async Task HighlightNet_SelectsEveryWireOfTheNet()
    {
        var p = await NewProject();
        SelectWires(p, p.In);

        Run(p, "HIGHLIGHTNET");

        Assert.Contains(p.Out, p.Shell.Host.Selection.Wires);
        Assert.Contains(p.In, p.Shell.Host.Selection.Wires);
    }

    [AvaloniaFact]
    public async Task ShowConnections_ListsThePins()
    {
        var p = await NewProject();
        SelectWires(p, p.In);

        Run(p, "NETPINS");

        var text = string.Concat(p.Shell.CommandLine.Log.Lines[^1].Parts.Select(part => part.Text));
        Assert.Contains("E1.X1.2", text, StringComparison.Ordinal);
        Assert.Contains("E2.X1.1", text, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task Twist_GroupsTheSelectedWires_UnderTheNextFreeName()
    {
        var p = await NewProject();
        SelectWires(p, p.In);
        Run(p, "TWIST");
        Assert.Null(p.Store.Current.Wires[p.In].TwistGroup); // one wire is no pair

        SelectWires(p, p.In, p.Out);
        Run(p, "TWIST");

        Assert.Equal("T1", p.Store.Current.Wires[p.In].TwistGroup);
        Assert.Equal("T1", p.Store.Current.Wires[p.Out].TwistGroup);
    }

    [AvaloniaFact]
    public async Task Twist_OfWiresAlreadyOneGroup_ChangesNothing()
    {
        var p = await NewProject();
        SelectWires(p, p.In, p.Out);
        Run(p, "TWIST");
        var steps = p.Store.UndoSteps.Count;

        Run(p, "TWIST");

        Assert.Equal("T1", p.Store.Current.Wires[p.In].TwistGroup);
        Assert.Equal(steps, p.Store.UndoSteps.Count);
    }

    [AvaloniaFact]
    public async Task SignalName_SetsAndClears()
    {
        var p = await NewProject();
        SelectWires(p, p.In, p.Out);

        Run(p, "SIGNALNAME HEADLAMP");
        Assert.Equal("HEADLAMP", p.Store.Current.Wires[p.Out].SignalName);

        Run(p, "SIGNALNAME");
        Answer(p, string.Empty);
        Assert.Null(p.Store.Current.Wires[p.In].SignalName);
        Assert.Null(p.Store.Current.Wires[p.Out].SignalName);
    }

    [AvaloniaFact]
    public async Task TheAskingCommands_WithNothingSelected_SaySoBeforeAsking()
    {
        var p = await NewProject();

        foreach (var command in new[] { "SIGNALNAME", "WIRENO" })
        {
            Run(p, command);
            Assert.Contains(Dcad.Modules.Schematic.SchematicStrings.SelectWiresFirst, LastLine(p), StringComparison.Ordinal);
            Assert.Null(p.Shell.Host.ActiveCommand);
        }
    }

    [AvaloniaFact]
    public async Task TheWireToolsCombos_ShowTheSelectedWires_AndFollowTheSelection()
    {
        var p = await NewProject();
        var ribbon = new Dcad.Modules.Schematic.Ribbon.SchematicRibbon();
        var csa = ribbon.Choices("SR-WT-01", p.Shell.Host)!;
        var color = ribbon.Choices("SR-WT-02", p.Shell.Host)!;
        var number = ribbon.Choices("SR-WT-03", p.Shell.Host)!;
        var changes = 0;
        number.Changed += (_, _) => changes++;

        SelectWires(p, p.In);
        Assert.Equal("1.5 mm²", csa.Current);
        Assert.Equal("RD", color.Current);
        Assert.Equal("5", number.Current);

        SelectWires(p, p.Out);
        Assert.Equal("0.5 mm²", csa.Current);
        Assert.Equal("BK", color.Current);
        Assert.Equal("6", number.Current);
        Assert.Equal(2, changes);

        SelectWires(p, p.In, p.Out);
        Assert.Equal(string.Empty, csa.Current);
        Assert.Equal(string.Empty, number.Current);
    }

    [AvaloniaFact]
    public async Task WireNumber_NeedsOneWire()
    {
        var p = await NewProject();
        SelectWires(p, p.In, p.Out);
        Run(p, "WIRENO 77");
        Assert.Equal("5", p.Store.Current.Wires[p.In].Number);

        SelectWires(p, p.In);
        Run(p, "WIRENO 77");
        Assert.Equal("77", p.Store.Current.Wires[p.In].Number);
    }

    [AvaloniaFact]
    public async Task TheNetCommands_WithNothingSelected_SaySo()
    {
        var p = await NewProject();

        foreach (var command in new[] { "HIGHLIGHTNET", "APPLYTONET", "NETPINS", "TWIST" })
        {
            Run(p, command);
            Assert.Contains(Dcad.Modules.Schematic.SchematicStrings.SelectWiresFirst, LastLine(p), StringComparison.Ordinal);
        }
    }

    private static PropertyFieldViewModel Field(Project p, string label) =>
        p.Shell.Properties.Sections.SelectMany(s => s.Fields).First(f => f.Label == label);

    [AvaloniaFact]
    public async Task AWire_HasItsHeader_AndItsRouting()
    {
        var p = await NewProject();

        SelectWires(p, p.In);

        Assert.Equal($"{Dcad.Modules.Schematic.SchematicStrings.PropertiesWire} 5", p.Shell.Properties.SelectionSummary);
        Assert.Contains("E1.X1.2 → SP1.P.1", p.Shell.Properties.SelectionDetail, StringComparison.Ordinal);
        Assert.Equal(Dcad.Modules.Schematic.SchematicStrings.PropertiesRoutingAuto, Field(p, Dcad.Modules.Schematic.SchematicStrings.PropertiesWireRouting).Value);
    }

    [AvaloniaFact]
    public async Task TheHeader_FollowsTheDocument()
    {
        var p = await NewProject();
        SelectWires(p, p.In);

        Run(p, "WIRENO 77");
        Assert.Equal($"{Dcad.Modules.Schematic.SchematicStrings.PropertiesWire} 77", p.Shell.Properties.SelectionSummary);

        Field(p, Dcad.Modules.Schematic.SchematicStrings.PropertiesWireColor).Value = "BK";
        Assert.Contains("BK", p.Shell.Properties.SelectionDetail, StringComparison.Ordinal);

        p.Store.Undo();
        p.Store.Undo();
        Assert.Equal($"{Dcad.Modules.Schematic.SchematicStrings.PropertiesWire} 5", p.Shell.Properties.SelectionSummary);
        Assert.Contains("RD", p.Shell.Properties.SelectionDetail, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task TheRoutingField_ResetsAManualWire()
    {
        var p = await NewProject();
        p.Store.Execute(new SetWireRouting(Page, [Drawing], WireRouting.Manual, [new Point2(100, 120)]));
        SelectWires(p, p.In);
        var routing = Field(p, Dcad.Modules.Schematic.SchematicStrings.PropertiesWireRouting);
        Assert.Equal(Dcad.Modules.Schematic.SchematicStrings.PropertiesRoutingManual, routing.Value);
        Assert.Equal("2", Field(p, Dcad.Modules.Schematic.SchematicStrings.PropertiesWireSegments).Value);

        routing.Value = Dcad.Modules.Schematic.SchematicStrings.PropertiesRoutingAuto;

        Assert.Equal(WireRouting.Auto, p.Store.Current.Sheets[Page].WireGraphics[Drawing].Routing);
    }

    [AvaloniaFact]
    public async Task ASplice_ListsItsWires()
    {
        var p = await NewProject();

        p.Shell.Host.Selection.SelectEntities(new SelectionTarget { Devices = ImmutableHashSet.Create(p.Sp) });

        Assert.Equal("SP1", p.Shell.Properties.SelectionSummary);
        Assert.Contains("2", p.Shell.Properties.SelectionDetail, StringComparison.Ordinal);
        var lines = p.Shell.Properties.Sections.Single(s => s.Title == Dcad.Modules.Schematic.SchematicStrings.PropertiesSpliceWires).Fields;
        Assert.Equal(["5 · 1.5 RD", "6 · 0.5 BK"], lines.Select(f => f.Value));
    }

    [AvaloniaFact]
    public async Task ASplice_FollowsItsWires()
    {
        var p = await NewProject();
        p.Shell.Host.Selection.SelectEntities(new SelectionTarget { Devices = ImmutableHashSet.Create(p.Sp) });

        Assert.True(p.Store.Execute(new AddWire(new Wire { Id = WireId.New(), Number = "7", A = new PinRef(p.Sp, "P", "3"), B = new PinRef(p.E2, "X1", "2"), CsaMm2 = 1, Color = "GN" })).Succeeded);

        var lines = p.Shell.Properties.Sections.Single(s => s.Title == Dcad.Modules.Schematic.SchematicStrings.PropertiesSpliceWires).Fields;
        Assert.Equal(["5 · 1.5 RD", "6 · 0.5 BK", "7 · 1 GN"], lines.Select(f => f.Value));
        Assert.Contains("3", p.Shell.Properties.SelectionDetail, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task ASplicePartFromALibrary_IsASpliceToo()
    {
        var part = new Part
        {
            Id = PartId.Parse("acme/splice"),
            Manufacturer = "Acme",
            Mpn = "splice",
            Group = ProductGroupId.Splice,
            ConnectionPoints = [new PortDef { Id = "P", Kind = PortKind.Solder, IsDynamic = true }],
        };
        var p = await NewProject(new InMemoryPartCatalog([TestParts.Lamp, part]));
        var device = DeviceId.New();
        Assert.True(p.Store.Execute(new AddDevice(new Device { Id = device, Tag = "SP2", Parts = DeviceParts.Only(part.Id), DynamicPinCount = 2 })).Succeeded);

        p.Shell.Host.Selection.SelectEntities(new SelectionTarget { Devices = ImmutableHashSet.Create(device) });

        Assert.Equal("SP2", p.Shell.Properties.SelectionSummary);
    }

    [AvaloniaFact]
    public async Task AnOffSheetEnd_NamesThePageTheCanvasPointsTo_WithNoDrawingThere()
    {
        var p = await NewProject();
        var far = SheetId.New();
        var near = p.Store.Current.Sheets[Page].Symbols.Values.First(s => s.DeviceId == p.E1);
        var arrow = WireGraphicId.New();
        var wire = WireId.New();
        var e3 = DeviceId.New();
        Assert.True(p.Store.Execute(new Transaction("Far page",
        [
            new AddSheet(new Sheet { Id = far, Number = 2, PlotFrameId = PlotFrameDefaults.A3LandscapeId }),
            new AddDevice(new Device { Id = e3, Tag = "E3", Parts = DeviceParts.Only(TestParts.Lamp.Id) }),
            new PlaceSymbol(far, new SymbolInstance { Id = SymbolInstanceId.New(), DeviceId = e3, Position = new Point2(50, 100) }),
            new AddWire(new Wire { Id = wire, Number = "9", A = new PinRef(p.E1, "X1", "1"), B = new PinRef(e3, "X1", "1"), CsaMm2 = 0.5, Color = "BK" }),
            new AddWireGraphic(Page, new WireGraphic { Id = arrow, WireId = wire, Start = new PinGraphicAnchor(near.Id, new("X1", "1")), End = new OffSheetAnchor(new Point2(300, 50), Direction.Right) }),
        ])).Succeeded);

        p.Shell.Host.Selection.SelectEntities(new SelectionTarget { Entities = ImmutableHashSet.Create(EntityRef.Of(arrow)) });

        Assert.Equal($"{Dcad.Modules.Schematic.SchematicStrings.PropertiesPage} 2 · E3.X1.1", Field(p, Dcad.Modules.Schematic.SchematicStrings.PropertiesOffSheetOther).Value);
    }

    [AvaloniaFact]
    public async Task AnOffSheetEnd_SaysWhereItGoes_AndItsDirectionCanChange()
    {
        var p = await NewProject();
        var symbol = p.Store.Current.Sheets[Page].Symbols.Values.First(s => s.DeviceId == p.E1);
        var arrow = WireGraphicId.New();
        var wire = WireId.New();
        Assert.True(p.Store.Execute(new Transaction("Arrow",
        [
            new AddWire(new Wire { Id = wire, Number = "9", A = new PinRef(p.E1, "X1", "1"), B = new PinRef(p.E2, "X1", "2"), CsaMm2 = 0.5, Color = "BK" }),
            new AddWireGraphic(Page, new WireGraphic { Id = arrow, WireId = wire, Start = new PinGraphicAnchor(symbol.Id, new("X1", "1")), End = new OffSheetAnchor(new Point2(300, 50), Direction.Right) }),
        ])).Succeeded);

        p.Shell.Host.Selection.SelectEntities(new SelectionTarget { Entities = ImmutableHashSet.Create(EntityRef.Of(arrow)) });

        Assert.Equal("E2.X1.2", Field(p, Dcad.Modules.Schematic.SchematicStrings.PropertiesOffSheetOther).Value);
        var direction = Field(p, Dcad.Modules.Schematic.SchematicStrings.PropertiesOffSheetDirection);
        Assert.Equal(Dcad.Modules.Schematic.SchematicStrings.PropertiesDirectionRight, direction.Value);

        direction.Value = Dcad.Modules.Schematic.SchematicStrings.PropertiesDirectionUp;

        var after = p.Store.Current.Sheets[Page].WireGraphics[arrow];
        Assert.Equal(Direction.Up, Assert.IsType<OffSheetAnchor>(after.End).Direction);
    }

    private sealed class Dialogs(string folder) : Dcad.App.Services.IProjectDialogService
    {
        public Task<string?> PickNewProjectFolderAsync() => Task.FromResult<string?>(folder);

        public Task<string?> PickOpenFolderAsync() => Task.FromResult<string?>(null);

        public Task<string?> PickSaveAsFolderAsync() => Task.FromResult<string?>(null);

        public Task<Dcad.App.Services.UnsavedChangesChoice> ConfirmUnsavedChangesAsync() => Task.FromResult(Dcad.App.Services.UnsavedChangesChoice.Cancel);
    }
}
