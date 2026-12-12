// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Core.Validation;
using static Dcad.Core.Tests.Fixture;

using static Dcad.Core.Tests.SampleProject;

namespace Dcad.Core.Tests;

/// <summary>Every invariant must be detected on a corrupted copy of a valid document.</summary>
public sealed class DocumentValidatorTests
{
    private static ProjectDocument Dev(ProjectDocument d, int n, Func<Device, Device> change) => d with { Devices = d.Devices.Update(D(n), change) };

    private static ProjectDocument Wire1(ProjectDocument d, Func<Wire, Wire> change) => d with { Wires = d.Wires.Update(W(1), change) };

    private static ProjectDocument Sheet1(ProjectDocument d, Func<Sheet, Sheet> change) => d with { Sheets = d.Sheets.Update(S(1), change) };

    private static ProjectDocument Topo1(ProjectDocument d, Func<Topology, Topology> change) => d with { Topologies = d.Topologies.Update(Tp(1), change) };

    private static ProjectDocument Connector(ProjectDocument d, Func<HarnessConnector, HarnessConnector> change) =>
        Dev(d, Lamp1, x => x with { HarnessConnectors = x.HarnessConnectors.Update("X1", change) });

    private static ProjectDocument WithCable(ProjectDocument d, Func<Cable, Cable> change) =>
        d with { Cables = d.Cables.Add(C(1), change(new Cable { Id = C(1), Tag = "C1", CablePartId = TestParts.CanCable.Id })) };

    private static ProjectDocument WithNetwork(ProjectDocument d, Func<BusNetwork, BusNetwork> change) =>
        d with { Networks = d.Networks.Add(Net(1), change(new BusNetwork { Id = Net(1), Name = "CAN1" })) };

    private static Segment Seg(int n, int a, int b, double length = 10) => new() { Id = Sg(n), NodeA = N(a), NodeB = N(b), LengthMm = length };

    public static TheoryData<string, Func<ProjectDocument, ProjectDocument>> Corruptions => new()
    {
        { "ENTITY_KEY_MISMATCH", d => d with { Devices = d.Devices.Add(D(77), d.Devices[D(Lamp2)]) } },
        { "PROJECT_NAME_EMPTY", d => d with { Meta = d.Meta with { Name = "" } } },
        { "EXT_FILE_PATH_INVALID", d => d with { ExtFiles = d.ExtFiles.Add("acme.panel/../evil.json", "{}") } },
        { "SETTINGS_PLOTFRAME_MISSING", d => d with { Settings = d.Settings with { DefaultPlotFrameId = "x" } } },
        { "LOCATION_CODE_EMPTY", d => d with { Locations = d.Locations.Add("", new Location("", "x")) } },
        { "LOCATION_HARNESS_MISSING", d => d with { Locations = d.Locations.Update("roof", l => l with { HarnessId = H(9) }) } },
        { "COLOR_CODE_EMPTY", d => d with { ColorTable = d.ColorTable.Add("", new ColorDefinition("", 0)) } },
        { "COLOR_RGB_INVALID", d => d with { ColorTable = d.ColorTable.Update("BK", c => c with { Rgb = 0xFFFFFFFF }) } },
        { "FRAME_SIZE_INVALID", d => d with { PlotFrames = d.PlotFrames.Update(PlotFrameDefaults.A4LandscapeId, t => t with { Format = t.Format with { WidthMm = 0 } }) } },
        { "FRAME_ELEMENT_STYLE", d => d with { PlotFrames = d.PlotFrames.Update(PlotFrameDefaults.A4LandscapeId, t => t with { Elements = [new LineElement { Id = "x", X1 = 0, Y1 = 0, X2 = 1, Y2 = 1, Pen = new FramePen { WidthMm = 0 } }] }) } },
        { "FRAME_GRID_INVALID", d => d with { PlotFrames = d.PlotFrames.Update(PlotFrameDefaults.A4LandscapeId, t => t with { Format = t.Format with { Grid = new ReferenceGrid { Columns = 4, Rows = 27 } } }) } },
        { "FRAME_ELEMENT_LIMIT", d => d with { PlotFrames = d.PlotFrames.Update(PlotFrameDefaults.A4LandscapeId, t => t with { Elements = [.. Enumerable.Range(0, FrameValidator.MaxElements + 1).Select(i => (FrameElement)new LineElement { Id = $"l{i}", X1 = 0, Y1 = 0, X2 = 1, Y2 = 1 })] }) } },
        { "OPTION_CODE_INVALID", d => d with { Options = d.Options.Add("A-B", new VariantOption("A-B", "")) } },
        { "CONFIGURATION_OPTION_MISSING", d => d with { Configurations = d.Configurations.Update("Premium", c => c with { OptionCodes = ["X"] }) } },
        { "REVISION_DUPLICATE", d => d with { Revisions = [new Revision("A", Now, "", ""), new Revision("A", Now, "", "")] } },
        { "PART_MPN_EMPTY", d => d with { LocalParts = d.LocalParts.SetItem(TestParts.Lamp.Id, TestParts.Lamp with { Mpn = "" }) } },
        { "DEVICE_TAG_EMPTY", d => Dev(d, Lamp1, x => x with { Tag = " " }) },
        { "DEVICE_TAG_DUPLICATE", d => Dev(d, Lamp2, x => x with { Tag = "e1" }) },
        { "DEVICE_PART_MISSING", d => Dev(d, Lamp2, x => x with { Parts = DeviceParts.Only(PartId.Parse("x/y")) }) },
        { "DEVICE_FUNCTION_PIN_SHARED", d => Dev(d, Splice, x => x with { Functions = x.Functions.SetItem("2", x.Functions["1"]) }) },
        { "DEVICE_FUNCTION_POINTS", d => Dev(d, Lamp1, x => x with { Parts = [], Functions = x.Functions.SetItem("z", new DeviceFunction { Type = FunctionTypes.InlineConnector, Points = ValueDictionary.Create([new KeyValuePair<string, LocalPinRef>("1", new("Z", "1"))]) }) }) },
        { "DEVICE_PARENT_MISSING", d => Dev(d, Lamp2, x => x with { ParentId = D(99) }) },
        { "DEVICE_PARENT_CYCLE", d => Dev(Dev(d, Lamp1, x => x with { ParentId = D(Lamp2) }), Lamp2, x => x with { ParentId = D(Lamp1) }) },
        { "DEVICE_PIN_MISSING", d => Dev(d, Lamp1, x => x with { PinNotes = x.PinNotes.Add(new("X1", "9"), "note") }) },
        { "DEVICE_CONNECTOR_PORT_MISSING", d => Dev(d, Lamp1, x => x with { HarnessConnectors = x.HarnessConnectors.Add("Z", new HarnessConnector { PortId = "Z", Tag = "E1.Z" }) }) },
        { "DEVICE_CONNECTOR_TAG_EMPTY", d => Connector(d, c => c with { Tag = "" }) },
        { "DEVICE_CONNECTOR_HARNESS_MISSING", d => Connector(d, c => c with { HarnessId = H(9) }) },
        { "DEVICE_CONNECTOR_NODE_WITHOUT_HARNESS", d => Connector(d, c => c with { NodeId = N(1) }) },
        { "DEVICE_CONNECTOR_NODE_MISSING", d => Connector(d, c => c with { HarnessId = H(1), NodeId = N(9) }) },
        { "DEVICE_CAVITY_PIN_MISSING", d => Connector(d, c => c with { Cavities = c.Cavities.Add("9", new CavityAssignment { CavityId = "9" }) }) },
        { "VARIANT_INVALID", d => Dev(d, Lamp1, x => x with { VariantExpr = "(" }) },
        { "VARIANT_UNKNOWN_OPTION", d => Dev(d, Lamp1, x => x with { VariantExpr = "XENON" }) },
        { "WIRE_SAME_PIN", d => Wire1(d, w => w with { B = w.A }) },
        { "WIRE_PIN_MISSING", d => Wire1(d, w => w with { A = Pin(Relay, "P", "99") }) },
        { "WIRE_CABLE_MISSING", d => Wire1(d, w => w with { CableId = C(9), CoreId = "1" }) },
        { "WIRE_CABLE_CORE_MISMATCH", d => WithCable(Wire1(d, w => w with { CableId = C(1), CoreId = "1" }), c => c) },
        { "CABLE_TAG_DUPLICATE", d => WithCable(d, c => c) with { Cables = WithCable(d, c => c).Cables.Add(C(2), new Cable { Id = C(2), Tag = "c1", CablePartId = TestParts.CanCable.Id }) } },
        { "CABLE_CORE_MISMATCH", d => WithCable(d, c => c with { Cores = c.Cores.Add("1", W(1)) }) },
        { "CABLE_CORE_WIRE_DUPLICATE", d => WithCable(d, c => c with { Cores = c.Cores.Add("1", W(1)).Add("2", W(1)) }) },
        { "SHEET_NUMBER_DUPLICATE", d => d with { Sheets = d.Sheets.Add(S(2), NewSheet(2, 1)) } },
        { "ITEM_ID_DUPLICATE", d => d with { Sheets = d.Sheets.Add(S(2), NewSheet(2, 2) with { Symbols = d.Sheets[S(1)].Symbols }) } },
        { "SYMBOL_DEVICE_MISSING", d => Sheet1(d, s => s with { Symbols = s.Symbols.Update(Sym(2), x => x with { DeviceId = D(99) }) }) },
        { "GRAPHIC_ANCHOR_PIN_HIDDEN", d => Sheet1(d, s => s with { Symbols = s.Symbols.Update(Sym(1), x => x with { Function = "coil" }) }) },
        { "GRAPHIC_ANCHOR_NOT_WIRE_END", d => Wire1(d, w => w with { B = Pin(Lamp2, "X1", "1") }) },
        { "LABEL_WIRE_MISSING", d => Sheet1(d, s => s with { Labels = s.Labels.Add(Lbl(1), new SignalLabel { Id = Lbl(1), SignalName = "X", AttachedWireId = W(99) }) }) },
        { "LABEL_HEIGHT_INVALID", d => Sheet1(d, s => s with { Labels = s.Labels.Add(Lbl(1), new SignalLabel { Id = Lbl(1), SignalName = "X", HeightMm = -1 }) }) },
        { "GRAPHIC_RADIUS_INVALID", d => Sheet1(d, s => s with { Graphics = s.Graphics.Add(ShGr(1), new SheetGraphic { Id = ShGr(1), Primitive = new CirclePrimitive(Point2.Origin, 0) }) }) },
        { "GRAPHIC_STROKE_WIDTH_INVALID", d => Sheet1(d, s => s with { Graphics = s.Graphics.Add(ShGr(1), new SheetGraphic { Id = ShGr(1), Primitive = new LinePrimitive(new Point2(0, 0), new Point2(10, 10)) { Style = new PrimitiveStyle { StrokeWidthMm = -0.5 } } }) }) },
        { "GRAPHIC_PIN_NOT_ALLOWED", d => Sheet1(d, s => s with { Graphics = s.Graphics.Add(ShGr(1), new SheetGraphic { Id = ShGr(1), Primitive = new LinePrimitive(new Point2(0, 0), new Point2(10, 10)) { Pin = "1" } }) }) },
        { "HARNESS_TOPOLOGY_MISSING", d => d with { Topologies = d.Topologies.Remove(Tp(1)) } },
        { "HARNESS_TOPOLOGY_SHARED", d => d with { Harnesses = d.Harnesses.Add(H(2), new Harness { Id = H(2), Tag = "W2", TopologyId = Tp(1) }) } },
        { "TOPOLOGY_ORPHAN", d => d with { Topologies = d.Topologies.Add(Tp(2), new Topology { Id = Tp(2) }) } },
        { "SEGMENT_NODE_MISSING", d => Topo1(d, t => t with { Segments = t.Segments.Add(Sg(2), Seg(2, 1, 9)) }) },
        { "SEGMENT_DUPLICATE", d => Topo1(d, t => t with { Segments = t.Segments.Add(Sg(2), Seg(2, 2, 1)) }) },
        { "SEGMENT_LENGTH_INVALID", d => Topo1(d, t => t with { Segments = t.Segments.Update(Sg(1), s => s with { LengthMm = double.PositiveInfinity }) }) },
        { "NETWORK_MEMBER_PIN_MISSING", d => WithNetwork(d, n => n with { Members = [new BusMember(D(99), new("X1", "4"), null)] }) },
    };

    [Theory]
    [MemberData(nameof(Corruptions))]
    public void Validate_DetectsCorruption(string code, Func<ProjectDocument, ProjectDocument> corrupt)
    {
        var errors = DocumentValidator.Validate(corrupt(Build()), Context.Parts);

        Assert.Contains(errors, e => e.Code == code);
    }

    [Fact]
    public void Validate_IsCachedPerSnapshotAndCatalog()
    {
        var doc = Build() with { LocalParts = ValueDictionary<PartId, Part>.Empty };

        var first = DocumentValidator.Validate(doc, Context.Parts);

        Assert.Same(first, DocumentValidator.Validate(doc, Context.Parts));
        Assert.NotSame(first, DocumentValidator.Validate(doc, InMemoryPartCatalog.Empty));
        Assert.Contains(DocumentValidator.Validate(doc, InMemoryPartCatalog.Empty), e => e.Code == "DEVICE_PART_MISSING");
    }

    [Fact]
    public void IntroducedErrors_IgnoresErrorsThatAlreadyExisted()
    {
        var broken = Dev(Build(), Lamp2, x => x with { Parts = DeviceParts.Only(PartId.Parse("x/y")) });
        var edited = broken with { Meta = broken.Meta with { Description = "still editable" } };

        Assert.Empty(DocumentValidator.IntroducedErrors(broken, edited, Context.Parts));
        Assert.NotEmpty(DocumentValidator.IntroducedErrors(Build(), broken, Context.Parts));
    }

    [Fact]
    public void Commands_StillWork_OnADocumentWithPreexistingErrors()
    {
        var broken = Dev(Build(), Lamp2, x => x with { Parts = DeviceParts.Only(PartId.Parse("x/y")) });

        var doc = broken.Run(new Commands.Devices.RenameDeviceTag(D(Lamp1), "E9"));

        Assert.Equal("E9", doc.Devices[D(Lamp1)].Tag);
    }

    [Fact]
    public void ValidationError_ToStringContainsCodeAndSubject() =>
        Assert.Equal("X [device:1] msg", new ValidationError("X", "msg", "device:1").ToString());

    [Fact]
    public void ScenarioThroughStore_StaysValidAfterEveryStepAndUndo()
    {
        var store = new DocumentStore(Empty(), Context);
        var snapshots = new List<ProjectDocument> { store.Current };
        store.DocumentChanged += (_, e) =>
        {
            if (e.Kind == DocumentChangeKind.Execute)
            {
                snapshots.Add(e.After);
            }
        };

        var built = Build();
        foreach (var command in Steps())
        {
            Assert.True(store.Execute(command).Succeeded);
            AssertValid(store.Current);
        }

        Assert.Equal(built.Devices, store.Current.Devices);
        while (store.Undo())
        {
            AssertValid(store.Current);
        }

        Assert.Same(snapshots[0], store.Current);
    }

    private static IEnumerable<IDocumentCommand> Steps()
    {
        yield return new Commands.Variants.AddOption(new VariantOption("LED", "LED headlamps"));
        yield return new Commands.Variants.SetConfiguration(new VariantConfiguration("Premium") { OptionCodes = ["LED"] });
        yield return new Commands.Devices.AddDevice(NewDevice(Relay, "K3", TestParts.Relay.Id) with { Location = "engine_bay" });
        yield return new Commands.Devices.AddDevice(NewDevice(Lamp1, "E1", TestParts.Lamp.Id) with { Location = "front_L" });
        yield return new Commands.Devices.AddDevice(NewDevice(Lamp2, "E2", TestParts.Lamp.Id) with { Location = "front_R", VariantExpr = "LED" });
        yield return new Commands.Devices.AddDevice(NewSplice(Splice, "SP1", 3));
        yield return new Commands.Devices.AddDevice(NewGround(Ground, "GP1", 2));
        yield return new Commands.Devices.AddDevice(NewDevice(Ecu, "A1", TestParts.Ecu.Id) with { Location = "dash" });
        yield return new Commands.Wires.AddWire(NewWire(1, "1001", Pin(Relay, "P", "87"), Pin(Lamp1, "X1", "1")));
    }
}
