// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Model;

/// <summary>
/// DP-12: which library symbol a ground point is drawn with. The project names one for every ground symbol
/// (<see cref="DrawingSettings.GroundSymbol"/>); a symbol may name its own in its extension data (<see cref="Key"/>).
/// When the library symbol is not there, the generator draws the ground as before.
/// </summary>
public static class GroundStyle
{
    /// <summary>The key of a symbol's own style in <see cref="SymbolInstance.Ext"/> (a JSON string).</summary>
    public const string Key = "dcad.ui.ground";

    /// <summary>Chassis or body ground, the default.</summary>
    public const string Chassis = "chassis";

    /// <summary>Protective earth.</summary>
    public const string Earth = "earth";

    /// <summary>Signal ground.</summary>
    public const string Signal = "signal";

    /// <summary>The styles, in the order the UI lists them.</summary>
    public static IReadOnlyList<string> All { get; } = [Chassis, Earth, Signal];

    public static bool IsValid(string? style) => style is Chassis or Earth or Signal;

    /// <summary>The style the symbol names itself, or null when it follows the project.</summary>
    public static string? Own(SymbolInstance symbol)
    {
        ArgumentNullException.ThrowIfNull(symbol);
        return symbol.Ext.TryGetValue(Key, out var json) && json.Trim('"') is var style && IsValid(style) ? style : null;
    }

    /// <summary>The style the symbol is drawn in: its own, else the project's.</summary>
    public static string Of(ProjectDocument document, SymbolInstance symbol)
    {
        ArgumentNullException.ThrowIfNull(document);
        return Own(symbol) ?? document.Settings.Drawing.GroundSymbol;
    }

    /// <summary>The library symbol of <paramref name="style"/> (<c>dcad.iec/ground-chassis</c> …).</summary>
    public static SymbolRef SymbolOf(string style) => SymbolRef.Parse("dcad.iec/ground-" + (IsValid(style) ? style : Chassis));
}
