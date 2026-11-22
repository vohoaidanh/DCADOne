// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Diagnostics.CodeAnalysis;
using Dcad.Core.Collections;

namespace Dcad.Core.Library;

/// <summary>A unit of a quantity: a value typed in it is <c>typed * Factor + Offset</c> in the quantity's base unit.</summary>
/// <param name="Symbol">As shown: <c>mA</c>, <c>mm²</c>, <c>°C</c>.</param>
/// <param name="Shown">False: read when typed, never chosen to show a value (<c>C</c> for a charge in Ah).</param>
public sealed record QuantityUnit(string Symbol, double Factor, double Offset = 0, bool Shown = true)
{
    /// <summary>Other spellings a user types (<c>mm2</c>, <c>ohm</c>, <c>degC</c>).</summary>
    public ValueList<string> Aliases { get; init; } = [];
}

/// <summary>
/// CR-19: a physical quantity, as IEC 61360 / ECLASS name them - what a number attribute measures. Its values are stored as
/// invariant numbers in <see cref="BaseUnit"/> (SI where it reads well, else the trade unit: mm², Ah). With
/// <see cref="Prefixed"/> the SI prefixes p…G go before the base unit (20 mA, 4.7 kΩ); otherwise <see cref="Units"/> lists
/// every unit it takes. An open value: <see cref="Quantities"/> holds the known ones.
/// </summary>
public sealed record Quantity
{
    /// <summary>The id written in files: <c>current</c>, <c>voltage</c>.</summary>
    public required string Id { get; init; }

    public required string BaseUnit { get; init; }

    public bool Prefixed { get; init; }

    /// <summary>The units, the base unit (factor 1) among them.</summary>
    public required ValueList<QuantityUnit> Units { get; init; }

    /// <summary>The name by language (<c>en</c>, <c>vi</c>).</summary>
    public ValueDictionary<string, string> Names { get; init; } = ValueDictionary<string, string>.Empty;

    /// <summary>The name in <paramref name="language"/>, else the English one, else the id.</summary>
    public string NameIn(string language) =>
        Names.TryGetValue(language, out var name) ? name : Names.TryGetValue("en", out var english) ? english : Id;
}

/// <summary>The known quantities (CR-19).</summary>
public static class Quantities
{
    public static Quantity Current { get; } = Prefixed("current", "A", "Current", "Dòng điện");

    public static Quantity Voltage { get; } = Prefixed("voltage", "V", "Voltage", "Điện áp");

    public static Quantity Power { get; } = Prefixed("power", "W", "Power", "Công suất");

    public static Quantity Resistance { get; } = Prefixed("resistance", "Ω", "Resistance", "Điện trở", "ohm", "Ohm");

    public static Quantity Capacitance { get; } = Prefixed("capacitance", "F", "Capacitance", "Điện dung");

    public static Quantity Inductance { get; } = Prefixed("inductance", "H", "Inductance", "Điện cảm");

    public static Quantity Frequency { get; } = Prefixed("frequency", "Hz", "Frequency", "Tần số");

    public static Quantity Charge { get; } = Listed("charge", "Charge", "Điện lượng",
        new QuantityUnit("mAh", 0.001), new QuantityUnit("Ah", 1), new QuantityUnit("C", 1.0 / 3600, Shown: false));

    public static Quantity Energy { get; } = Listed("energy", "Energy", "Năng lượng",
        new QuantityUnit("Wh", 1), new QuantityUnit("kWh", 1000), new QuantityUnit("J", 1.0 / 3600, Shown: false));

    public static Quantity Time { get; } = Listed("time", "Time", "Thời gian",
        new QuantityUnit("ms", 0.001), new QuantityUnit("s", 1), new QuantityUnit("min", 60), new QuantityUnit("h", 3600));

    public static Quantity Length { get; } = Listed("length", "Length", "Chiều dài",
        new QuantityUnit("mm", 1), new QuantityUnit("cm", 10, Shown: false), new QuantityUnit("m", 1000), new QuantityUnit("km", 1_000_000, Shown: false));

    public static Quantity Area { get; } = Listed("area", "Cross-section", "Tiết diện",
        new QuantityUnit("mm²", 1) { Aliases = ["mm2", "sqmm"] }, new QuantityUnit("cm²", 100, Shown: false) { Aliases = ["cm2"] });

    public static Quantity Temperature { get; } = Listed("temperature", "Temperature", "Nhiệt độ",
        new QuantityUnit("°C", 1) { Aliases = ["C", "degC", "ºC"] }, new QuantityUnit("K", 1, -273.15, Shown: false),
        new QuantityUnit("°F", 5.0 / 9, -160.0 / 9, Shown: false) { Aliases = ["F", "degF", "ºF"] }); // CR-24

    public static Quantity Mass { get; } = Listed("mass", "Mass", "Khối lượng",
        new QuantityUnit("g", 1), new QuantityUnit("kg", 1000));

    public static Quantity Pressure { get; } = Listed("pressure", "Pressure", "Áp suất",
        new QuantityUnit("bar", 1), new QuantityUnit("kPa", 0.01, Shown: false), new QuantityUnit("MPa", 10, Shown: false), new QuantityUnit("psi", 0.0689476, Shown: false));

    public static Quantity Speed { get; } = Listed("rotationalSpeed", "Speed", "Tốc độ quay", new QuantityUnit("rpm", 1) { Aliases = ["1/min"] });

    public static Quantity Ratio { get; } = Listed("ratio", "Ratio", "Tỉ lệ", new QuantityUnit("%", 1));

    /// <summary>A plain number: SI prefix letters, no unit (a value with no quantity). Not one of <see cref="All"/>.</summary>
    public static Quantity Number { get; } = new()
    {
        Id = "number",
        BaseUnit = string.Empty,
        Prefixed = true,
        Units = [new QuantityUnit(string.Empty, 1)],
    };

    public static IReadOnlyList<Quantity> All { get; } =
    [
        Current, Voltage, Power, Resistance, Capacitance, Inductance, Frequency, Charge, Energy, Time, Length, Area, Temperature,
        Mass, Pressure, Speed, Ratio,
    ];

    public static bool TryGet(string? id, [NotNullWhen(true)] out Quantity? quantity)
    {
        quantity = All.FirstOrDefault(q => q.Id == id);
        return quantity is not null;
    }

    /// <summary>The quantity one of whose units is <paramref name="unit"/> (reading files that named a unit: <c>A</c> → current).</summary>
    public static bool TryGetByUnit(string? unit, [NotNullWhen(true)] out Quantity? quantity)
    {
        quantity = All.FirstOrDefault(q => q.BaseUnit == unit || q.Units.Any(u => u.Symbol == unit));
        return quantity is not null;
    }

    private static Quantity Prefixed(string id, string unit, string en, string vi, params string[] aliases) => new()
    {
        Id = id,
        BaseUnit = unit,
        Prefixed = true,
        Units = [new QuantityUnit(unit, 1) { Aliases = ValueList.From(aliases) }],
        Names = Names(en, vi),
    };

    private static Quantity Listed(string id, string en, string vi, params QuantityUnit[] units) => new()
    {
        Id = id,
        BaseUnit = units.First(u => u.Factor == 1 && u.Offset == 0).Symbol,
        Units = ValueList.From(units),
        Names = Names(en, vi),
    };

    private static ValueDictionary<string, string> Names(string en, string vi) =>
        ValueDictionary.Create([new KeyValuePair<string, string>("en", en), new KeyValuePair<string, string>("vi", vi)]);
}
