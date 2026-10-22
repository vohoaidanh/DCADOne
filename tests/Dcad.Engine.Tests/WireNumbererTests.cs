// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;
using Dcad.Engine.Connectivity;
using Dcad.Engine.Numbering;
using static Dcad.Engine.Tests.Fixture;

namespace Dcad.Engine.Tests;

/// <summary>M3-T3: wire numbering schemes (docs/06-harness-engine.md section 2).</summary>
public sealed class WireNumbererTests
{
    [Fact]
    public void Propose_Sequential_OrdersByGraphicPositionThenIdForWiresWithoutGraphics()
    {
        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
            .Run(new AddDevice(NewDevice(2, "E2", TestParts.Lamp.Id)))
            .Run(new AddDevice(NewDevice(3, "E3", TestParts.Lamp.Id)))
            .Run(new AddDevice(NewDevice(4, "E4", TestParts.Lamp.Id)))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new(100, 0) }))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(2), DeviceId = D(2), Position = new(10, 0) }))
            .Run(new Dcad.Core.Commands.Wires.AddWire(NewWire(1, "a", Pin(1, "X1", "1"), Pin(4, "X1", "1"))))
            .Run(new Dcad.Core.Commands.Wires.AddWire(NewWire(2, "b", Pin(2, "X1", "1"), Pin(4, "X1", "2"))))
            .Run(new Dcad.Core.Commands.Wires.AddWire(NewWire(3, "c", Pin(3, "X1", "1"), Pin(4, "X1", "1"))))
            .Run(new AddWireGraphic(S(1), new WireGraphic
            {
                Id = Gr(1),
                WireId = W(1),
                Start = new PinGraphicAnchor(Sym(1), new("X1", "1")),
                End = new OffSheetAnchor(new(500, 0), Direction.Right),
            }))
            .Run(new AddWireGraphic(S(1), new WireGraphic
            {
                Id = Gr(2),
                WireId = W(2),
                Start = new PinGraphicAnchor(Sym(2), new("X1", "1")),
                End = new OffSheetAnchor(new(500, 0), Direction.Right),
            }));

        var nets = NetBuilder.Build(doc, Context.Parts);
        var numbers = WireNumberer.Propose(doc, nets, new WireNumbering());

        Assert.Equal("1", numbers[W(2)]);
        Assert.Equal("2", numbers[W(1)]);
        Assert.Equal("3", numbers[W(3)]);
    }

    [Fact]
    public void Propose_SkipsLockedWires()
    {
        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
            .Run(new AddDevice(NewDevice(2, "E2", TestParts.Lamp.Id)))
            .Run(new AddDevice(NewDevice(3, "E3", TestParts.Lamp.Id)))
            .Run(new Dcad.Core.Commands.Wires.AddWire(NewWire(1, "a", Pin(1, "X1", "1"), Pin(2, "X1", "1")) with { NumberLocked = true }))
            .Run(new Dcad.Core.Commands.Wires.AddWire(NewWire(2, "b", Pin(2, "X1", "2"), Pin(3, "X1", "1"))));

        var nets = NetBuilder.Build(doc, Context.Parts);
        var numbers = WireNumberer.Propose(doc, nets, new WireNumbering());

        Assert.False(numbers.ContainsKey(W(1)));
        Assert.True(numbers.ContainsKey(W(2)));
    }

    [Fact]
    public void Propose_PerSheet_GroupsBySheetWithOwnSequence()
    {
        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
            .Run(new AddDevice(NewDevice(2, "E2", TestParts.Lamp.Id)))
            .Run(new AddDevice(NewDevice(3, "E3", TestParts.Lamp.Id)))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new AddSheet(NewSheet(2, 2)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new(0, 0) }))
            .Run(new PlaceSymbol(S(2), new SymbolInstance { Id = Sym(2), DeviceId = D(2), Position = new(0, 0) }))
            .Run(new Dcad.Core.Commands.Wires.AddWire(NewWire(1, "a", Pin(1, "X1", "1"), Pin(3, "X1", "1"))))
            .Run(new Dcad.Core.Commands.Wires.AddWire(NewWire(2, "b", Pin(2, "X1", "1"), Pin(3, "X1", "2"))))
            .Run(new AddWireGraphic(S(1), new WireGraphic { Id = Gr(1), WireId = W(1), Start = new PinGraphicAnchor(Sym(1), new("X1", "1")), End = new OffSheetAnchor(new(500, 0), Direction.Right) }))
            .Run(new AddWireGraphic(S(2), new WireGraphic { Id = Gr(2), WireId = W(2), Start = new PinGraphicAnchor(Sym(2), new("X1", "1")), End = new OffSheetAnchor(new(500, 0), Direction.Right) }));

        var nets = NetBuilder.Build(doc, Context.Parts);
        var numbers = WireNumberer.Propose(doc, nets, new WireNumbering { Scheme = WireNumberingScheme.PerSheet });

        Assert.Equal("101", numbers[W(1)]);
        Assert.Equal("201", numbers[W(2)]);
    }

    [Fact]
    public void Propose_BySignal_GroupsBySignalName()
    {
        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
            .Run(new AddDevice(NewDevice(2, "E2", TestParts.Lamp.Id)))
            .Run(new AddDevice(NewDevice(3, "E3", TestParts.Lamp.Id)))
            .Run(new AddDevice(NewDevice(4, "E4", TestParts.Lamp.Id)))
            .Run(new Dcad.Core.Commands.Wires.AddWire(NewWire(1, "a", Pin(1, "X1", "1"), Pin(2, "X1", "1")) with { SignalName = "ALPHA" }))
            .Run(new Dcad.Core.Commands.Wires.AddWire(NewWire(2, "b", Pin(3, "X1", "1"), Pin(4, "X1", "1")) with { SignalName = "BETA" }));

        var nets = NetBuilder.Build(doc, Context.Parts);
        var numbers = WireNumberer.Propose(doc, nets, new WireNumbering { Scheme = WireNumberingScheme.BySignal });

        Assert.Equal("ALPHA-1", numbers[W(1)]);
        Assert.Equal("BETA-1", numbers[W(2)]);
    }

    [Fact]
    public void Propose_AWireDrawnOnSeveralSheets_IsOrderedByItsEarliestGraphic()
    {
        static WireGraphic Graphic(int n, int wire, int symbol, string pin) => new()
        {
            Id = Gr(n),
            WireId = W(wire),
            Start = new PinGraphicAnchor(Sym(symbol), new("X1", pin)),
            End = new OffSheetAnchor(new(500, 0), Direction.Right),
        };

        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
            .Run(new AddDevice(NewDevice(2, "E2", TestParts.Lamp.Id)))
            .Run(new AddSheet(NewSheet(1, 1)))
            .Run(new AddSheet(NewSheet(2, 2)))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1), Position = new(80, 0) }))
            .Run(new PlaceSymbol(S(2), new SymbolInstance { Id = Sym(2), DeviceId = D(1), Position = new(0, 0) }))
            .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(3), DeviceId = D(2), Position = new(50, 0) }))
            .Run(new Dcad.Core.Commands.Wires.AddWire(NewWire(1, "a", Pin(1, "X1", "1"), Pin(2, "X1", "1"))))
            .Run(new Dcad.Core.Commands.Wires.AddWire(NewWire(2, "b", Pin(1, "X1", "2"), Pin(2, "X1", "2"))))
            .Run(new AddWireGraphic(S(1), Graphic(1, wire: 2, symbol: 3, pin: "2")))
            .Run(new AddWireGraphic(S(2), Graphic(2, wire: 1, symbol: 2, pin: "1")))
            .Run(new AddWireGraphic(S(1), Graphic(3, wire: 1, symbol: 1, pin: "1")));

        var numbers = WireNumberer.Propose(doc, NetBuilder.Build(doc, Context.Parts), new WireNumbering());

        // Wire 1's earliest graphic is on sheet 1 at x=80, after wire 2 at x=50 (its sheet-2 graphic
        // at x=0 does not count, sheet 1 comes first).
        Assert.Equal("1", numbers[W(2)]);
        Assert.Equal("2", numbers[W(1)]);
    }

    [Fact]
    public void Propose_ScalesLinearly_With5000WiresOn50Sheets()
    {
        const int Wires = 5000;
        const int Sheets = 50;
        var devices = ValueDictionary<DeviceId, Device>.Empty;
        for (var i = 0; i < 2; i++)
        {
            devices = devices.Add(D(i + 1), NewDevice(i + 1, $"E{i + 1}", TestParts.Lamp.Id));
        }

        var wires = ValueDictionary<WireId, Wire>.Empty;
        var sheets = ValueDictionary<SheetId, Sheet>.Empty;
        for (var s = 0; s < Sheets; s++)
        {
            var graphics = ValueDictionary<WireGraphicId, WireGraphic>.Empty;
            for (var i = 0; i < Wires / Sheets; i++)
            {
                var n = (s * (Wires / Sheets)) + i + 1;
                wires = wires.Add(W(n), NewWire(n, $"{n}", Pin(1, "X1", "1"), Pin(2, "X1", "1")));
                graphics = graphics.Add(Gr(n), new WireGraphic
                {
                    Id = Gr(n),
                    WireId = W(n),
                    Start = new OffSheetAnchor(new(i, 0), Direction.Left),
                    End = new OffSheetAnchor(new(i + 10, 0), Direction.Right),
                });
            }

            sheets = sheets.Add(S(s + 1), NewSheet(s + 1, s + 1) with { WireGraphics = graphics });
        }

        var doc = Empty() with { Devices = devices, Wires = wires, Sheets = sheets };
        var nets = NetBuilder.Build(doc, Context.Parts);
        WireNumberer.Propose(doc, nets, new WireNumbering());

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var numbers = WireNumberer.Propose(doc, nets, new WireNumbering());
        stopwatch.Stop();

        Assert.Equal(Wires, numbers.Count);
        // Budget from docs/10-implementation-plan.md M6-T9 is 3k wires < 5 ms; this bound is generous
        // because the whole solution's tests run in parallel (150 ms flaked once under that load), but it
        // still catches the per-wire scan of every sheet, which took ~970 ms here in Debug.
        Assert.True(stopwatch.ElapsedMilliseconds < 400, $"Took {stopwatch.ElapsedMilliseconds} ms");
    }
}
