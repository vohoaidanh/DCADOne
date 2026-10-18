// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Electrical;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Core.Validation;
using static Dcad.Core.Tests.Fixture;
using static Dcad.Core.Tests.SampleProject;

namespace Dcad.Core.Tests;

public sealed class WireCommandsTests
{
    [Fact]
    public void AddWire_ToDynamicSplicePins()
    {
        var doc = Build().Run(new AddWire(NewWire(10, "2001", Pin(Splice, "P", "1"), Pin(Splice, "P", "3"))));

        Assert.True(doc.Wires.ContainsKey(W(10)));
        Build().Fails(new AddWire(NewWire(10, "2001", Pin(Splice, "P", "1"), Pin(Splice, "P", "4"))), "WIRE_PIN_MISSING");
    }

    public static TheoryData<string, Func<Wire, Wire>, string> InvalidWires => new()
    {
        { "same pin", w => w with { B = w.A }, "WIRE_SAME_PIN" },
        { "unknown pin", w => w with { B = Pin(Lamp2, "X1", "9") }, "WIRE_PIN_MISSING" },
        { "unknown device", w => w with { B = Pin(99, "X1", "1") }, "WIRE_PIN_MISSING" },
        { "duplicate number", w => w with { Number = "1001" }, "WIRE_NUMBER_DUPLICATE" },
        { "empty number", w => w with { Number = "" }, "WIRE_NUMBER_EMPTY" },
        { "zero csa", w => w with { CsaMm2 = 0 }, "WIRE_CSA_INVALID" },
        { "nan csa", w => w with { CsaMm2 = double.NaN }, "WIRE_CSA_INVALID" },
        { "infinite csa", w => w with { CsaMm2 = double.PositiveInfinity }, "WIRE_CSA_INVALID" },
        { "empty color", w => w with { Color = " " }, "WIRE_COLOR_EMPTY" },
        { "unknown harness", w => w with { HarnessId = H(9) }, "WIRE_HARNESS_MISSING" },
        { "bad length", w => w with { LengthOverrideMm = -5 }, "WIRE_LENGTH_INVALID" },
        { "unknown route segment", w => w with { RouteViaSegments = [Sg(9)] }, "WIRE_ROUTE_SEGMENT_MISSING" },
        { "unknown cable", w => w with { CableId = C(9), CoreId = "1" }, "WIRE_CABLE_MISSING" },
        { "core without cable", w => w with { CoreId = "1" }, "WIRE_CABLE_CORE_MISMATCH" },
        { "unknown option", w => w with { VariantExpr = "XENON" }, "VARIANT_UNKNOWN_OPTION" },
    };

    [Theory]
    [MemberData(nameof(InvalidWires))]
    public void AddWire_RejectsInvalidWires(string name, Func<Wire, Wire> change, string code)
    {
        var wire = change(NewWire(10, "2001", Pin(Lamp2, "X1", "1"), Pin(Splice, "P", "1")));

        var errors = Build().Fails(new AddWire(wire), code);

        Assert.True(errors.Count > 0, name);
    }

    [Fact]
    public void AddWire_RejectsExistingId() =>
        Build().Fails(new AddWire(NewWire(1, "9999", Pin(Lamp2, "X1", "1"), Pin(Splice, "P", "1"))), "WIRE_ALREADY_EXISTS");

    [Fact]
    public void UpdateWire_ChangesAttributesAndKeepsDrawings()
    {
        var doc = Build();

        doc = doc.Run(new UpdateWire(doc.Wires[W(1)] with { CsaMm2 = 1.5, Color = "YE" }));

        Assert.Equal(1.5, doc.Wires[W(1)].CsaMm2);
        Assert.Single(doc.Sheets[S(1)].WireGraphics);
        Build().Fails(new UpdateWire(NewWire(99, "x", Pin(Lamp2, "X1", "1"), Pin(Splice, "P", "1"))), "WIRE_NOT_FOUND");
    }

    [Fact]
    public void UpdateWire_RemovesDrawingsOfMovedEnds()
    {
        var doc = Build();

        doc = doc.Run(new UpdateWire(doc.Wires[W(1)] with { B = Pin(Lamp2, "X1", "1") }));

        Assert.Empty(doc.Sheets[S(1)].WireGraphics);
        AssertValid(doc);
    }

    [Fact]
    public void ReconnectWireEnd_MovesEndAndRemovesStaleDrawings()
    {
        var doc = Build().Run(new ReconnectWireEnd(W(1), WireEnd.A, Pin(Relay, "P", "87a")));

        Assert.Equal(Pin(Relay, "P", "87a"), doc.Wires[W(1)].A);
        Assert.Empty(doc.Sheets[S(1)].WireGraphics);
        AssertValid(doc);

        var unchanged = Build().Run(new ReconnectWireEnd(W(1), WireEnd.B, Pin(Lamp1, "X1", "1")));
        Assert.Single(unchanged.Sheets[S(1)].WireGraphics);
        Build().Fails(new ReconnectWireEnd(W(1), WireEnd.B, Pin(Relay, "P", "87")), "WIRE_SAME_PIN");
        Build().Fails(new ReconnectWireEnd(W(99), WireEnd.B, Pin(Relay, "P", "87")), "WIRE_NOT_FOUND");
    }

    [Fact]
    public void DeleteWire_RemovesDrawingsDetachesLabelsAndFreesCableCore()
    {
        var doc = Build()
            .Run(new AddLabel(S(1), new SignalLabel { Id = Lbl(1), SignalName = "HEADLAMP_L", AttachedWireId = W(1) }))
            .Run(new AddCable(new Cable { Id = C(1), Tag = "C1", CablePartId = TestParts.CanCable.Id, Cores = ValueDictionary.Create([new KeyValuePair<string, WireId>("1", W(1))]) }));
        Assert.Equal(C(1), doc.Wires[W(1)].CableId);

        doc = doc.Run(new DeleteWire(W(1)));

        Assert.Empty(doc.Sheets[S(1)].WireGraphics);
        Assert.Null(doc.Sheets[S(1)].Labels[Lbl(1)].AttachedWireId);
        Assert.Empty(doc.Cables[C(1)].Cores);
        AssertValid(doc);
        doc.Fails(new DeleteWire(W(1)), "WIRE_NOT_FOUND");
    }

    [Fact]
    public void RenumberWires_AppliesNewNumbersToUnlockedWires()
    {
        var doc = Build();

        doc = doc.Run(new RenumberWires(ValueDictionary.Create([
            new KeyValuePair<WireId, string>(W(1), "2001"),
            new KeyValuePair<WireId, string>(W(2), "2002"),
        ])));

        Assert.Equal("2001", doc.Wires[W(1)].Number);
        Assert.Equal("2002", doc.Wires[W(2)].Number);
        AssertValid(doc);
    }

    [Fact]
    public void RenumberWires_RejectsLockedWire()
    {
        var doc = Build();
        doc = doc.Run(new UpdateWire(doc.Wires[W(1)] with { NumberLocked = true }));

        doc.Fails(new RenumberWires(ValueDictionary.Create([new KeyValuePair<WireId, string>(W(1), "2001")])), "WIRE_NUMBER_LOCKED");
    }

    [Fact]
    public void RenumberWires_RejectsUnknownWire() =>
        Build().Fails(new RenumberWires(ValueDictionary.Create([new KeyValuePair<WireId, string>(W(99), "2001")])), "WIRE_NOT_FOUND");
}
