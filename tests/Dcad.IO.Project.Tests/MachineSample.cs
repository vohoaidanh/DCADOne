// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Project;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.IO.Project.Tests;

/// <summary>
/// The trial drawing of S2c: a 24 V off-highway machine drawn only with the reference parts (<c>library/parts/ref</c>),
/// built only through commands and saved as <c>samples/machine-24v.dcad</c>. It uses what S2c built: relays drawn in
/// pieces on several pages (contact images and cross-references), a two-contact emergency stop and a safety relay, an
/// alternator with function pins, and a 50-pin controller drawn with I/O symbols bound to its channels (ADR 0021).
/// </summary>
internal static class MachineSample
{
    public static readonly DateTimeOffset Created = new(2026, 11, 14, 0, 0, 0, TimeSpan.Zero);

    private const int Battery = 1, MainSwitch = 2, MainFuse = 3, Alternator = 4, Starter = 5, Ignition = 6, StartRelay = 7;
    private const int Breaker = 8, SafetyFuse = 9, LightFuse = 10, Controller = 11, LightSwitch = 12, Pressure = 13;
    private const int ValveUp = 14, ValveDown = 15, LightFront = 16, LightRear = 17, BeaconRelay = 18, Beacon = 19, Horn = 20;
    private const int EStop = 21, SafetyRelay = 22, Ground = 23;

    private static readonly SymbolRef IoPower = SymbolRef.Parse("dcad.iec/io-power");
    private static readonly SymbolRef IoDi = SymbolRef.Parse("dcad.iec/io-in-di");
    private static readonly SymbolRef IoAi = SymbolRef.Parse("dcad.iec/io-in-ai");
    private static readonly SymbolRef IoSupply = SymbolRef.Parse("dcad.iec/io-supply");
    private static readonly SymbolRef IoHs = SymbolRef.Parse("dcad.iec/io-out-hs");
    private static readonly SymbolRef IoLs = SymbolRef.Parse("dcad.iec/io-out-ls");

    public static ProjectDocument Build(IPartCatalog library)
    {
        var context = new CommandContext(library);
        var doc = ProjectDocument.Create("Machine 24 V (trial drawing)", Created);
        var drawn = new Dictionary<PinRef, (int Sheet, int Symbol)>();
        var graphics = 0;

        Run(new UpdateMeta(doc.Meta with { Description = "Off-highway machine, 24 V: starting, controller, hydraulics, lights, safety.", Author = "dcad contributors" }));

        Run(new AddDevice(Device(Battery, "G1", "ref/battery-24v-180ah", "Batteries 2 x 12 V")));
        Run(new AddDevice(Device(MainSwitch, "S1", "ref/battery-switch-300a", "Battery main switch")));
        Run(new AddDevice(Device(MainFuse, "F1", "ref/fusible-link-mega-200a", "Main fuse")));
        Run(new AddDevice(Device(Alternator, "G2", "ref/alternator-28v-80a-dplus", "Alternator")));
        Run(new AddDevice(Device(Starter, "M1", "ref/starter-24v-5.5kw", "Starter")));
        Run(new AddDevice(Device(Ignition, "S2", "ref/switch-ignition-4pos", "Ignition switch")));
        Run(new AddDevice(Device(StartRelay, "K1", "ref/relay-micro-24v-co-10a", "Start relay")));
        Run(new AddDevice(Device(Breaker, "F2", "ref/circuit-breaker-30a", "Controller supply")));
        Run(new AddDevice(Device(SafetyFuse, "F3", "generic/fuse-ato-10a", "Safety circuit")));
        Run(new AddDevice(Device(LightFuse, "F4", "ref/fuse-maxi-60a", "Lights and beacon")));
        Run(new AddDevice(Device(Controller, "A1", "ref/controller-mobile-50", "Machine controller")));
        Run(new AddDevice(Device(LightSwitch, "S3", "ref/switch-rocker-spst-20a", "Work light switch")));
        Run(new AddDevice(Device(Pressure, "B1", "ref/sensor-pressure-0-5v", "Hydraulic pressure")));
        Run(new AddDevice(Device(ValveUp, "Y1", "ref/solenoid-valve-24v-1.5a", "Boom up")));
        Run(new AddDevice(Device(ValveDown, "Y2", "ref/solenoid-valve-24v-1.5a", "Boom down")));
        Run(new AddDevice(Device(LightFront, "E1", "ref/worklight-led-24v-30w", "Work light front")));
        Run(new AddDevice(Device(LightRear, "E2", "ref/worklight-led-24v-30w", "Work light rear")));
        Run(new AddDevice(Device(BeaconRelay, "K2", "ref/relay-mini-24v-no-30a", "Beacon relay")));
        Run(new AddDevice(Device(Beacon, "E3", "ref/beacon-led-24v", "Beacon")));
        Run(new AddDevice(Device(Horn, "H1", "ref/horn-24v-510hz", "Horn")));
        Run(new AddDevice(Device(EStop, "S4", "ref/emergency-stop-2nc", "Emergency stop")));
        Run(new AddDevice(Device(SafetyRelay, "K3", "generic/safety-relay-2ch", "Safety relay")));
        Run(new AddDevice(Device(Ground, "GP1", BuiltInParts.GroundPoint.Value, "Chassis ground") with { DynamicPinCount = 12 }));

        Page(1, "Power supply and starting");
        Page(2, "Controller");
        Page(3, "Hydraulics and work lights");
        Page(4, "Safety and signalling");

        // Page 1: battery, main switch and fuse, alternator, starter with its start relay K1 (coil and contact).
        Role(1, 1, Battery, "symbol", 30, 200);
        Role(1, 2, MainSwitch, "symbol", 70, 230);
        Role(1, 3, MainFuse, "symbol", 120, 230);
        Role(1, 4, Alternator, "symbol", 60, 120);
        Role(1, 5, Starter, "symbol", 300, 200);
        Role(1, 6, Ignition, "symbol", 160, 120);
        Role(1, 7, StartRelay, "coil", 240, 90);
        Role(1, 8, StartRelay, "contact", 250, 160);
        Role(1, 9, Breaker, "symbol", 160, 230);
        Subset(1, 10, Ground, 30, 40, "1", "2", "3");

        // Page 2: the controller as I/O symbols bound to its channels, its inputs, and the safety contact K3 13-14.
        Bound(2, 11, Controller, IoPower, 60, 220, ("L+", "X1", "1"), ("M", "X1", "3"));
        Bound(2, 12, Controller, IoPower, 110, 220, ("L+", "X1", "2"), ("M", "X1", "4"));
        Role(2, 13, SafetyRelay, "safe-1", 110, 260);
        Bound(2, 14, Controller, IoDi, 200, 200, ("I", "X1", "5"));
        Bound(2, 15, Controller, IoDi, 200, 160, ("I", "X1", "27"));
        Role(2, 16, LightSwitch, "symbol", 150, 160);
        Bound(2, 17, Controller, IoAi, 200, 100, ("I", "X2", "1"));
        Bound(2, 18, Controller, IoSupply, 330, 60, ("V", "X2", "9"), ("G", "X2", "11"));
        Role(2, 19, Pressure, "symbol", 120, 90);
        Subset(2, 20, Ground, 80, 160, "4", "5");

        // Page 3: high-side outputs to the valves and work lights; K2's coil on a low-side output.
        Bound(3, 21, Controller, IoHs, 60, 220, ("Q", "X1", "6"));
        Bound(3, 22, Controller, IoHs, 60, 180, ("Q", "X1", "7"));
        Bound(3, 23, Controller, IoHs, 60, 140, ("Q", "X1", "8"));
        Bound(3, 24, Controller, IoHs, 60, 100, ("Q", "X1", "9"));
        Role(3, 25, ValveUp, "symbol", 120, 220);
        Role(3, 26, ValveDown, "symbol", 120, 180);
        Role(3, 27, LightFront, "symbol", 120, 140);
        Role(3, 28, LightRear, "symbol", 120, 100);
        Bound(3, 29, Controller, IoLs, 230, 260, ("Q", "X1", "18"));
        Role(3, 30, BeaconRelay, "coil", 330, 260);
        Subset(3, 31, Ground, 200, 40, "6", "7", "8", "9");

        // Page 4: emergency stop into the safety relay, the beacon on K2's contact, the horn on a high-side output.
        Role(4, 32, SafetyFuse, "symbol", 40, 240);
        Role(4, 33, LightFuse, "symbol", 40, 120);
        Role(4, 34, SafetyRelay, "supply", 100, 240);
        Role(4, 35, EStop, "contact-1", 180, 240);
        Role(4, 36, EStop, "contact-2", 240, 240);
        Role(4, 37, SafetyRelay, "input-1", 180, 180);
        Role(4, 38, SafetyRelay, "input-2", 240, 180);
        Role(4, 39, BeaconRelay, "contact", 100, 120);
        Role(4, 40, Beacon, "symbol", 160, 120);
        Bound(4, 41, Controller, IoHs, 260, 120, ("Q", "X1", "10"));
        Role(4, 42, Horn, "symbol", 320, 120);
        Subset(4, 43, Ground, 200, 40, "10", "11", "12");

        var wire = 0;
        void Connect(string number, PinRef a, PinRef b, double csa, string color, string? signal = null)
        {
            wire++;
            Run(new AddWire(new Wire { Id = W(wire), Number = number, A = a, B = b, CsaMm2 = csa, Color = color, SignalName = signal }));
            var (sheetA, symbolA) = drawn[a];
            var (sheetB, symbolB) = drawn[b];
            if (sheetA == sheetB)
            {
                Graphic(sheetA, wire, new PinGraphicAnchor(Sym(symbolA), a.Local), new PinGraphicAnchor(Sym(symbolB), b.Local));
            }
            else
            {
                // A wire across pages: drawn on both, each end leaving through an off-sheet arrow (cross-referenced).
                var y = 20 + (wire * 5 % 250);
                Graphic(sheetA, wire, new PinGraphicAnchor(Sym(symbolA), a.Local), new OffSheetAnchor(new(400, y), Direction.Right));
                Graphic(sheetB, wire, new OffSheetAnchor(new(15, y), Direction.Left), new PinGraphicAnchor(Sym(symbolB), b.Local));
            }
        }

        // Power and starting (page 1).
        Connect("1", Pin(Battery, "POS", "1"), Pin(MainSwitch, "P", "1"), 70, "RD");
        Connect("2", Pin(MainSwitch, "P", "2"), Pin(MainFuse, "P", "1"), 70, "RD");
        Connect("3", Pin(MainFuse, "P", "2"), Pin(Starter, "P", "30"), 70, "RD", "BAT+");
        Connect("4", Pin(Alternator, "B", "B+"), Pin(MainFuse, "P", "2"), 16, "RD", "BAT+");
        Connect("5", Pin(Battery, "NEG", "1"), Pin(Ground, "P", "1"), 70, "BN");
        Connect("6", Pin(MainFuse, "P", "2"), Pin(Breaker, "P", "1"), 6, "RD", "BAT+");
        Connect("7", Pin(MainFuse, "P", "2"), Pin(Ignition, "P", "30"), 2.5, "RD", "BAT+");
        Connect("8", Pin(Ignition, "P", "50"), Pin(StartRelay, "P", "86"), 1, "YE", "START_REQ");
        Connect("9", Pin(StartRelay, "P", "85"), Pin(Ground, "P", "2"), 1, "BN");
        Connect("10", Pin(MainFuse, "P", "2"), Pin(StartRelay, "P", "30"), 4, "RD", "BAT+");
        Connect("11", Pin(StartRelay, "P", "87"), Pin(Starter, "S", "50"), 4, "YE", "START");
        Connect("12", Pin(Starter, "P", "31"), Pin(Ground, "P", "3"), 70, "BN");

        // Controller supply through the safety relay; inputs (page 1 to 2).
        Connect("20", Pin(Breaker, "P", "2"), Pin(Controller, "X1", "1"), 2.5, "RD", "ECU+");
        Connect("21", Pin(Breaker, "P", "2"), Pin(SafetyRelay, "P", "13"), 2.5, "RD", "ECU+");
        Connect("22", Pin(SafetyRelay, "P", "14"), Pin(Controller, "X1", "2"), 2.5, "RD", "ACT+");
        Connect("23", Pin(Controller, "X1", "3"), Pin(Ground, "P", "4"), 2.5, "BN");
        Connect("24", Pin(Controller, "X1", "4"), Pin(Ground, "P", "5"), 2.5, "BN");
        Connect("25", Pin(Ignition, "P", "15"), Pin(Controller, "X1", "5"), 0.75, "GN", "KL15");
        Connect("26", Pin(Breaker, "P", "2"), Pin(LightSwitch, "X1", "1"), 0.75, "RD", "ECU+");
        Connect("27", Pin(LightSwitch, "X1", "2"), Pin(Controller, "X1", "27"), 0.75, "WH", "WORKLIGHT_REQ");
        Connect("28", Pin(Controller, "X2", "9"), Pin(Pressure, "X1", "1"), 0.5, "OG", "SUP5V");
        Connect("29", Pin(Pressure, "X1", "2"), Pin(Controller, "X2", "1"), 0.5, "VT", "PRESSURE");
        Connect("30", Pin(Pressure, "X1", "3"), Pin(Controller, "X2", "11"), 0.5, "BU", "SGND");

        // Outputs (page 3).
        Connect("40", Pin(Controller, "X1", "6"), Pin(ValveUp, "X1", "1"), 1, "GY", "BOOM_UP");
        Connect("41", Pin(Controller, "X1", "7"), Pin(ValveDown, "X1", "1"), 1, "GY", "BOOM_DOWN");
        Connect("42", Pin(Controller, "X1", "8"), Pin(LightFront, "X1", "1"), 1.5, "WH", "WORKLIGHT_F");
        Connect("43", Pin(Controller, "X1", "9"), Pin(LightRear, "X1", "1"), 1.5, "WH", "WORKLIGHT_R");
        Connect("44", Pin(ValveUp, "X1", "2"), Pin(Ground, "P", "6"), 1, "BN");
        Connect("45", Pin(ValveDown, "X1", "2"), Pin(Ground, "P", "7"), 1, "BN");
        Connect("46", Pin(LightFront, "X1", "2"), Pin(Ground, "P", "8"), 1.5, "BN");
        Connect("47", Pin(LightRear, "X1", "2"), Pin(Ground, "P", "9"), 1.5, "BN");
        Connect("48", Pin(LightFuse, "P", "2"), Pin(BeaconRelay, "P", "86"), 0.75, "RD", "LIGHT+");
        Connect("49", Pin(BeaconRelay, "P", "85"), Pin(Controller, "X1", "18"), 0.75, "PK", "BEACON_ON");

        // Safety and signalling (page 4).
        Connect("60", Pin(MainFuse, "P", "2"), Pin(SafetyFuse, "P", "1"), 1.5, "RD", "BAT+");
        Connect("61", Pin(MainFuse, "P", "2"), Pin(LightFuse, "P", "1"), 6, "RD", "BAT+");
        Connect("62", Pin(SafetyFuse, "P", "2"), Pin(SafetyRelay, "P", "A1"), 1, "RD", "SAFETY+");
        Connect("63", Pin(SafetyRelay, "P", "A2"), Pin(Ground, "P", "10"), 1, "BN");
        Connect("64", Pin(SafetyRelay, "P", "S11"), Pin(EStop, "X1", "11"), 0.75, "YE", "ESTOP_CH1");
        Connect("65", Pin(EStop, "X1", "12"), Pin(SafetyRelay, "P", "S12"), 0.75, "YE", "ESTOP_CH1");
        Connect("66", Pin(SafetyRelay, "P", "S21"), Pin(EStop, "X1", "21"), 0.75, "GN", "ESTOP_CH2");
        Connect("67", Pin(EStop, "X1", "22"), Pin(SafetyRelay, "P", "S22"), 0.75, "GN", "ESTOP_CH2");
        Connect("68", Pin(LightFuse, "P", "2"), Pin(BeaconRelay, "P", "30"), 1.5, "RD", "LIGHT+");
        Connect("69", Pin(BeaconRelay, "P", "87"), Pin(Beacon, "X1", "1"), 1, "OG", "BEACON");
        Connect("70", Pin(Beacon, "X1", "2"), Pin(Ground, "P", "11"), 1, "BN");
        Connect("71", Pin(Controller, "X1", "10"), Pin(Horn, "P", "1"), 1, "VT", "HORN");
        Connect("72", Pin(Horn, "P", "2"), Pin(Ground, "P", "12"), 1, "BN");

        Run(new AddText(S(4), new TextNote { Id = new TextNoteId(G(12, 1)), Text = "K3: emergency stop S4 opens both channels; safe contact 13-14 cuts the actuator supply of A1 (page 2).", Position = new(20, 20) }));
        return doc;

        void Run(IDocumentCommand command)
        {
            var result = command.Apply(doc, context);
            Assert.True(result.Succeeded, $"{command.Description}: {result}");
            doc = result.Document;
        }

        void Page(int n, string title) =>
            Run(new AddSheet(new Sheet { Id = S(n), Number = n, Title = title, TemplateId = SheetTemplateDefaults.A3LandscapeId }));

        void Note(int sheet, int symbol)
        {
            var placed = doc.Sheets[S(sheet)].Symbols[Sym(symbol)];
            var device = doc.Devices[placed.DeviceId];
            Assert.True(PartResolver.TryResolve(doc, library, device.PartId, out var part));
            foreach (var pin in SymbolResolver.ShownPins(doc, library, part, device, placed))
            {
                drawn.TryAdd(new PinRef(device.Id, pin.Port, pin.Pin), (sheet, symbol));
            }
        }

        void Role(int sheet, int n, int device, string role, double x, double y)
        {
            Run(new PlaceSymbol(S(sheet), new SymbolInstance { Id = Sym(n), DeviceId = D(device), SymbolId = role, Position = new(x, y) }));
            Note(sheet, n);
        }

        void Subset(int sheet, int n, int device, double x, double y, params string[] pins)
        {
            Run(new PlaceSymbol(S(sheet), new SymbolInstance { Id = Sym(n), DeviceId = D(device), PinSubset = [.. pins.Select(p => new LocalPinRef("P", p))], Position = new(x, y) }));
            Note(sheet, n);
        }

        void Bound(int sheet, int n, int device, SymbolRef symbol, double x, double y, params (string SymbolPin, string Port, string Pin)[] binding)
        {
            Run(new PlaceSymbol(S(sheet), new SymbolInstance
            {
                Id = Sym(n),
                DeviceId = D(device),
                Library = symbol,
                Binding = ValueDictionary.Create(binding.Select(b => new KeyValuePair<string, LocalPinRef>(b.SymbolPin, new LocalPinRef(b.Port, b.Pin)))),
                Position = new(x, y),
            }));
            Note(sheet, n);
        }

        void Graphic(int sheet, int wireNumber, GraphicAnchor start, GraphicAnchor end) =>
            Run(new AddWireGraphic(S(sheet), new WireGraphic { Id = new WireGraphicId(G(4, ++graphics)), WireId = W(wireNumber), Start = start, End = end }));
    }

    private static Device Device(int n, string tag, string part, string description) =>
        new() { Id = D(n), Tag = tag, PartId = PartId.Parse(part), Description = description };

    private static PinRef Pin(int device, string port, string pin) => new(D(device), port, pin);

    /// <summary>Readable, stable ids: the kind in the second group, the number in the last (a different prefix from the headlamp).</summary>
    private static Guid G(int kind, int n) => Guid.Parse($"0192f7c5-{kind:D4}-7000-8000-{n:D12}");

    private static DeviceId D(int n) => new(G(1, n));

    private static WireId W(int n) => new(G(2, n));

    private static SheetId S(int n) => new(G(3, n));

    private static SymbolInstanceId Sym(int n) => new(G(5, n));
}
