// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Dcad.Core.Library;

/// <summary>
/// CR-19: the value of a quantity as stored - invariant numbers in the base unit, several joined by <c>/</c> (<c>12/24</c> for
/// a 12/24 V part) - read from what a user types in any unit of the quantity, and shown with the unit that reads best.
/// </summary>
public static partial class QuantityValue
{
    private static readonly (string Letter, int Exponent)[] Prefixes =
        [("p", -12), ("n", -9), ("u", -6), ("m", -3), (string.Empty, 0), ("k", 3), ("M", 6), ("G", 9)];

    [GeneratedRegex(@"^([+-]?(?:[0-9]+(?:\.[0-9]+)?|\.[0-9]+))(.*)$", RegexOptions.CultureInvariant)]
    private static partial Regex NumberAndUnit();

    /// <summary>
    /// Reads <paramref name="typed"/> (<c>20 mA</c>, <c>0,02 A</c>, <c>20m</c>, <c>12/24 V</c>): numbers with a comma or a point,
    /// each with a unit of <paramref name="quantity"/> or none (the base unit). Empty text gives an empty value.
    /// </summary>
    public static bool TryParse(Quantity quantity, string typed, out string value)
    {
        ArgumentNullException.ThrowIfNull(quantity);
        ArgumentNullException.ThrowIfNull(typed);
        value = string.Empty;
        if (typed.Trim().Length == 0)
        {
            return true;
        }

        var values = new List<string>();
        foreach (var piece in typed.Split('/'))
        {
            var text = new StringBuilder();
            foreach (var c in piece)
            {
                if (!char.IsWhiteSpace(c))
                {
                    text.Append(c switch { ',' => '.', 'µ' or 'μ' => 'u', _ => c });
                }
            }

            var match = NumberAndUnit().Match(text.ToString());
            if (!match.Success || !double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
                || Resolve(quantity, match.Groups[2].Value) is not var (factor, offset, _))
            {
                return false;
            }

            values.Add(Canonical((number * factor) + offset));
        }

        value = string.Join('/', values);
        return true;
    }

    /// <summary>The stored numbers; empty when <paramref name="stored"/> is not a stored value.</summary>
    public static IReadOnlyList<double> Numbers(string? stored)
    {
        if (string.IsNullOrEmpty(stored))
        {
            return [];
        }

        var numbers = new List<double>();
        foreach (var piece in stored.Split('/'))
        {
            if (!double.TryParse(piece, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) || !double.IsFinite(n))
            {
                return [];
            }

            numbers.Add(n);
        }

        return numbers;
    }

    /// <summary>
    /// <paramref name="stored"/> as shown: in <paramref name="unit"/> when given and known, else with the SI prefix or the unit
    /// that reads best (<c>20 mA</c>, <c>4.7 kΩ</c>, <c>12/24 V</c>). Text that is no stored value is shown as it is.
    /// </summary>
    public static string Format(Quantity quantity, string? stored, string? unit = null)
    {
        ArgumentNullException.ThrowIfNull(quantity);
        var numbers = Numbers(stored);
        if (numbers.Count == 0 && stored is not null && TryParse(quantity, stored, out var read))
        {
            numbers = Numbers(read); // written before CR-19: "12 V", "4.7k"
        }

        if (numbers.Count == 0)
        {
            return stored ?? string.Empty;
        }

        var (factor, offset, symbol) = (unit is not null ? Resolve(quantity, unit) : null) ?? Best(quantity, numbers);
        return (string.Join('/', numbers.Select(n => Canonical((n - offset) / factor))) + " " + symbol).TrimEnd();
    }

    /// <summary>The short form of a value for an id: the number with its SI prefix letter and no unit (<c>4.7k</c>, <c>100n</c>).</summary>
    public static string Compact(Quantity quantity, string stored)
    {
        ArgumentNullException.ThrowIfNull(quantity);
        var numbers = Numbers(stored);
        if (numbers.Count == 0 && TryParse(quantity, stored, out var read))
        {
            numbers = Numbers(read);
        }

        if (numbers.Count == 0)
        {
            return stored;
        }

        if (!quantity.Prefixed)
        {
            return string.Join('-', numbers.Select(Canonical));
        }

        var exponent = Exponent(numbers);
        var letter = Prefixes.First(p => p.Exponent == exponent).Letter;
        return string.Join('-', numbers.Select(n => Canonical(n / Math.Pow(10, exponent)) + letter));
    }

    /// <summary>The factor, offset and symbol of a unit as typed after a number (<c>mA</c>, <c>k</c>, <c>mm2</c>, empty = base).</summary>
    private static (double Factor, double Offset, string Symbol)? Resolve(Quantity quantity, string unit)
    {
        var typed = unit.Replace('µ', 'u').Replace('μ', 'u');
        if (typed.Length == 0)
        {
            return (1, 0, quantity.BaseUnit);
        }

        foreach (var comparison in new[] { StringComparison.Ordinal, StringComparison.OrdinalIgnoreCase })
        {
            foreach (var u in quantity.Units)
            {
                if (string.Equals(u.Symbol, typed, comparison) || u.Aliases.Any(a => string.Equals(a, typed, comparison)))
                {
                    return (u.Factor, u.Offset, u.Symbol);
                }
            }
        }

        if (!quantity.Prefixed)
        {
            return null;
        }

        // A prefix letter (case matters: m and M), then the base unit or one of its spellings, or nothing.
        foreach (var (letter, exponent) in Prefixes.Where(p => p.Letter.Length > 0))
        {
            if (!typed.StartsWith(letter, StringComparison.Ordinal))
            {
                continue;
            }

            var rest = typed[letter.Length..];
            var baseUnit = quantity.Units[0];
            if (rest.Length == 0 || string.Equals(rest, baseUnit.Symbol, StringComparison.OrdinalIgnoreCase)
                || baseUnit.Aliases.Any(a => string.Equals(a, rest, StringComparison.OrdinalIgnoreCase)))
            {
                return (Math.Pow(10, exponent), 0, (letter == "u" ? "µ" : letter) + quantity.BaseUnit);
            }
        }

        return null;
    }

    private static (double Factor, double Offset, string Symbol) Best(Quantity quantity, IReadOnlyList<double> numbers)
    {
        if (quantity.Prefixed)
        {
            var exponent = Exponent(numbers);
            var letter = Prefixes.First(p => p.Exponent == exponent).Letter;
            return (Math.Pow(10, exponent), 0, (letter == "u" ? "µ" : letter) + quantity.BaseUnit);
        }

        var largest = numbers.Max(Math.Abs);
        var unit = quantity.Units.Where(u => u.Shown && u.Offset == 0 && u.Factor <= largest).MaxBy(u => u.Factor)
                   ?? quantity.Units.First(u => u.Symbol == quantity.BaseUnit);
        return (unit.Factor, unit.Offset, unit.Symbol);
    }

    /// <summary>The engineering exponent (a multiple of 3 within p…G) that puts the largest number in 1…999.</summary>
    private static int Exponent(IReadOnlyList<double> numbers)
    {
        var largest = numbers.Max(Math.Abs);
        if (largest == 0)
        {
            return 0;
        }

        var exponent = (int)Math.Floor(Math.Log10(largest) / 3) * 3;
        return Math.Clamp(exponent, -12, 9);
    }

    /// <summary>An invariant number with no exponent and no float noise (12 significant digits).</summary>
    private static string Canonical(double value)
    {
        var rounded = double.Parse(value.ToString("G12", CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture);
        if (Math.Abs(rounded) < 1e-27)
        {
            return "0";
        }

        return Math.Abs(rounded) < 7.9e27
            ? ((decimal)rounded).ToString(CultureInfo.InvariantCulture)
            : rounded.ToString("R", CultureInfo.InvariantCulture);
    }
}
