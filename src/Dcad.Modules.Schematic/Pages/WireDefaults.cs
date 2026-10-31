// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>
/// "New wire defaults" (docs/07-ui-ux.md section 5): CSA from the pins' <see cref="PinDef.RecommendedCsaMm2"/>,
/// else the last used CSA; color the last used one. The number is a provisional next free integer -
/// RENUMBER assigns the real numbering scheme later. Shared by every sheet editor, so "last used" means
/// last used anywhere in the session.
/// </summary>
public sealed class WireDefaults
{
    public double LastCsaMm2 { get; set; } = 0.5;

    public string LastColor { get; set; } = "BK";

    public Wire Create(ProjectDocument document, IPartCatalog catalog, PinRef a, PinRef b)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        var recommended = new[] { a, b }
            .Select(pin => RecommendedCsa(document, catalog, pin))
            .OfType<double>()
            .DefaultIfEmpty(LastCsaMm2)
            .Max();

        return new Wire
        {
            Id = WireId.New(),
            Number = NextNumber(document),
            A = a,
            B = b,
            CsaMm2 = recommended,
            Color = LastColor,
        };
    }

    private static double? RecommendedCsa(ProjectDocument document, IPartCatalog catalog, PinRef pin) =>
        document.Devices.TryGetValue(pin.Device, out var device) && PartResolver.TryResolve(document, catalog, device.PartId, out var part)
            ? PartPins.FindPinDef(part, pin.Local)?.RecommendedCsaMm2
            : null;

    /// <summary>The next free integer wire number (non-numeric numbers are ignored).</summary>
    public static string NextNumber(ProjectDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var highest = 0;
        foreach (var wire in document.Wires.Values)
        {
            if (int.TryParse(wire.Number, NumberStyles.None, CultureInfo.InvariantCulture, out var n))
            {
                highest = Math.Max(highest, n);
            }
        }

        return (highest + 1).ToString(CultureInfo.InvariantCulture);
    }
}
