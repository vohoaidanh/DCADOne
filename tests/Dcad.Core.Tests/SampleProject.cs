// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Harnesses;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Variants;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Library;
using Dcad.Core.Model;
using static Dcad.Core.Tests.Fixture;

namespace Dcad.Core.Tests;

/// <summary>A small headlamp circuit built only through commands.</summary>
internal static class SampleProject
{
    public const int Relay = 1;
    public const int Lamp1 = 2;
    public const int Lamp2 = 3;
    public const int Splice = 4;
    public const int Ground = 5;
    public const int Ecu = 6;

    public static ProjectDocument Build() =>
        Empty()
            .Run(new AddOption(new VariantOption("LED", "LED headlamps")))
            .Run(new SetConfiguration(new VariantConfiguration("Premium") { OptionCodes = ["LED"] }))
            .Run(new AddDevice(NewDevice(Relay, "K3", TestParts.Relay.Id) with { Location = "engine_bay" }))
            .Run(new AddDevice(NewDevice(Lamp1, "E1", TestParts.Lamp.Id) with { Location = "front_L" }))
            .Run(new AddDevice(NewDevice(Lamp2, "E2", TestParts.Lamp.Id) with { Location = "front_R", VariantExpr = "LED" }))
            .Run(new AddDevice(NewDevice(Splice, "SP1", BuiltInParts.Splice, 3)))
            .Run(new AddDevice(NewDevice(Ground, "GP1", BuiltInParts.GroundPoint, 2)))
            .Run(new AddDevice(NewDevice(Ecu, "A1", TestParts.Ecu.Id) with { Location = "dash" }))
            .Run(new AddWire(NewWire(1, "1001", Pin(Relay, "P", "87"), Pin(Lamp1, "X1", "1"))))
            .Run(new AddWire(NewWire(2, "1002", Pin(Lamp1, "X1", "2"), Pin(Ground, "P", "1"))))
            .Run(new AddWire(NewWire(3, "1003", Pin(Ecu, "X1", "1"), Pin(Relay, "P", "86"))))
            .Run(new AddSheet(NewSheet(1, 1) with { Title = "Lighting" }))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(Relay), Function = "contact", Position = new(50, 50) }))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(2), DeviceId = D(Lamp1), Position = new(150, 50) }))
            .Run(new AddWireGraphic(S(1), new WireGraphic
            {
                Id = Gr(1),
                WireId = W(1),
                Start = new PinGraphicAnchor(Sym(1), new("P", "87")),
                End = new PinGraphicAnchor(Sym(2), new("X1", "1")),
            }))
            .Run(new AddHarness(new Harness { Id = H(1), Tag = "W1", TopologyId = Tp(1) }))
            .Run(new AddNode(Tp(1), new TopologyNode { Id = N(1), Kind = NodeKind.Connector }))
            .Run(new AddNode(Tp(1), new TopologyNode { Id = N(2), Kind = NodeKind.Connector, Position = new(800, 0) }))
            .Run(new AddSegment(Tp(1), new Segment { Id = Sg(1), NodeA = N(1), NodeB = N(2), LengthMm = 800 }));
}
