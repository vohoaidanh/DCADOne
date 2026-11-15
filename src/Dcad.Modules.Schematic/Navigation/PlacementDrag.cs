// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Interactivity;
using Dcad.Canvas.Avalonia;
using Dcad.Core;
using Dcad.Modules.Schematic.Pages;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Navigation;

/// <summary>What a drag from a navigator carries onto a page (SY-18, SY-19): the Sdk's <see cref="PlacementText"/> (the
/// contract other modules and plugins use too) read as the page's <see cref="PlacementPayload"/>, and the shared row drag.</summary>
public static class PlacementDrag
{
    /// <summary>A device, or one role piece of it (MD-02: a free contact dragged from the Devices tree).</summary>
    public static string TextOf(DeviceId device, string? role = null) => PlacementText.Of(device, role);

    public static string TextOf(PartId part) => PlacementText.Of(part);

    public static string TextOf(SymbolRef symbol) => PlacementText.Of(symbol);

    /// <summary>Reads a drag's text; <see cref="PlacementPayload.None"/> when it is not one of ours.</summary>
    public static PlacementPayload Read(string? text) => PlacementText.Read(text) is { IsNone: false } read
        ? new PlacementPayload(read.Device, read.Role, read.Part, read.Symbol)
        : PlacementPayload.None;

    /// <summary>The row an event hit; null off the rows (a scrollbar, the empty area), whatever is selected.</summary>
    public static T? RowAt<T>(RoutedEventArgs e)
        where T : class => RowDrag.RowAt<T>(e);

    /// <summary>A left press on a row of <paramref name="list"/> that moves starts a drag of that row (a row whose text is
    /// null is not dragged); a failure goes to <paramref name="report"/>.</summary>
    public static void Attach<T>(Control list, Func<T, string?> textOf, Action<string> report)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(report);
        RowDrag.Attach(list, textOf, e => report(SchematicStrings.Format(SchematicStrings.PlacementDragFailed, e.Message)));
    }
}
