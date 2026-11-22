// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.Core.Library;

/// <summary>
/// CR-24: the unit a project shows each quantity in (<see cref="ProjectSettings.Units"/>, by quantity id; none = the unit that
/// reads best, <c>20 mA</c>, <c>4.7 kΩ</c>). It wins over a library's unit for an attribute (<see cref="AttributeDef.DisplayUnit"/>):
/// the project decides how its drawings read.
/// </summary>
public static class DisplayUnits
{
    /// <summary>The SI prefixes offered for a prefixed quantity, by quantity id (the others: milli, none, kilo).</summary>
    private static readonly Dictionary<string, string[]> PrefixesOf = new(StringComparer.Ordinal)
    {
        ["power"] = ["", "k"],
        ["resistance"] = ["m", "", "k", "M"],
        ["capacitance"] = ["p", "n", "µ", "m"],
        ["inductance"] = ["µ", "m", ""],
        ["frequency"] = ["", "k", "M"],
    };

    /// <summary>The unit the project shows <paramref name="quantity"/> in; null = the one that reads best.</summary>
    public static string? For(ProjectSettings settings, Quantity quantity)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(quantity);
        return settings.Units.GetValueOrDefault(quantity.Id);
    }

    /// <summary>The units a project may show <paramref name="quantity"/> in: its usual prefixes, or every unit it lists.</summary>
    public static IReadOnlyList<string> Choices(Quantity quantity)
    {
        ArgumentNullException.ThrowIfNull(quantity);
        return quantity.Prefixed
            ? [.. (PrefixesOf.GetValueOrDefault(quantity.Id) ?? ["m", "", "k"]).Select(p => p + quantity.BaseUnit)]
            : [.. quantity.Units.Select(u => u.Symbol)];
    }

    public static bool IsChoice(Quantity quantity, string unit)
    {
        ArgumentNullException.ThrowIfNull(quantity);
        return Choices(quantity).Contains(unit, StringComparer.Ordinal);
    }
}
