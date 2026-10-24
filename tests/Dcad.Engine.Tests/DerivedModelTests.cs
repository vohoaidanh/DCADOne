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

    [Fact]
    public void For_KeepsSeveralConfigurations_AndSharesTheCrossReferences()
    {
        var doc = Empty();
        var basePack = new HashSet<string> { "base" };

        var baseModel = DerivedModel.For(doc, Context.Parts, basePack);
        var premium = DerivedModel.For(doc, Context.Parts, new HashSet<string> { "base", "premium" });
        var baseAgain = DerivedModel.For(doc, Context.Parts, new HashSet<string> { "base" });

        Assert.Same(baseModel, baseAgain); // switching back does not recompute
        Assert.NotSame(baseModel, premium);
        Assert.Same(baseModel.CrossReferences, premium.CrossReferences);
        Assert.NotSame(baseModel, DerivedModel.For(doc, Context.Parts)); // no filtering is its own configuration
    }

    [Fact]
    public void For_CopiesTheOptions_SoTheCallerMayChangeItsSetLater()
    {
        var doc = Empty();
        var options = new HashSet<string> { "base" };
        var model = DerivedModel.For(doc, Context.Parts, options);

        options.Add("premium");

        Assert.Same(model, DerivedModel.For(doc, Context.Parts, new HashSet<string> { "base" }));
        Assert.NotSame(model, DerivedModel.For(doc, Context.Parts, options));
    }

    [Fact]
    public void For_EvictsTheLeastRecentlyUsedConfiguration()
    {
        var doc = Empty();
        var first = DerivedModel.For(doc, Context.Parts, new HashSet<string> { "o0" });
        for (var i = 1; i <= DerivedModel.ConfigurationsPerDocument; i++)
        {
            DerivedModel.For(doc, Context.Parts, new HashSet<string> { $"o{i}" });
        }

        Assert.NotSame(first, DerivedModel.For(doc, Context.Parts, new HashSet<string> { "o0" }));
    }
}
