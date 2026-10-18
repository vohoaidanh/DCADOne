// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Wires;
using static Dcad.Engine.Tests.Fixture;

namespace Dcad.Engine.Tests;

/// <summary>M3-T2: the derived model is cached per snapshot (docs/03-architecture.md section 3).</summary>
public sealed class DerivedModelTests
{
    [Fact]
    public void For_SameSnapshot_ReturnsSameInstance()
    {
        var doc = Empty();

        var first = DerivedModel.For(doc, Context.Parts);
        var second = DerivedModel.For(doc, Context.Parts);

        Assert.Same(first, second);
    }

    [Fact]
    public void For_NewSnapshot_Recomputes()
    {
        var doc = Empty()
            .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
            .Run(new AddDevice(NewDevice(2, "E2", TestParts.Lamp.Id)));
        var before = DerivedModel.For(doc, Context.Parts);

        var after = doc.Run(new AddWire(NewWire(1, "1", Pin(1, "X1", "1"), Pin(2, "X1", "1"))));
        var afterModel = DerivedModel.For(after, Context.Parts);

        Assert.NotSame(before, afterModel);
        Assert.Empty(before.Nets.All);
        Assert.Single(afterModel.Nets.All);
    }
}
