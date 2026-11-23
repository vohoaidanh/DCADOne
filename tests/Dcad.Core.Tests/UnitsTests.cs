// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Core.Tests;

/// <summary>CR-24: the project's display units - wire sizes in mm² or AWG, and a unit per quantity.</summary>
public sealed class UnitsTests
{
    [Theory]
    [InlineData(20, 0.518)]
    [InlineData(18, 0.823)]
    [InlineData(10, 5.261)]
    [InlineData(0, 53.475)] // 1/0
    public void AnAwgGauge_IsItsStandardArea(int awg, double mm2) =>
        Assert.Equal(mm2, WireSizes.AwgToMm2(awg), 3);

    [Theory]
    [InlineData(0.5, "20 AWG")]
    [InlineData(0.75, "18 AWG")]
    [InlineData(1.5, "16 AWG")]
    [InlineData(2.5, "14 AWG")]
    [InlineData(50, "1/0 AWG")]
    public void AMetricSize_IsShownAsTheNearestAutomotiveGauge(double mm2, string shown) =>
        Assert.Equal(shown, WireSizes.Format(mm2, WireSizeDisplay.Awg));

    [Fact]
    public void AMetricDisplay_ShowsTheAreaAsStored() =>
        Assert.Equal("0.75 mm²", WireSizes.Format(0.75, WireSizeDisplay.Mm2));

    [Theory]
    [InlineData("0.5", 0.5)]
    [InlineData("0,75 mm²", 0.75)]
    [InlineData("1.5mm2", 1.5)]
    [InlineData("20 AWG", 0.518)]
    [InlineData("AWG 18", 0.823)]
    [InlineData("1/0 AWG", 53.475)]
    public void AWireSize_IsReadInEitherUnit(string typed, double mm2)
    {
        Assert.True(WireSizes.TryParse(typed, out var read));
        Assert.Equal(mm2, read, 3);
    }

    [Theory]
    [InlineData("")]
    [InlineData("-1")]
    [InlineData("50 AWG")]
    [InlineData("thick")]
    public void ANonSize_IsRefused(string typed) => Assert.False(WireSizes.TryParse(typed, out _));

    [Fact]
    public void AQuantity_OffersItsUsualUnits()
    {
        Assert.Equal(["mA", "A", "kA"], DisplayUnits.Choices(Quantities.Current));
        Assert.Equal(["W", "kW"], DisplayUnits.Choices(Quantities.Power));
        Assert.Contains("°F", DisplayUnits.Choices(Quantities.Temperature));
        Assert.True(DisplayUnits.IsChoice(Quantities.Power, "kW"));
        Assert.False(DisplayUnits.IsChoice(Quantities.Power, "mA"));
    }

    [Fact]
    public void Fahrenheit_ConvertsBothWays()
    {
        Assert.True(QuantityValue.TryParse(Quantities.Temperature, "212 °F", out var stored));
        Assert.Equal("100 °C", QuantityValue.Format(Quantities.Temperature, stored));
        Assert.Equal("-40 °F", QuantityValue.Format(Quantities.Temperature, "-40", "°F"));
    }

    [Fact]
    public void AnAttribute_IsShownInTheProjectsUnit_OverTheLibrarysUnit()
    {
        var def = new AttributeDef("power", AttributeKind.Number) { Quantity = Quantities.Power.Id, DisplayUnit = "W" };
        var settings = new ProjectSettings { Units = Collections.ValueDictionary.Create([new KeyValuePair<string, string>(Quantities.Power.Id, "kW")]) };

        Assert.Equal("1500 W", def.FormatValue("1500"));
        Assert.Equal("1.5 kW", def.FormatValue("1500", DisplayUnits.For(settings, Quantities.Power)));
    }

    [Fact]
    public void ANewProject_TakesTheCompanysLocationsAndUnits_ElseTheBuiltInOnes()
    {
        var created = ProjectDocument.Create("p", DateTimeOffset.UnixEpoch);
        Assert.Equal(created, NewProjectDefaults.BuiltIn.ApplyTo(created));

        var company = new NewProjectDefaults
        {
            Locations = [new Location("ENG", "Engine bay"), new Location("CAB", "Cab")],
            Units = Collections.ValueDictionary.Create([new KeyValuePair<string, string>(Quantities.Power.Id, "kW")]),
            WireSizeDisplay = WireSizeDisplay.Awg,
        };
        var started = company.ApplyTo(created);

        Assert.Equal(["CAB", "ENG"], started.Locations.Keys);
        Assert.Equal("kW", started.Settings.Units[Quantities.Power.Id]);
        Assert.Equal(WireSizeDisplay.Awg, started.Settings.WireSizeDisplay);
        Assert.Empty(Validation.DocumentValidator.Validate(started, TestParts.Catalog));
    }

    [Fact]
    public void AUnitThatIsNoChoiceOfItsQuantity_IsAnInvariant()
    {
        var document = ProjectDocument.Create("p", DateTimeOffset.UnixEpoch);
        var bad = document with { Settings = document.Settings with { Units = Collections.ValueDictionary.Create([new KeyValuePair<string, string>(Quantities.Power.Id, "mA")]) } };

        Assert.Contains(Validation.DocumentValidator.Validate(bad, TestParts.Catalog), e => e.Code == "UNIT_UNKNOWN");
        Assert.DoesNotContain(Validation.DocumentValidator.Validate(document, TestParts.Catalog), e => e.Code == "UNIT_UNKNOWN");
    }

    [Theory]
    [InlineData(0.5, WireSizeDisplay.Mm2, "0.5")]
    [InlineData(70, WireSizeDisplay.Mm2, "70")]
    [InlineData(0.5, WireSizeDisplay.Awg, "20")]
    [InlineData(53.5, WireSizeDisplay.Awg, "1/0")]
    public void CR25_ASizeWithoutItsUnit_ReadsBackTheSame(double mm2, WireSizeDisplay display, string expected)
    {
        var number = WireSizes.Number(mm2, display);

        Assert.Equal(expected, number);
        Assert.True(WireSizes.TryParse(number, out var back, display));
        Assert.Equal(number, WireSizes.Number(back, display));
    }
}
