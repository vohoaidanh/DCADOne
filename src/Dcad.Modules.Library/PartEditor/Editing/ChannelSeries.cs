// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Text.RegularExpressions;

namespace Dcad.Modules.Library.PartEditor.Editing;

/// <summary>CR-53: names and pins that count up - <c>IN0100</c>, <c>IN0101</c>…; a pin list with ranges: <c>1..16, A1..A8, GND</c>.</summary>
public static partial class ChannelSeries
{
    /// <summary>The most entries of one range.</summary>
    public const int Longest = 1000;

    /// <summary>The <paramref name="index"/>-th name of a series: the number at the end of <paramref name="first"/> counts up and keeps its
    /// leading zeros; a name with no number gets one when the series has several.</summary>
    public static string At(string first, int index, int count)
    {
        ArgumentNullException.ThrowIfNull(first);
        var text = first.Trim();
        var number = Ending().Match(text);
        if (!number.Success)
        {
            return count == 1 ? text : text + (index + 1).ToString(CultureInfo.InvariantCulture);
        }

        return text[..number.Index]
            + (int.Parse(number.Value, CultureInfo.InvariantCulture) + index).ToString(CultureInfo.InvariantCulture).PadLeft(number.Length, '0');
    }

    /// <summary>The pins of a list split by commas, semicolons or spaces, its ranges written out; null when a range is none.</summary>
    public static IReadOnlyList<string>? Pins(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var pins = new List<string>();
        foreach (var token in Dots().Replace(text, "..").Split([',', ';', ' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (!token.Contains("..", StringComparison.Ordinal))
            {
                pins.Add(token);
                continue;
            }

            var range = Range().Match(token);
            if (!range.Success || (range.Groups["p2"].Length > 0 && range.Groups["p2"].Value != range.Groups["p1"].Value))
            {
                return null;
            }

            var from = int.Parse(range.Groups["from"].Value, CultureInfo.InvariantCulture);
            var to = int.Parse(range.Groups["to"].Value, CultureInfo.InvariantCulture);
            if (to < from || to - from >= Longest)
            {
                return null;
            }

            pins.AddRange(Enumerable.Range(0, to - from + 1).Select(i => At(range.Groups["p1"].Value + range.Groups["from"].Value, i, to - from + 1)));
        }

        return pins;
    }

    [GeneratedRegex(@"[0-9]{1,8}$")]
    private static partial Regex Ending();

    [GeneratedRegex(@"\s*\.\.\s*")]
    private static partial Regex Dots();

    [GeneratedRegex(@"^(?<p1>.*?)(?<from>[0-9]{1,8})\.\.(?<p2>.*?)(?<to>[0-9]{1,8})$")]
    private static partial Regex Range();
}
