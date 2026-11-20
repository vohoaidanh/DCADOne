// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;

namespace Dcad.Core.Tests;

/// <summary>CR-19: a number attribute names its quantity; its value is a number in the quantity's base unit.</summary>
public sealed class QuantityValueTests
{
    [Theory]
    [InlineData("current", "20 mA", "0.02")]
    [InlineData("current", "0,02 A", "0.02")]
    [InlineData("current", "20m", "0.02")]
    [InlineData("current", "15", "15")]
    [InlineData("current", " 1.5 kA ", "1500")]
    [InlineData("voltage", "12/24 V", "12/24")]
    [InlineData("voltage", "12V / 24V", "12/24")]
    [InlineData("resistance", "4.7k", "4700")]
    [InlineData("resistance", "4,7 kΩ", "4700")]
    [InlineData("resistance", "4k7", null)]
    [InlineData("capacitance", "100 nF", "0.0000001")]
    [InlineData("capacitance", "10 µF", "0.00001")]
    [InlineData("capacitance", "10 uF", "0.00001")]
    [InlineData("area", "0.5 mm²", "0.5")]
    [InlineData("area", "2.5mm2", "2.5")]
    [InlineData("charge", "60 Ah", "60")]
    [InlineData("charge", "500 mAh", "0.5")]
    [InlineData("temperature", "-40 °C", "-40")]
    [InlineData("length", "1.2 m", "1200")]
    [InlineData("current", "20 V", null)]
    [InlineData("current", "abc", null)]
    [InlineData("current", "", "")]
    public void TryParse_ReadsAnyUnitOfTheQuantity_IntoItsBaseUnit(string quantity, string typed, string? stored)
    {
        Assert.True(Quantities.TryGet(quantity, out var q));

        var ok = QuantityValue.TryParse(q, typed, out var value);

        Assert.Equal(stored is not null, ok);
        if (stored is not null)
        {
            Assert.Equal(stored, value);
        }
    }

    [Theory]
    [InlineData("current", "0.02", null, "20 mA")]
    [InlineData("current", "15", null, "15 A")]
    [InlineData("current", "1500", null, "1.5 kA")]
    [InlineData("current", "1500", "A", "1500 A")]
    [InlineData("voltage", "12/24", null, "12/24 V")]
    [InlineData("resistance", "4700", null, "4.7 kΩ")]
    [InlineData("capacitance", "0.0000001", null, "100 nF")]
    [InlineData("power", "55", null, "55 W")]
    [InlineData("area", "0.5", null, "0.5 mm²")]
    [InlineData("charge", "0.5", "mAh", "500 mAh")]
    [InlineData("length", "1200", "m", "1.2 m")]
    [InlineData("temperature", "-40", null, "-40 °C")]
    [InlineData("current", "not a number", null, "not a number")]
    public void Format_ShowsTheUnitThatReadsBest_OrThePreferredOne(string quantity, string stored, string? unit, string shown)
    {
        Assert.True(Quantities.TryGet(quantity, out var q));

        Assert.Equal(shown, QuantityValue.Format(q, stored, unit));
    }

    [Fact]
    public void Compact_IsTheShortFormOfAPartId()
    {
        Assert.True(Quantities.TryGet("resistance", out var resistance));
        Assert.Equal("4.7k", QuantityValue.Compact(resistance, "4700"));
        Assert.Equal("20", QuantityValue.Compact(Quantities.Current, "20"));
        Assert.Equal("100n", QuantityValue.Compact(Quantities.Capacitance, "0.0000001"));
    }

    [Fact]
    public void TheList_HasOneQuantityPerId_AndTheBaseUnitOfEach()
    {
        Assert.Equal(Quantities.All.Count, Quantities.All.Select(q => q.Id).Distinct().Count());
        Assert.All(Quantities.All, q => Assert.Contains(q.Units, u => u.Factor == 1 && u.Symbol == q.BaseUnit));
        Assert.Equal("A", Quantities.Current.BaseUnit);
        Assert.True(Quantities.TryGetByUnit("Ω", out var ohms));
        Assert.Same(Quantities.Resistance, ohms);
        Assert.False(Quantities.TryGet("colour", out _));
    }

    [Fact]
    public void Numbers_ReadsAStoredValue()
    {
        Assert.Equal([12d, 24d], QuantityValue.Numbers("12/24"));
        Assert.Empty(QuantityValue.Numbers("x"));
    }
}
