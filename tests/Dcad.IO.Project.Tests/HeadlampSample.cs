// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Harnesses;
using Dcad.Core.Commands.Project;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Variants;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.IO.Project.Tests;

/// <summary>
/// M2-T6: the headlamp sample (battery, fuse box with fuse and relay, switch, two lamps, splice, ground point drawn on
/// both sheets, inline connector, 14 wires, 2 sheets, 2 harnesses with topology), built only through commands.
/// Saved as <c>samples/headlamp.dcad</c>, the golden input for later milestones.
/// </summary>
internal static class HeadlampSample
{
    public static readonly DateTimeOffset Created = new(2026, 10, 18, 0, 0, 0, TimeSpan.Zero);

    private const int Battery = 1;
    private const int FuseBox = 2;
    private const int Fuse = 3;
    private const int Relay = 4;
    private const int Switch = 5;
    private const int LampLeft = 6;
    private const int LampRight = 7;
    private const int Splice = 8;
    private const int Ground = 9;
    private const int Inline = 10;

    private static readonly PartId Wire05 = PartId.Parse("generic/flry-b-0.5");
    private static readonly PartId Wire10 = PartId.Parse("generic/flry-b-1.0");
    private static readonly PartId Wire15 = PartId.Parse("generic/flry-b-1.5");
    private static readonly PartId Wire25 = PartId.Parse("generic/flry-b-2.5");

    public static ProjectDocument Build(IPartCatalog library)
    {
        var context = new CommandContext(library);
        var doc = ProjectDocument.Create("Headlamp circuit (sample)", Created);

        Run(new UpdateMeta(doc.Meta with { Description = "Low beam with relay, switch on the dash and an inline connector.", Author = "dcad contributors" }));
        Run(new AddOption(new VariantOption("LED", "LED headlamps")));
        Run(new SetConfiguration(new VariantConfiguration("Base")));
        Run(new SetConfiguration(new VariantConfiguration("Premium") { OptionCodes = ["LED"] }));

        Run(new AddHarness(new Harness { Id = H(1), Tag = "W1", Name = "Front harness", PartNumber = "DEMO-W1", TopologyId = Tp(1) }));
        Run(new AddHarness(new Harness { Id = H(2), Tag = "W2", Name = "Dash harness", PartNumber = "DEMO-W2", TopologyId = Tp(2) }));
        foreach (var code in new[] { "engine_bay", "front_L", "front_R", "battery_box" })
        {
            Run(new UpdateLocation(doc.Locations[code] with { HarnessId = H(1) }));
        }

        Run(new UpdateLocation(doc.Locations["dash"] with { HarnessId = H(2) }));

        Run(new AddDevice(Device(Battery, "G1", "generic/battery-12v-60ah", "Battery", "battery_box")));
        Run(new AddDevice(Device(FuseBox, "A1", "generic/fuse-relay-box-small", "Front fuse and relay box", "engine_bay")));
        Run(new AddDevice(Device(Fuse, "F1", "generic/fuse-ato-10a", "Headlamp fuse", "engine_bay") with { ParentId = D(FuseBox) }));
        Run(new AddDevice(Device(Relay, "K1", "generic/micro-relay-5pin", "Headlamp relay", "engine_bay") with { ParentId = D(FuseBox) }));
        Run(new AddDevice(Device(Switch, "S1", "generic/switch-headlamp", "Headlamp switch", "dash")));
        Run(new AddDevice(Device(LampLeft, "E1", "generic/lamp-h7-12v-55w", "Headlamp left", "front_L")));
        Run(new AddDevice(Device(LampRight, "E2", "generic/lamp-h7-12v-55w", "Headlamp right", "front_R")));
        // ADR 0023 §3: splice, ground point and inline connector are devices with no part, made of their functions.
        Run(new AddDevice(ConnectionDevices.New(D(Splice), "SP1", FunctionTypes.Splice, 3) with { Description = "Headlamp splice", Location = "engine_bay" }));
        var ground = ConnectionDevices.New(D(Ground), "GP1", FunctionTypes.GroundPoint, 1) with { Description = "Body ground front", Location = "engine_bay" };
        Run(new AddDevice(ground with { Functions = ground.Functions.SetItem("2", ConnectionDevices.Place(ground, FunctionTypes.GroundPoint, 1)) }));
        Run(new AddDevice(ConnectionDevices.Inline(D(Inline), "X10", 2) with { Description = "Inline front/dash" }));

        Run(new AddWire(Wire(1, "1001", Pin(Battery, "POS", "1"), Pin(FuseBox, "BAT", "1"), 6, "RD", null)));
        Run(new AddWire(Wire(2, "1002", Pin(FuseBox, "BAT", "1"), Pin(Fuse, "P", "1"), 2.5, "RD", Wire25)));
        Run(new AddWire(Wire(3, "1003", Pin(Fuse, "P", "2"), Pin(Relay, "P", "30"), 2.5, "RD", Wire25)));
        Run(new AddWire(Wire(4, "1004", Pin(Fuse, "P", "2"), Pin(Inline, "M", "1"), 0.5, "RD", Wire05)));
        Run(new AddWire(Wire(5, "1005", Pin(Inline, "F", "1"), Pin(Switch, "X1", "1"), 0.5, "RD", Wire05)));
        Run(new AddWire(Wire(6, "1006", Pin(Switch, "X1", "2"), Pin(Inline, "F", "2"), 0.5, "YE", Wire05) with { SignalName = "HEADLAMP_REQ" }));
        Run(new AddWire(Wire(7, "1007", Pin(Inline, "M", "2"), Pin(Relay, "P", "86"), 0.5, "YE", Wire05) with { SignalName = "HEADLAMP_REQ" }));
        Run(new AddWire(Wire(8, "1008", Pin(Relay, "P", "85"), Pin(Ground, "P", "1"), 0.5, "BN", Wire05)));
        Run(new AddWire(Wire(9, "1009", Pin(Relay, "P", "87"), Pin(Splice, "P", "1"), 1.5, "YE", Wire15) with { SignalName = "HEADLAMP" }));
        Run(new AddWire(Wire(10, "1010", Pin(Splice, "P", "2"), Pin(LampLeft, "X1", "1"), 1, "YE", Wire10) with { SignalName = "HEADLAMP" }));
        Run(new AddWire(Wire(11, "1011", Pin(Splice, "P", "3"), Pin(LampRight, "X1", "1"), 1, "YE", Wire10) with { SignalName = "HEADLAMP" }));
        Run(new AddWire(Wire(12, "1012", Pin(LampLeft, "X1", "2"), Pin(Ground, "P", "2"), 1, "BN", Wire10)));
        Run(new AddWire(Wire(13, "1013", Pin(LampRight, "X1", "2"), Pin(Ground, "P", "2"), 1, "BN", Wire10)));
        Run(new AddWire(Wire(14, "1014", Pin(Battery, "NEG", "1"), Pin(Ground, "P", "1"), 6, "BN", null)));

        // Harness W1 (front) and W2 (dash); segment lengths are real bundle lengths in mm.
        (int Node, string Name, NodeKind Kind, double X, double Y)[] front =
        [
            (1, "Battery", NodeKind.Connector, 0, 0), (2, "Fuse box", NodeKind.Connector, 300, 0), (3, "Branch", NodeKind.Branch, 600, 0),
            (4, "Headlamp left", NodeKind.Connector, 900, -200), (5, "Headlamp right", NodeKind.Connector, 900, 200),
            (6, "Ground front", NodeKind.Ground, 300, 150), (7, "Inline X10", NodeKind.Connector, 300, -150), (8, "Splice SP1", NodeKind.Splice, 650, 0),
        ];
        foreach (var n in front)
        {
            Run(new AddNode(Tp(1), new TopologyNode { Id = N(n.Node), Name = n.Name, Kind = n.Kind, Position = new(n.X, n.Y) }));
        }

        foreach (var (segment, a, b, length) in new[] { (1, 1, 2, 450.0), (2, 2, 3, 600.0), (3, 3, 8, 50.0), (4, 8, 4, 700.0), (5, 8, 5, 900.0), (6, 2, 6, 250.0), (7, 2, 7, 350.0) })
        {
            Run(new AddSegment(Tp(1), new Segment { Id = Sg(segment), NodeA = N(a), NodeB = N(b), LengthMm = length }));
        }

        Run(new AddNode(Tp(2), new TopologyNode { Id = N(9), Name = "Inline X10", Kind = NodeKind.Connector, Position = new(0, 0) }));
        Run(new AddNode(Tp(2), new TopologyNode { Id = N(10), Name = "Switch", Kind = NodeKind.Connector, Position = new(500, 0) }));
        Run(new AddSegment(Tp(2), new Segment { Id = Sg(8), NodeA = N(9), NodeB = N(10), LengthMm = 650 }));

        (int Device, string Port, int Harness, int Node)[] placements =
        [
            (Battery, "POS", 1, 1), (Battery, "NEG", 1, 1), (FuseBox, "BAT", 1, 2), (Fuse, "P", 1, 2), (Relay, "P", 1, 2),
            (LampLeft, "X1", 1, 4), (LampRight, "X1", 1, 5), (Ground, "P", 1, 6), (Inline, "M", 1, 7), (Splice, "P", 1, 8),
            (Inline, "F", 2, 9), (Switch, "X1", 2, 10),
        ];
        foreach (var p in placements)
        {
            var connector = new DevicePortRef(D(p.Device), p.Port);
            Run(new AssignConnectorToHarness(connector, H(p.Harness)));
            Run(new PlaceConnectorOnNode(connector, N(p.Node)));
        }

        // Sheet 1: supply, fuse, relay and switch. Sheet 2: splice, lamps and ground.
        Run(new AddSheet(new Sheet { Id = S(1), Number = 1, Title = "Supply and relay", PlotFrameId = PlotFrameDefaults.A3LandscapeId }));
        Run(new AddSheet(new Sheet { Id = S(2), Number = 2, Title = "Headlamps", PlotFrameId = PlotFrameDefaults.A3LandscapeId }));
        Symbol(1, 1, Battery, "symbol", 40, 120);
        Symbol(1, 2, Fuse, "fuse", 100, 120);
        Symbol(1, 3, Relay, "contact", 180, 140);
        Symbol(1, 4, Relay, "coil", 180, 80);
        Symbol(1, 5, Switch, null, 300, 80);
        Symbol(1, 6, Ground, "1", 180, 30);
        Symbol(2, 7, Splice, "1", 80, 150);
        Symbol(2, 8, LampLeft, "lamp", 200, 200);
        Symbol(2, 9, LampRight, "lamp", 200, 100);
        Symbol(2, 10, Ground, "2", 320, 150);

        Graphic(1, 1, 3, PinAnchor(2, "P", "2"), PinAnchor(3, "P", "30"));
        Graphic(1, 2, 8, PinAnchor(4, "P", "85"), PinAnchor(6, "P", "1"));
        Graphic(1, 3, 9, PinAnchor(3, "P", "87"), new OffSheetAnchor(new(380, 150), Direction.Right));
        Graphic(2, 4, 9, new OffSheetAnchor(new(20, 150), Direction.Left), PinAnchor(7, "P", "1"));
        Graphic(2, 5, 10, PinAnchor(7, "P", "2"), PinAnchor(8, "X1", "1"));
        Graphic(2, 6, 11, PinAnchor(7, "P", "3"), PinAnchor(9, "X1", "1"));
        Graphic(2, 7, 12, PinAnchor(8, "X1", "2"), PinAnchor(10, "P", "2"));
        Graphic(2, 8, 13, PinAnchor(9, "X1", "2"), PinAnchor(10, "P", "2"));
        Run(new AddLabel(S(2), new SignalLabel { Id = new SignalLabelId(G(11, 1)), SignalName = "HEADLAMP", Position = new(50, 155), AttachedWireId = W(9) }));
        Run(new AddText(S(1), new TextNote { Id = new TextNoteId(G(12, 1)), Text = "Relay K1 and fuse F1 sit in fuse box A1.", Position = new(20, 20) }));
        Run(new AddRevision(new Revision("A", Created, "dcad contributors", "First issue") { ReleasedHarnessIds = [H(1), H(2)] }));
        return doc;

        void Run(IDocumentCommand command)
        {
            var result = command.Apply(doc, context);
            Assert.True(result.Succeeded, $"{command.Description}: {result}");
            doc = result.Document;
        }

        void Symbol(int sheet, int n, int device, string? symbol, double x, double y) =>
            Run(new PlaceSymbol(S(sheet), new SymbolInstance { Id = Sym(n), DeviceId = D(device), Function = symbol, Position = new(x, y) }));

        void Graphic(int sheet, int n, int wire, GraphicAnchor start, GraphicAnchor end) =>
            Run(new AddWireGraphic(S(sheet), new WireGraphic { Id = new WireGraphicId(G(4, n)), WireId = W(wire), Start = start, End = end }));

        static PinGraphicAnchor PinAnchor(int symbol, string port, string pin) => new(Sym(symbol), new LocalPinRef(port, pin));
    }

    private static Device Device(int n, string tag, string part, string description, string? location = null) =>
        new() { Id = D(n), Tag = tag, Parts = DeviceParts.Only(PartId.Parse(part)), Description = description, Location = location };

    private static Wire Wire(int n, string number, PinRef a, PinRef b, double csa, string color, PartId? type) =>
        new() { Id = W(n), Number = number, A = a, B = b, CsaMm2 = csa, Color = color, WireTypePartId = type };

    private static PinRef Pin(int device, string port, string pin) => new(D(device), port, pin);

    /// <summary>Readable, stable ids: the kind in the second group, the number in the last.</summary>
    private static Guid G(int kind, int n) => Guid.Parse($"0192f7c4-{kind:D4}-7000-8000-{n:D12}");

    private static DeviceId D(int n) => new(G(1, n));

    private static WireId W(int n) => new(G(2, n));

    private static SheetId S(int n) => new(G(3, n));

    private static SymbolInstanceId Sym(int n) => new(G(5, n));

    private static HarnessId H(int n) => new(G(6, n));

    private static TopologyId Tp(int n) => new(G(7, n));

    private static NodeId N(int n) => new(G(8, n));

    private static SegmentId Sg(int n) => new(G(9, n));
}
