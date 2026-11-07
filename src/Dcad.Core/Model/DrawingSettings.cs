// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Library;

namespace Dcad.Core.Model;

/// <summary>
/// How this project draws (CORE-D1). Project data, not a user setting, because PDF and reports must match the
/// screen on every machine.
/// </summary>
public sealed record DrawingSettings
{
    public const string TagOnly = "{tag}";
    public const string DashTag = "-{tag}";
    public const string LocationTag = "+{location}-{tag}";

    public const string XrefSheetDotZone = "2.3B";
    public const string XrefSheetSlashZone = "2/3B";
    public const string XrefEplan = "/2.3";

    /// <summary>How a device tag is shown: <see cref="TagOnly"/>, <see cref="DashTag"/> or <see cref="LocationTag"/> (D-23).</summary>
    public string TagFormat { get; init; } = TagOnly;

    /// <summary>How cross-references are formatted (XR-01): <see cref="XrefSheetDotZone"/>, <see cref="XrefSheetSlashZone"/>, or <see cref="XrefEplan"/>.</summary>
    public string CrossReferenceFormat { get; init; } = XrefSheetDotZone;

    /// <summary>Pin numbers are drawn next to the stubs (SY-13).</summary>
    public bool ShowPinNumbers { get; init; } = true;

    /// <summary>Wire numbers are drawn along the wires (WR-16).</summary>
    public bool ShowWireNumbers { get; init; } = true;

    /// <summary>A wire's line is drawn in its colour (WR-17).</summary>
    public bool ShowWireColours { get; init; }

    /// <summary>The CSA and colour are drawn beside the number, as "0.5 RD" (WR-17).</summary>
    public bool ShowWireSpecs { get; init; }

    /// <summary>What draws a part with no symbol of its own, by category (REP-03); its pins go in order (ADR 0018).</summary>
    public ValueDictionary<PartCategory, ValueList<DefaultSymbol>> DefaultSymbols { get; init; } = StandardDefaultSymbols;

    /// <summary>
    /// Only categories of two-pin parts with interchangeable pins, whose pin order cannot draw a wrong function: a relay's
    /// pins come in any order and a battery's can swap + and -, so these need their own map. The symbols are the bundled
    /// library's; without them a part falls to the generator.
    /// </summary>
    public static ValueDictionary<PartCategory, ValueList<DefaultSymbol>> StandardDefaultSymbols { get; } = ValueDictionary.Create(
    [
        Default(PartCategory.Fuse, "fuse"),
        Default(PartCategory.Lamp, "lamp"),
        Default(PartCategory.Motor, "motor"),
        Default(PartCategory.Switch, "switch-toggle"),
        Default(PartCategory.Actuator, "solenoid"),
    ]);

    private static KeyValuePair<PartCategory, ValueList<DefaultSymbol>> Default(PartCategory category, string symbol) =>
        new(category, [new DefaultSymbol("symbol", SymbolRef.Parse($"dcad.iec/{symbol}"))]);

    public static bool IsValidTagFormat(string format) => format is TagOnly or DashTag or LocationTag;

    public static bool IsValidCrossReferenceFormat(string? format) =>
        format is XrefSheetDotZone or XrefSheetSlashZone or XrefEplan;

    /// <summary>The tag as shown. A device with no location shows no location part.</summary>
    public string FormatTag(string tag, string? location) => TagFormat switch
    {
        DashTag => $"-{tag}",
        LocationTag when !string.IsNullOrEmpty(location) => $"+{location}-{tag}",
        LocationTag => $"-{tag}",
        _ => tag,
    };

    /// <summary>Formats a sheet zone location per <see cref="CrossReferenceFormat"/> (XR-01).</summary>
    public string FormatCrossReference(int sheetNumber, string zone) => CrossReferenceFormat switch
    {
        XrefSheetSlashZone => $"{sheetNumber}/{zone}",
        XrefEplan => $"/{sheetNumber}.{ColumnOf(zone)}",
        _ => $"{sheetNumber}.{zone}",
    };

    private static string ColumnOf(string zone)
    {
        var len = 0;
        while (len < zone.Length && char.IsDigit(zone[len]))
        {
            len++;
        }

        return len > 0 ? zone[..len] : zone;
    }
}
