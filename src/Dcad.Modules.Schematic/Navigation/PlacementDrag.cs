// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Dcad.Canvas.Avalonia;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Navigation;

/// <summary>The navigators' row drag (SY-18, SY-19): the shared <see cref="RowDrag"/> with the module's message for a
/// drag that could not start. The text is the Sdk's <see cref="PlacementText"/>, read by the page as a <see cref="PlacementRef"/>.</summary>
public static class PlacementDrag
{
    /// <summary>A left press on a row of <paramref name="list"/> that moves starts a drag of that row (a row whose text is
    /// null is not dragged); a failure goes to <paramref name="report"/>.</summary>
    public static void Attach<T>(Control list, Func<T, string?> textOf, Action<string> report)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(report);
        RowDrag.Attach(list, textOf, e => report(SchematicStrings.Format(SchematicStrings.PlacementDragFailed, e.Message)));
    }
}
