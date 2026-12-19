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

    /// <summary>CR-32: the signal names (the labels on the wires) are drawn, on screen and in print.</summary>
    public bool ShowSignalNames { get; init; } = true;

    /// <summary>A wire's line is drawn in its colour (WR-17).</summary>
    public bool ShowWireColours { get; init; }

    /// <summary>The CSA and colour are drawn beside the number, as "0.5 RD" (WR-17).</summary>
    public bool ShowWireSpecs { get; init; }

    /// <summary>CR-47: automatic wires that would lie on another wire are drawn beside it.</summary>
    public bool KeepWiresApart { get; init; } = true;

    /// <summary>The contact image under a coil lists the part's spare contacts too, as <c>21-22 —</c> (MD-04, D-52).</summary>
    public bool ShowSpareContacts { get; init; } = true;

    /// <summary>The style every ground symbol is drawn in, unless a symbol names its own (DP-12, <see cref="GroundStyle"/>).</summary>
    public string GroundSymbol { get; init; } = GroundStyle.Chassis;

    /// <summary>CR-21: the project's look of each kind of symbol text (<see cref="TextField.Kinds"/>) over the drawing's built-in
    /// one; a part's and a placed symbol's styles go over it (<see cref="SymbolTextFields.StyleOf"/>).</summary>
    public Collections.ValueDictionary<string, TextStyle> TextStyles { get; init; } = Collections.ValueDictionary<string, TextStyle>.Empty;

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
