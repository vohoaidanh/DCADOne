// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Model;
using Dcad.Engine.Connectivity;
using Dcad.Engine.Numbering;
using static Dcad.Engine.Tests.Fixture;

namespace Dcad.Engine.Tests;

/// <summary>RP-07: renumbering wires - orders, start / step, a subset, locked wires untouched and their numbers not reused.</summary>
public sealed class RenumberTests
{
    /// <summary>Wire i joins the two pins of lamp i; (sheet, x) = where its symbol is drawn; null = not drawn.</summary>
    private static ProjectDocument Project(params (string Number, string? Signal, bool Locked, int? Sheet, double X)[] wires)
    {
        var doc = Empty().Run(new AddSheet(NewSheet(1, 1))).Run(new AddSheet(NewSheet(2, 2)));
        for (var i = 1; i <= wires.Length; i++)
        {
            var (number, signal, locked, sheet, x) = wires[i - 1];
            doc = doc.Run(new AddDevice(NewDevice(i, $"E{i}", TestParts.Lamp.Id)))
                .Run(new AddWire(NewWire(i, number, Pin(i, "X1", "1"), Pin(i, "X1", "2")) with { SignalName = signal, NumberLocked = locked }));
            if (sheet is { } page)
            {
                doc = doc.Run(new PlaceSymbol(S(page), new SymbolInstance { Id = Sym(i), DeviceId = D(i), Position = new(x, 0) }))
                    .Run(new AddWireGraphic(S(page), new WireGraphic
                    {
                        Id = Gr(i),
                        WireId = W(i),
                        Start = new PinGraphicAnchor(Sym(i), new("X1", "1")),
                        End = new PinGraphicAnchor(Sym(i), new("X1", "2")),
                    }));
            }
        }

        return doc;
    }

    private static Dictionary<WireId, string> Plan(ProjectDocument doc, RenumberRequest request) =>
        WireNumberer.Renumber(doc, NetBuilder.Build(doc, Context.Parts), request).ToDictionary(r => r.Wire, r => r.To);

    [Fact]
    public void ByPage_ThenLeftToRight_FromStartByStep_SkippingTheNumbersOfLockedWires()
    {
        var doc = Project(("a", null, false, 1, 100), ("b", null, false, 1, 10), ("c", null, false, 2, 0), ("110", null, true, 1, 50));

        var plan = WireNumberer.Renumber(doc, NetBuilder.Build(doc, Context.Parts), new RenumberRequest { Start = 100, Step = 10 });

        Assert.Equal([(W(2), "b", "100"), (W(1), "a", "120"), (W(3), "c", "130")], plan.Select(r => (r.Wire, r.From, r.To)));
        Assert.DoesNotContain(plan, r => r.Wire == W(4)); // locked: untouched
    }

    [Fact]
    public void ASubset_LeavesTheOtherWires_AndKeepsClearOfTheirNumbers()
    {
        var doc = Project(("x", null, false, 1, 100), ("1", null, false, 1, 10), ("y", null, false, 2, 0));

        var plan = Plan(doc, new RenumberRequest { Wires = [W(1), W(3)] });

        Assert.Equal(new Dictionary<WireId, string> { [W(1)] = "2", [W(3)] = "3" }, plan);
    }

    [Fact]
    public void BySignal_ThenPage()
    {
        var doc = Project(("p", "B", false, 1, 0), ("q", "A", false, 2, 0), ("r", "A", false, 1, 50), ("s", "C", false, 1, 10));

        var plan = Plan(doc, new RenumberRequest { Order = WireOrder.BySignal });

        Assert.Equal("1", plan[W(3)]); // A, page 1
        Assert.Equal("2", plan[W(2)]); // A, page 2
        Assert.Equal("3", plan[W(1)]); // B
        Assert.Equal("4", plan[W(4)]); // C
    }

    [Fact]
    public void AWireThatKeepsItsNumber_IsLeftOut_AndAPrefixIsKept()
    {
        var doc = Project(("W1", null, false, 1, 0), ("old", null, false, 1, 10), ("W3", null, false, 2, 0));

        var plan = Plan(doc, new RenumberRequest { Prefix = "W" });

        Assert.Equal(new Dictionary<WireId, string> { [W(2)] = "W2" }, plan);
    }

    [Fact]
    public void AStepBelowOne_OrANegativeStart_IsRefused()
    {
        var doc = Project(("a", null, false, 1, 0));
        var nets = NetBuilder.Build(doc, Context.Parts);

        Assert.Throws<ArgumentOutOfRangeException>(() => WireNumberer.Renumber(doc, nets, new RenumberRequest { Step = 0 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => WireNumberer.Renumber(doc, nets, new RenumberRequest { Start = -1 }));
    }
}
