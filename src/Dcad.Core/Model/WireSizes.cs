// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;

namespace Dcad.Core.Model;

/// <summary>
/// CR-24: a wire's cross-section as shown and as typed - stored in mm² always, shown in mm² or as the nearest automotive AWG
/// gauge (<see cref="ProjectSettings.WireSizeDisplay"/>), typed in either (<c>0,5</c>, <c>0.5 mm²</c>, <c>20 AWG</c>, <c>1/0 AWG</c>).
/// The one place a wire size is turned into text.
/// </summary>
public static class WireSizes
{
    /// <summary>The gauges automotive cable comes in (SAE J1128): even sizes to 10, then 8 … 4/0 (1/0 = 0, 2/0 = -1 …).</summary>
    private static readonly int[] Gauges = [30, 28, 26, 24, 22, 20, 18, 16, 14, 12, 10, 8, 6, 4, 2, 1, 0, -1, -2, -3];

    /// <summary>The usual metric automotive sizes (ISO 6722), mm².</summary>
    private static readonly double[] Metric = [0.35, 0.5, 0.75, 1, 1.5, 2.5, 4, 6, 10, 16, 25, 35, 50];

    /// <summary>The sizes a list offers, as areas in mm²: the usual metric ones, or the usual gauges (22 AWG … 1/0).</summary>
    public static IReadOnlyList<double> Standard(WireSizeDisplay display) => display == WireSizeDisplay.Awg
        ? [.. Gauges.Where(g => g is <= 22 and >= 0).Select(AwgToMm2)]
        : Metric;

    /// <summary>The short form beside a wire's number on the page (WR-17): the bare number in mm² (<c>0.75</c>), the gauge in
    /// AWG (<c>18AWG</c>).</summary>
    public static string Label(double mm2, WireSizeDisplay display) => display == WireSizeDisplay.Awg
        ? GaugeName(NearestAwg(mm2)) + "AWG"
        : mm2.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>CR-25: the size without its unit, for an editor that shows the unit beside it - <c>0.5</c> in mm², <c>20</c> or
    /// <c>1/0</c> in AWG; <see cref="TryParse"/> with the same <paramref name="display"/> reads it back.</summary>
    public static string Number(double mm2, WireSizeDisplay display) => display == WireSizeDisplay.Awg
        ? GaugeName(NearestAwg(mm2))
        : mm2.ToString("0.###", CultureInfo.InvariantCulture);

    /// <summary>The area of an AWG gauge (ASTM B258): d = 0.127 mm · 92^((36 − n) / 39); 1/0 is n = 0, 2/0 is −1.</summary>
    public static double AwgToMm2(int awg)
    {
        var diameter = 0.127 * Math.Pow(92, (36 - awg) / 39.0);
        return Math.PI / 4 * diameter * diameter;
    }

    /// <summary>The automotive gauge nearest <paramref name="mm2"/>.</summary>
    public static int NearestAwg(double mm2) => Gauges.MinBy(g => Math.Abs(AwgToMm2(g) - mm2));

    /// <summary>A size as shown: <c>0.75 mm²</c>, or <c>18 AWG</c> / <c>1/0 AWG</c>.</summary>
    public static string Format(double mm2, WireSizeDisplay display) => display == WireSizeDisplay.Awg
        ? GaugeName(NearestAwg(mm2)) + " AWG"
        : mm2.ToString("0.###", CultureInfo.InvariantCulture) + " mm²";

    /// <summary>
    /// A size typed in mm² (the default) or AWG (the word before or after the number); false for no positive size, or a gauge
    /// that is not one. <paramref name="display"/> says what a bare whole number is: a gauge when the project shows AWG.
    /// </summary>
    public static bool TryParse(string? typed, out double mm2, WireSizeDisplay display = WireSizeDisplay.Mm2)
    {
        mm2 = 0;
        var text = (typed ?? string.Empty).Trim();
        var awg = text.Contains("awg", StringComparison.OrdinalIgnoreCase);
        text = text.Replace("AWG", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace("mm²", string.Empty, StringComparison.Ordinal)
            .Replace("mm2", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Trim();
        if (text.Length == 0)
        {
            return false;
        }

        if (awg || (display == WireSizeDisplay.Awg && !text.Contains('.', StringComparison.Ordinal) && !text.Contains(',', StringComparison.Ordinal)))
        {
            if (!TryGauge(text, out var gauge) || !Gauges.Contains(gauge))
            {
                return false;
            }

            mm2 = AwgToMm2(gauge);
            return true;
        }

        return double.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out mm2) && mm2 > 0 && double.IsFinite(mm2);
    }

    private static string GaugeName(int gauge) => gauge > 0 ? gauge.ToString(CultureInfo.InvariantCulture) : $"{1 - gauge}/0";

    private static bool TryGauge(string text, out int gauge)
    {
        gauge = 0;
        if (text.EndsWith("/0", StringComparison.Ordinal) && int.TryParse(text[..^2], NumberStyles.None, CultureInfo.InvariantCulture, out var zeros) && zeros is >= 1 and <= 4)
        {
            gauge = 1 - zeros;
            return true;
        }

        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out gauge);
    }
}
