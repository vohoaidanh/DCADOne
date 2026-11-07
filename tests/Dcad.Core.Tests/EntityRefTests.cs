// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Tests;

/// <summary>CORE-E1: one identity for everything selectable, whose text form is the DRC subject format.</summary>
public sealed class EntityRefTests
{
    private static readonly Guid Id = Guid.Parse("11111111-2222-3333-4444-555555555555");

    [Theory]
    [InlineData("device", null, "device:11111111-2222-3333-4444-555555555555")]
    [InlineData("device", "pin:X1/1", "device:11111111-2222-3333-4444-555555555555:pin:X1/1")]
    [InlineData("harness-connector", "X1", "harness-connector:11111111-2222-3333-4444-555555555555:X1")]
    [InlineData("ext:dcad.panel/rail", null, "ext:dcad.panel/rail:11111111-2222-3333-4444-555555555555")]
    [InlineData("ext:dcad.panel/rail", "a:b", "ext:dcad.panel/rail:11111111-2222-3333-4444-555555555555:a:b")]
    public void TheTextForm_RoundTrips(string kind, string? sub, string text)
    {
        var reference = new EntityRef(kind, Id, sub);

        Assert.Equal(text, reference.ToString());
        Assert.Equal(reference, EntityRef.Parse(text));
    }

    [Theory]
    [InlineData("")]
    [InlineData("device")]
    [InlineData("device:")]
    [InlineData("device:not-a-guid")]
    [InlineData(":11111111-2222-3333-4444-555555555555")]
    [InlineData("device:11111111-2222-3333-4444-555555555555:")]
    [InlineData("device:11111111-2222-3333-4444-5555555555556")]
    [InlineData("part:acme/relay")]
    [InlineData("ext:nokind")]
    public void AnythingElse_DoesNotParse(string text)
    {
        Assert.False(EntityRef.TryParse(text, out _));
        Assert.Throws<FormatException>(() => EntityRef.Parse(text));
    }

    [Fact]
    public void Equality_CoversKindIdAndSub()
    {
        Assert.Equal(new EntityRef(EntityKind.Device, Id), new EntityRef("device", Id));
        Assert.NotEqual(new EntityRef(EntityKind.Device, Id), new EntityRef(EntityKind.Wire, Id));
        Assert.NotEqual(new EntityRef(EntityKind.Device, Id), new EntityRef(EntityKind.Device, Id, "x"));
        Assert.Contains(new EntityRef(new string("wire"), Id), new HashSet<EntityRef> { new(EntityKind.Wire, Id) });
    }

    [Fact]
    public void TheOfFactories_NameTheirKind()
    {
        Assert.Equal(EntityKind.Symbol, EntityRef.Of(new SymbolInstanceId(Id)).Kind);
        Assert.Equal(EntityKind.Label, EntityRef.Of(new SignalLabelId(Id)).Kind);
        Assert.Equal(EntityKind.Text, EntityRef.Of(new TextNoteId(Id)).Kind);
        Assert.Equal(EntityKind.SheetGraphic, EntityRef.Of(new SheetGraphicId(Id)).Kind);
        Assert.Equal(EntityKind.WireGraphic, EntityRef.Of(new WireGraphicId(Id)).Kind);
    }
}
