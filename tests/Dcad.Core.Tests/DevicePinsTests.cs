// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Core.Tests;

/// <summary>ADR 0023 §4 (step P1): a device's parts and pins are read through <see cref="DeviceParts"/> and <see cref="DevicePins"/>.</summary>
public sealed class DevicePinsTests
{
    private static ProjectDocument Document(params Device[] devices) =>
        ProjectDocument.Create("t", Fixture.Now) with { Devices = ValueDictionary.FromValues(devices, d => d.Id) };

    private static Device Relay => new() { Id = Fixture.D(1), Tag = "K1", PartId = TestParts.Relay.Id };

    [Fact]
    public void TheMainPart_IsResolvedFromTheCatalog()
    {
        var document = Document(Relay);

        Assert.Equal(TestParts.Relay.Id, DeviceParts.MainId(Relay));
        Assert.True(DeviceParts.TryMain(document, TestParts.Catalog, Relay, out var part));
        Assert.Equal(TestParts.Relay, part);
        Assert.True(DeviceParts.Uses(Relay, TestParts.Relay.Id));
        Assert.False(DeviceParts.Uses(Relay, BuiltInParts.Splice));
    }

    [Fact]
    public void AnUnknownPart_HasNoPins_AndIsNotResolved()
    {
        var lost = Relay with { PartId = PartId.Parse("nobody/nothing") };
        var document = Document(lost);

        Assert.False(DeviceParts.TryMain(document, TestParts.Catalog, lost, out _));
        Assert.Empty(DevicePins.Of(document, TestParts.Catalog, lost));
        Assert.False(DevicePins.Has(document, TestParts.Catalog, lost, new("P", "30")));
        Assert.Null(DevicePins.Definition(document, TestParts.Catalog, lost, new("P", "30")));
        Assert.Empty(DevicePins.Links(document, TestParts.Catalog, lost));
    }

    [Fact]
    public void ThePins_AreThePartsPins_InItsOrder()
    {
        var document = Document(Relay);

        Assert.Equal(["30", "85", "86", "87", "87a"], DevicePins.Of(document, TestParts.Catalog, Relay).Select(p => p.Pin));
        Assert.Equal(DevicePins.Of(document, TestParts.Catalog, Relay), DevicePins.Of(Relay, TestParts.Relay));
        Assert.True(DevicePins.Has(document, TestParts.Catalog, Relay, new("P", "87a")));
        Assert.False(DevicePins.Has(document, TestParts.Catalog, Relay, new("P", "99")));
        Assert.Equal("30", DevicePins.Definition(document, TestParts.Catalog, Relay, new("P", "30"))?.Id);
    }

    [Fact]
    public void ADynamicDevice_HasAsManyPinsAsItCounts_AndTheirLinks()
    {
        var splice = new Device { Id = Fixture.D(2), Tag = "SP1", PartId = BuiltInParts.Splice, DynamicPinCount = 3 };
        var document = Document(splice);

        Assert.Equal(["1", "2", "3"], DevicePins.Of(document, TestParts.Catalog, splice).Select(p => p.Pin));
        Assert.True(DevicePins.Has(document, TestParts.Catalog, splice, new("P", "3")));
        Assert.False(DevicePins.Has(document, TestParts.Catalog, splice, new("P", "4")));
        Assert.Equal(2, DevicePins.Links(document, TestParts.Catalog, splice).Count());
    }
}
