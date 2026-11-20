// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;

namespace Dcad.Core.Tests;

/// <summary>CR-19: an attribute added by name and value - its kind and quantity read from the value, its key from the name.</summary>
public sealed class FreeAttributesTests
{
    [Theory]
    [InlineData("7,2 Ω", "number", "resistance", "7.2")]
    [InlineData("500 mA", "number", "current", "0.5")]
    [InlineData("2.5 mm²", "number", "area", "2.5")]
    [InlineData("1.2 m", "number", "length", "1200")]
    [InlineData("12/24 V", "number", "voltage", "12/24")]
    [InlineData("4", "number", null, "4")]
    [InlineData("IP67", "text", null, "IP67")]
    [InlineData("Bosch", "text", null, "Bosch")]
    public void TheValue_SaysTheKindAndTheQuantity(string typed, string kind, string? quantity, string stored)
    {
        var (definition, value) = FreeAttributes.Read("Coil", typed, "en", [])!.Value;

        Assert.Equal(kind, definition.Kind == AttributeKind.Number ? "number" : "text");
        Assert.Equal(quantity, definition.Quantity);
        Assert.Equal(stored, value);
        Assert.Equal("Coil", definition.NameIn("en"));
    }

    [Fact]
    public void TheKey_IsTheNameWithoutAccents_AndUniqueOnThePart()
    {
        Assert.Equal("dien-tro-cuon", FreeAttributes.KeyOf("Điện trở cuộn", new HashSet<string>()));
        Assert.Equal("dien-tro-cuon-2", FreeAttributes.KeyOf("Điện trở cuộn", new HashSet<string> { "dien-tro-cuon" }));
        Assert.Equal("attr", FreeAttributes.KeyOf("Ω", new HashSet<string>()));

        var (definition, _) = FreeAttributes.Read("Điện trở cuộn", "7,2 Ω", "vi", ["dien-tro-cuon"])!.Value;
        Assert.Equal(("dien-tro-cuon-2", "Điện trở cuộn"), (definition.Key, definition.NameIn("vi")));
    }

    [Fact]
    public void AnEmptyNameOrValue_AddsNothing()
    {
        Assert.Null(FreeAttributes.Read(" ", "1 A", "en", []));
        Assert.Null(FreeAttributes.Read("Coil", " ", "en", []));
    }
}
