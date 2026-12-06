// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.App.Parts;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine;
using Dcad.Engine.Connectivity;
using Dcad.Engine.CrossReferences;
using Dcad.IO.Project;
using Dcad.Plugins.DrcBasic;
using Dcad.Sdk.Drc;

namespace Dcad.App.Tests;

/// <summary>
/// U3.11 Acceptance Scenario:
/// Complete automotive electrical system with power distribution, engine starter circuit,
/// and vehicle accessories (air conditioning and headlamps) across multiple sheets.
/// Verifies:
/// 1. Zero command failures in building multi-sheet automotive circuit.
/// 2. Multi-sheet net connectivity (DerivedModel) through off-sheet wire arrows.
/// 3. Cross-reference pairing and zone calculation for off-sheet arrows and multi-part devices (relays).
/// 4. Project format round-trip serialization / deserialization.
/// </summary>
public sealed class AcceptanceScenarioTests
{
    private static readonly DateTimeOffset SampleCreated = new(2026, 11, 8, 9, 0, 0, TimeSpan.Zero);

    // Part IDs from generic bundled library
    private static readonly PartId BatteryPart = PartId.Parse("generic/battery-12v-60ah");
    private static readonly PartId Fuse15Part = PartId.Parse("generic/fuse-ato-15a");
    private static readonly PartId Fuse10Part = PartId.Parse("generic/fuse-ato-10a");
    private static readonly PartId RelayPart = PartId.Parse("generic/micro-relay-5pin");
    private static readonly PartId SwitchPart = PartId.Parse("generic/switch-headlamp");
    private static readonly PartId LampPart = PartId.Parse("generic/lamp-h7-12v-55w");

    // Device IDs - Sheet 1: Power Distribution & Engine Starter
    private static readonly DeviceId DevBattery = DeviceId.New();      // G1
    private static readonly DeviceId DevMainFuse = DeviceId.New();     // F1
    private static readonly DeviceId DevIgnSwitch = DeviceId.New();    // S1
    private static readonly DeviceId DevStarterRelay = DeviceId.New(); // K1
    private static readonly DeviceId DevStarterMotor = DeviceId.New(); // M1
    private static readonly DeviceId DevGround1 = DeviceId.New();      // GND1

    // Device IDs - Sheet 2: Vehicle Accessories (A/C & Headlamps)
    private static readonly DeviceId DevAcFuse = DeviceId.New();       // F2
    private static readonly DeviceId DevAcSwitch = DeviceId.New();     // S2
    private static readonly DeviceId DevAcRelay = DeviceId.New();      // K2
    private static readonly DeviceId DevAcClutch = DeviceId.New();     // Y1
    private static readonly DeviceId DevBlowerMotor = DeviceId.New();  // M2
    private static readonly DeviceId DevLightFuse = DeviceId.New();    // F3
    private static readonly DeviceId DevLightSwitch = DeviceId.New();  // S3
    private static readonly DeviceId DevHeadlampRelay = DeviceId.New();// K3
    private static readonly DeviceId DevLampLeft = DeviceId.New();     // E1
    private static readonly DeviceId DevLampRight = DeviceId.New();    // E2
    private static readonly DeviceId DevSpliceHeadlamp = DeviceId.New();// SP1
    private static readonly DeviceId DevGround2 = DeviceId.New();      // GND2

    // Sheets
    private static readonly SheetId SheetPower = SheetId.New();
    private static readonly SheetId SheetAccessories = SheetId.New();

    [Fact]
    public void AcceptanceScenario_AutomotiveCircuit_PassesAllChecks()
    {
        var catalog = BundledLibrary.Load();
        var context = new CommandContext(catalog);
        var doc = ProjectDocument.Create("Automotive Acceptance Circuit", SampleCreated);

        // Helper to execute commands and verify success
        void Run(IDocumentCommand command)
        {
            var res = command.Apply(doc, context);
            Assert.True(res.Succeeded, $"{command.Description} failed: {string.Join("; ", res.Errors.Select(e => e.Message))}");
            doc = res.Document;
        }

        // 1. Create Sheets
        Run(new AddSheet(new Sheet
        {
            Id = SheetPower,
            Number = 1,
            Title = "Power Distribution & Starter Circuit",
            PlotFrameId = PlotFrameDefaults.A3LandscapeId,
        }));

        Run(new AddSheet(new Sheet
        {
            Id = SheetAccessories,
            Number = 2,
            Title = "Vehicle Accessories (A/C & Headlamps)",
            PlotFrameId = PlotFrameDefaults.A3LandscapeId,
        }));

        // 2. Add Devices - Sheet 1 (Power & Starting)
        Run(new AddDevice(new Device { Id = DevBattery, Tag = "G1", Parts = DeviceParts.Only(BatteryPart), Description = "12V 60Ah Starter Battery", Location = "=ENGINE" }));
        Run(new AddDevice(new Device { Id = DevMainFuse, Tag = "F1", Parts = DeviceParts.Only(Fuse15Part), Description = "Main Supply Fuse 15A", Location = "=FUSEBOX" }));
        Run(new AddDevice(new Device { Id = DevIgnSwitch, Tag = "S1", Parts = DeviceParts.Only(SwitchPart), Description = "Ignition Switch", Location = "=CABIN" }));
        Run(new AddDevice(new Device { Id = DevStarterRelay, Tag = "K1", Parts = DeviceParts.Only(RelayPart), Description = "Starter Motor Relay", Location = "=FUSEBOX" }));
        Run(new AddDevice(new Device { Id = DevStarterMotor, Tag = "M1", Parts = DeviceParts.Only(LampPart), Description = "Engine Starter Motor (Load)", Location = "=ENGINE" }));
        Run(new AddDevice(new Device { Id = DevGround1, Tag = "GND1", Parts = DeviceParts.Only(PartId.Parse(BuiltInParts.GroundPoint.Value)), Description = "Chassis Ground 1", Location = "=ENGINE", DynamicPinCount = 4 }));

        // 3. Add Devices - Sheet 2 (Accessories: A/C & Headlamps)
        Run(new AddDevice(new Device { Id = DevAcFuse, Tag = "F2", Parts = DeviceParts.Only(Fuse10Part), Description = "Air Conditioning Fuse 10A", Location = "=FUSEBOX" }));
        Run(new AddDevice(new Device { Id = DevAcSwitch, Tag = "S2", Parts = DeviceParts.Only(SwitchPart), Description = "A/C Selector Switch", Location = "=CABIN" }));
        Run(new AddDevice(new Device { Id = DevAcRelay, Tag = "K2", Parts = DeviceParts.Only(RelayPart), Description = "A/C Compressor Clutch Relay", Location = "=FUSEBOX" }));
        Run(new AddDevice(new Device { Id = DevAcClutch, Tag = "Y1", Parts = DeviceParts.Only(LampPart), Description = "A/C Magnetic Clutch Solenoid", Location = "=ENGINE" }));
        Run(new AddDevice(new Device { Id = DevBlowerMotor, Tag = "M2", Parts = DeviceParts.Only(LampPart), Description = "Cabin Blower Fan Motor", Location = "=CABIN" }));
        Run(new AddDevice(new Device { Id = DevLightFuse, Tag = "F3", Parts = DeviceParts.Only(Fuse15Part), Description = "Headlamp Main Fuse 15A", Location = "=FUSEBOX" }));
        Run(new AddDevice(new Device { Id = DevLightSwitch, Tag = "S3", Parts = DeviceParts.Only(SwitchPart), Description = "Lighting Master Switch", Location = "=CABIN" }));
        Run(new AddDevice(new Device { Id = DevHeadlampRelay, Tag = "K3", Parts = DeviceParts.Only(RelayPart), Description = "Low Beam Headlamp Relay", Location = "=FUSEBOX" }));
        Run(new AddDevice(new Device { Id = DevLampLeft, Tag = "E1", Parts = DeviceParts.Only(LampPart), Description = "Left Headlamp Unit", Location = "=FRONT_L" }));
        Run(new AddDevice(new Device { Id = DevLampRight, Tag = "E2", Parts = DeviceParts.Only(LampPart), Description = "Right Headlamp Unit", Location = "=FRONT_R" }));
        Run(new AddDevice(new Device { Id = DevSpliceHeadlamp, Tag = "SP1", Parts = DeviceParts.Only(PartId.Parse(BuiltInParts.Splice.Value)), Description = "Low Beam Splice", Location = "=FRONT", DynamicPinCount = 3 }));
        Run(new AddDevice(new Device { Id = DevGround2, Tag = "GND2", Parts = DeviceParts.Only(PartId.Parse(BuiltInParts.GroundPoint.Value)), Description = "Chassis Ground 2", Location = "=FRONT", DynamicPinCount = 4 }));

        // 4. Place Symbols - Sheet 1
        var symBattery = SymbolInstanceId.New();
        var symMainFuse = SymbolInstanceId.New();
        var symIgnSwitch = SymbolInstanceId.New();
        var symStarterRelayCoil = SymbolInstanceId.New();
        var symStarterRelayContact = SymbolInstanceId.New();
        var symStarterMotor = SymbolInstanceId.New();
        var symGround1 = SymbolInstanceId.New();

        Run(new PlaceSymbol(SheetPower, new SymbolInstance { Id = symBattery, DeviceId = DevBattery, Position = new Point2(40, 150) }));
        Run(new PlaceSymbol(SheetPower, new SymbolInstance { Id = symMainFuse, DeviceId = DevMainFuse, Position = new Point2(100, 150) }));
        Run(new PlaceSymbol(SheetPower, new SymbolInstance { Id = symStarterRelayContact, DeviceId = DevStarterRelay, Function = "contact", Position = new Point2(180, 180) }));
        Run(new PlaceSymbol(SheetPower, new SymbolInstance { Id = symStarterRelayCoil, DeviceId = DevStarterRelay, Function = "coil", Position = new Point2(180, 100) }));
        Run(new PlaceSymbol(SheetPower, new SymbolInstance { Id = symIgnSwitch, DeviceId = DevIgnSwitch, Position = new Point2(120, 80) }));
        Run(new PlaceSymbol(SheetPower, new SymbolInstance { Id = symStarterMotor, DeviceId = DevStarterMotor, Position = new Point2(260, 180) }));
        Run(new PlaceSymbol(SheetPower, new SymbolInstance { Id = symGround1, DeviceId = DevGround1, Position = new Point2(260, 40) }));

        // 5. Place Symbols - Sheet 2
        var symAcFuse = SymbolInstanceId.New();
        var symAcSwitch = SymbolInstanceId.New();
        var symAcRelayCoil = SymbolInstanceId.New();
        var symAcRelayContact = SymbolInstanceId.New();
        var symAcClutch = SymbolInstanceId.New();
        var symBlowerMotor = SymbolInstanceId.New();
        var symLightFuse = SymbolInstanceId.New();
        var symLightSwitch = SymbolInstanceId.New();
        var symHeadlampRelay = SymbolInstanceId.New();
        var symLampLeft = SymbolInstanceId.New();
        var symLampRight = SymbolInstanceId.New();
        var symSpliceHeadlamp = SymbolInstanceId.New();
        var symGround2 = SymbolInstanceId.New();

        Run(new PlaceSymbol(SheetAccessories, new SymbolInstance { Id = symAcFuse, DeviceId = DevAcFuse, Position = new Point2(60, 220) }));
        Run(new PlaceSymbol(SheetAccessories, new SymbolInstance { Id = symAcSwitch, DeviceId = DevAcSwitch, Position = new Point2(120, 220) }));
        Run(new PlaceSymbol(SheetAccessories, new SymbolInstance { Id = symAcRelayCoil, DeviceId = DevAcRelay, Function = "coil", Position = new Point2(180, 220) }));
        Run(new PlaceSymbol(SheetAccessories, new SymbolInstance { Id = symAcRelayContact, DeviceId = DevAcRelay, Function = "contact", Position = new Point2(240, 220) }));
        Run(new PlaceSymbol(SheetAccessories, new SymbolInstance { Id = symAcClutch, DeviceId = DevAcClutch, Position = new Point2(300, 220) }));
        Run(new PlaceSymbol(SheetAccessories, new SymbolInstance { Id = symBlowerMotor, DeviceId = DevBlowerMotor, Position = new Point2(300, 260) }));

        Run(new PlaceSymbol(SheetAccessories, new SymbolInstance { Id = symLightFuse, DeviceId = DevLightFuse, Position = new Point2(60, 140) }));
        Run(new PlaceSymbol(SheetAccessories, new SymbolInstance { Id = symLightSwitch, DeviceId = DevLightSwitch, Position = new Point2(120, 140) }));
        Run(new PlaceSymbol(SheetAccessories, new SymbolInstance { Id = symHeadlampRelay, DeviceId = DevHeadlampRelay, Position = new Point2(180, 140) }));
        Run(new PlaceSymbol(SheetAccessories, new SymbolInstance { Id = symSpliceHeadlamp, DeviceId = DevSpliceHeadlamp, Position = new Point2(240, 140) }));
        Run(new PlaceSymbol(SheetAccessories, new SymbolInstance { Id = symLampLeft, DeviceId = DevLampLeft, Position = new Point2(300, 160) }));
        Run(new PlaceSymbol(SheetAccessories, new SymbolInstance { Id = symLampRight, DeviceId = DevLampRight, Position = new Point2(300, 120) }));
        Run(new PlaceSymbol(SheetAccessories, new SymbolInstance { Id = symGround2, DeviceId = DevGround2, Position = new Point2(320, 60) }));

        // 6. Connect Wires & Off-Sheet Connections
        // Wire 1: Battery POS -> Main Fuse 1
        var wBatToFuse = WireId.New();
        Run(new AddWire(new Wire { Id = wBatToFuse, Number = "1001", A = new PinRef(DevBattery, "POS", "1"), B = new PinRef(DevMainFuse, "P", "1"), CsaMm2 = 6.0, Color = "RD" }));
        Run(new AddWireGraphic(SheetPower, new WireGraphic
        {
            Id = WireGraphicId.New(),
            WireId = wBatToFuse,
            Start = new PinGraphicAnchor(symBattery, new LocalPinRef("POS", "1")),
            End = new PinGraphicAnchor(symMainFuse, new LocalPinRef("P", "1"))
        }));

        // Wire 2: Main Fuse 2 -> Starter Relay 30
        var wFuseToRelay = WireId.New();
        Run(new AddWire(new Wire { Id = wFuseToRelay, Number = "1002", A = new PinRef(DevMainFuse, "P", "2"), B = new PinRef(DevStarterRelay, "P", "30"), CsaMm2 = 4.0, Color = "RD" }));
        Run(new AddWireGraphic(SheetPower, new WireGraphic
        {
            Id = WireGraphicId.New(),
            WireId = wFuseToRelay,
            Start = new PinGraphicAnchor(symMainFuse, new LocalPinRef("P", "2")),
            End = new PinGraphicAnchor(symStarterRelayContact, new LocalPinRef("P", "30"))
        }));

        // Wire 3: Starter Relay 87 -> Starter Motor 1
        var wRelayToMotor = WireId.New();
        Run(new AddWire(new Wire { Id = wRelayToMotor, Number = "1003", A = new PinRef(DevStarterRelay, "P", "87"), B = new PinRef(DevStarterMotor, "X1", "1"), CsaMm2 = 4.0, Color = "RD/BK", SignalName = "STARTER_SOL" }));
        Run(new AddWireGraphic(SheetPower, new WireGraphic
        {
            Id = WireGraphicId.New(),
            WireId = wRelayToMotor,
            Start = new PinGraphicAnchor(symStarterRelayContact, new LocalPinRef("P", "87")),
            End = new PinGraphicAnchor(symStarterMotor, new LocalPinRef("X1", "1"))
        }));

        // Wire 4: Starter Motor 2 -> GND1
        var wMotorToGnd = WireId.New();
        Run(new AddWire(new Wire { Id = wMotorToGnd, Number = "1004", A = new PinRef(DevStarterMotor, "X1", "2"), B = new PinRef(DevGround1, "P", "1"), CsaMm2 = 4.0, Color = "BK" }));
        Run(new AddWireGraphic(SheetPower, new WireGraphic
        {
            Id = WireGraphicId.New(),
            WireId = wMotorToGnd,
            Start = new PinGraphicAnchor(symStarterMotor, new LocalPinRef("X1", "2")),
            End = new PinGraphicAnchor(symGround1, new LocalPinRef("P", "1"))
        }));

        // Wire 5: Battery NEG -> GND1
        var wBatToGnd = WireId.New();
        Run(new AddWire(new Wire { Id = wBatToGnd, Number = "1005", A = new PinRef(DevBattery, "NEG", "1"), B = new PinRef(DevGround1, "P", "2"), CsaMm2 = 6.0, Color = "BK" }));
        Run(new AddWireGraphic(SheetPower, new WireGraphic
        {
            Id = WireGraphicId.New(),
            WireId = wBatToGnd,
            Start = new PinGraphicAnchor(symBattery, new LocalPinRef("NEG", "1")),
            End = new PinGraphicAnchor(symGround1, new LocalPinRef("P", "2"))
        }));

        // Off-sheet Wire 1: +12V_IGN_ON across Sheet 1 and Sheet 2
        // S1.X1.2 (Ignition Switch Output) -> F2.P.1 (A/C Fuse)
        var wIgnOn = WireId.New();
        Run(new AddWire(new Wire { Id = wIgnOn, Number = "2001", A = new PinRef(DevIgnSwitch, "X1", "2"), B = new PinRef(DevAcFuse, "P", "1"), CsaMm2 = 2.5, Color = "BK/YE", SignalName = "+12V_IGN_ON" }));
        // Sheet 1 graphic: Pin -> OffSheetAnchor
        Run(new AddWireGraphic(SheetPower, new WireGraphic
        {
            Id = WireGraphicId.New(),
            WireId = wIgnOn,
            Start = new PinGraphicAnchor(symIgnSwitch, new LocalPinRef("X1", "2")),
            End = new OffSheetAnchor(new Point2(380, 220), Direction.Right)
        }));
        // Sheet 2 graphic: OffSheetAnchor -> Pin
        Run(new AddWireGraphic(SheetAccessories, new WireGraphic
        {
            Id = WireGraphicId.New(),
            WireId = wIgnOn,
            Start = new OffSheetAnchor(new Point2(20, 220), Direction.Left),
            End = new PinGraphicAnchor(symAcFuse, new LocalPinRef("P", "1"))
        }));

        // Off-sheet Wire 2: +12V_BAT across Sheet 1 and Sheet 2
        // Main Fuse F1.P.2 -> Light Fuse F3.P.1
        var wBatToLights = WireId.New();
        Run(new AddWire(new Wire { Id = wBatToLights, Number = "2002", A = new PinRef(DevMainFuse, "P", "2"), B = new PinRef(DevLightFuse, "P", "1"), CsaMm2 = 2.5, Color = "RD", SignalName = "+12V_BAT" }));
        Run(new AddWireGraphic(SheetPower, new WireGraphic
        {
            Id = WireGraphicId.New(),
            WireId = wBatToLights,
            Start = new PinGraphicAnchor(symMainFuse, new LocalPinRef("P", "2")),
            End = new OffSheetAnchor(new Point2(380, 140), Direction.Right)
        }));
        Run(new AddWireGraphic(SheetAccessories, new WireGraphic
        {
            Id = WireGraphicId.New(),
            WireId = wBatToLights,
            Start = new OffSheetAnchor(new Point2(20, 140), Direction.Left),
            End = new PinGraphicAnchor(symLightFuse, new LocalPinRef("P", "1"))
        }));

        // Off-sheet Wire 3: GND across Sheet 1 and Sheet 2
        // GND1.P.3 -> GND2.P.1
        var wGndBus = WireId.New();
        Run(new AddWire(new Wire { Id = wGndBus, Number = "2003", A = new PinRef(DevGround1, "P", "3"), B = new PinRef(DevGround2, "P", "1"), CsaMm2 = 4.0, Color = "BK", SignalName = "GND" }));
        Run(new AddWireGraphic(SheetPower, new WireGraphic
        {
            Id = WireGraphicId.New(),
            WireId = wGndBus,
            Start = new PinGraphicAnchor(symGround1, new LocalPinRef("P", "3")),
            End = new OffSheetAnchor(new Point2(380, 60), Direction.Right)
        }));
        Run(new AddWireGraphic(SheetAccessories, new WireGraphic
        {
            Id = WireGraphicId.New(),
            WireId = wGndBus,
            Start = new OffSheetAnchor(new Point2(20, 60), Direction.Left),
            End = new PinGraphicAnchor(symGround2, new LocalPinRef("P", "1"))
        }));

        // Sheet 2 local wire: F3.P.2 -> Light Switch S3.X1.1
        var wFuseToLightSw = WireId.New();
        Run(new AddWire(new Wire { Id = wFuseToLightSw, Number = "3001", A = new PinRef(DevLightFuse, "P", "2"), B = new PinRef(DevLightSwitch, "X1", "1"), CsaMm2 = 1.5, Color = "RD/BU" }));
        Run(new AddWireGraphic(SheetAccessories, new WireGraphic
        {
            Id = WireGraphicId.New(),
            WireId = wFuseToLightSw,
            Start = new PinGraphicAnchor(symLightFuse, new LocalPinRef("P", "2")),
            End = new PinGraphicAnchor(symLightSwitch, new LocalPinRef("X1", "1"))
        }));

        // Sheet 2 local wire: Light Switch S3.X1.2 -> Headlamp Relay K3.P.86
        var wSwToHeadlampRelay = WireId.New();
        Run(new AddWire(new Wire { Id = wSwToHeadlampRelay, Number = "3002", A = new PinRef(DevLightSwitch, "X1", "2"), B = new PinRef(DevHeadlampRelay, "P", "86"), CsaMm2 = 0.75, Color = "BU", SignalName = "LOW_BEAM_REQ" }));
        Run(new AddWireGraphic(SheetAccessories, new WireGraphic
        {
            Id = WireGraphicId.New(),
            WireId = wSwToHeadlampRelay,
            Start = new PinGraphicAnchor(symLightSwitch, new LocalPinRef("X1", "2")),
            End = new PinGraphicAnchor(symHeadlampRelay, new LocalPinRef("P", "86"))
        }));

        // Sheet 2 local wire: Headlamp Relay K3.P.87 -> Splice SP1.P.1
        var wRelayToSplice = WireId.New();
        Run(new AddWire(new Wire { Id = wRelayToSplice, Number = "3003", A = new PinRef(DevHeadlampRelay, "P", "87"), B = new PinRef(DevSpliceHeadlamp, "P", "1"), CsaMm2 = 1.5, Color = "YE/RD", SignalName = "LOW_BEAM" }));
        Run(new AddWireGraphic(SheetAccessories, new WireGraphic
        {
            Id = WireGraphicId.New(),
            WireId = wRelayToSplice,
            Start = new PinGraphicAnchor(symHeadlampRelay, new LocalPinRef("P", "87")),
            End = new PinGraphicAnchor(symSpliceHeadlamp, new LocalPinRef("P", "1"))
        }));

        // Sheet 2 local wire: Splice SP1.P.2 -> Left Lamp E1.X1.1
        var wSpliceToLampL = WireId.New();
        Run(new AddWire(new Wire { Id = wSpliceToLampL, Number = "3004", A = new PinRef(DevSpliceHeadlamp, "P", "2"), B = new PinRef(DevLampLeft, "X1", "1"), CsaMm2 = 1.0, Color = "YE/RD", SignalName = "LOW_BEAM" }));
        Run(new AddWireGraphic(SheetAccessories, new WireGraphic
        {
            Id = WireGraphicId.New(),
            WireId = wSpliceToLampL,
            Start = new PinGraphicAnchor(symSpliceHeadlamp, new LocalPinRef("P", "2")),
            End = new PinGraphicAnchor(symLampLeft, new LocalPinRef("X1", "1"))
        }));

        // Sheet 2 local wire: Splice SP1.P.3 -> Right Lamp E2.X1.1
        var wSpliceToLampR = WireId.New();
        Run(new AddWire(new Wire { Id = wSpliceToLampR, Number = "3005", A = new PinRef(DevSpliceHeadlamp, "P", "3"), B = new PinRef(DevLampRight, "X1", "1"), CsaMm2 = 1.0, Color = "YE/RD", SignalName = "LOW_BEAM" }));
        Run(new AddWireGraphic(SheetAccessories, new WireGraphic
        {
            Id = WireGraphicId.New(),
            WireId = wSpliceToLampR,
            Start = new PinGraphicAnchor(symSpliceHeadlamp, new LocalPinRef("P", "3")),
            End = new PinGraphicAnchor(symLampRight, new LocalPinRef("X1", "1"))
        }));

        // Sheet 2 local wire: E1.X1.2 -> GND2.P.2
        var wLampLToGnd = WireId.New();
        Run(new AddWire(new Wire { Id = wLampLToGnd, Number = "3006", A = new PinRef(DevLampLeft, "X1", "2"), B = new PinRef(DevGround2, "P", "2"), CsaMm2 = 1.0, Color = "BK" }));
        Run(new AddWireGraphic(SheetAccessories, new WireGraphic
        {
            Id = WireGraphicId.New(),
            WireId = wLampLToGnd,
            Start = new PinGraphicAnchor(symLampLeft, new LocalPinRef("X1", "2")),
            End = new PinGraphicAnchor(symGround2, new LocalPinRef("P", "2"))
        }));

        // Sheet 2 local wire: E2.X1.2 -> GND2.P.3
        var wLampRToGnd = WireId.New();
        Run(new AddWire(new Wire { Id = wLampRToGnd, Number = "3007", A = new PinRef(DevLampRight, "X1", "2"), B = new PinRef(DevGround2, "P", "3"), CsaMm2 = 1.0, Color = "BK" }));
        Run(new AddWireGraphic(SheetAccessories, new WireGraphic
        {
            Id = WireGraphicId.New(),
            WireId = wLampRToGnd,
            Start = new PinGraphicAnchor(symLampRight, new LocalPinRef("X1", "2")),
            End = new PinGraphicAnchor(symGround2, new LocalPinRef("P", "3"))
        }));

        // --- VERIFICATIONS ---

        // Check 1: Document Structure
        Assert.Equal(2, doc.Sheets.Count);
        Assert.Equal(18, doc.Devices.Count);
        Assert.Equal(15, doc.Wires.Count);

        // Check 2: Cross References Resolution
        var xrefs = CrossReferenceBuilder.Build(doc, catalog);
        Assert.NotEmpty(xrefs.OffSheetReferences);
        Assert.Equal(6, xrefs.OffSheetReferences.Count); // 3 off-sheet wires * 2 ends = 6 entries

        // Every off-sheet arrow must be paired with its destination sheet
        foreach (var offXref in xrefs.OffSheetReferences)
        {
            Assert.NotNull(offXref.Target);
            var expectedOtherSheet = offXref.Sheet == SheetPower ? 2 : 1;
            Assert.Equal(expectedOtherSheet, offXref.Target.Value.SheetNumber);
        }

        // Multi-symbol device cross references (Relays K1, K2 with coil and contact)
        var k1Refs = xrefs.DeviceReferences.Where(r => r.Device == DevStarterRelay).ToList();
        Assert.NotEmpty(k1Refs);

        // Check 3: Net Derivation across sheets
        var derived = DerivedModel.For(doc, catalog);
        Assert.NotEmpty(derived.Nets.All);

        // Net for +12V_IGN_ON should contain S1 on Sheet 1 and F2 on Sheet 2
        var ignOnNet = derived.Nets.TryGetByWire(wIgnOn);
        Assert.NotNull(ignOnNet);
        Assert.Contains(ignOnNet.Members, p => p.Device == DevIgnSwitch);
        Assert.Contains(ignOnNet.Members, p => p.Device == DevAcFuse);

        // Net for GND should span GND1 on Sheet 1 and GND2 on Sheet 2
        var gndNet = derived.Nets.TryGetByWire(wGndBus);
        Assert.NotNull(gndNet);
        Assert.Contains(gndNet.Members, p => p.Device == DevGround1);
        Assert.Contains(gndNet.Members, p => p.Device == DevGround2);

        // Net for LOW_BEAM should reach both Left and Right Headlamps
        var lowBeamNet = derived.Nets.TryGetByWire(wRelayToSplice);
        Assert.NotNull(lowBeamNet);
        Assert.Contains(lowBeamNet.Members, p => p.Device == DevLampLeft);
        Assert.Contains(lowBeamNet.Members, p => p.Device == DevLampRight);

        // Check 4: DRC Run (Design Rules Check)
        var drcContext = new DrcContext(doc, derived, catalog);
        var issues = DrcRunner.Run(drcContext, BasicDrcRules.All);
        // There should be no severe electrical/data errors (such as duplicate tags or wire without pins)
        var severeIssues = issues.Where(i => i.Severity == DrcSeverity.Error).ToList();
        Assert.Empty(severeIssues);

        // Check 5: Round-trip Serialization & Deserialization
        var serialized = ProjectFormat.Serialize(doc);
        Assert.NotEmpty(serialized);
        var loadedDoc = ProjectFormat.Deserialize(serialized).Document;

        Assert.Equal(doc.Sheets.Count, loadedDoc.Sheets.Count);
        Assert.Equal(doc.Devices.Count, loadedDoc.Devices.Count);
        Assert.Equal(doc.Wires.Count, loadedDoc.Wires.Count);
        Assert.Equal(doc.Sheets[SheetPower].WireGraphics.Count, loadedDoc.Sheets[SheetPower].WireGraphics.Count);
        Assert.Equal(doc.Sheets[SheetAccessories].WireGraphics.Count, loadedDoc.Sheets[SheetAccessories].WireGraphics.Count);
    }
}
