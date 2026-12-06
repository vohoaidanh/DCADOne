// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Library;

/// <summary>
/// ADR 0023 §4: what kind of thing a part is - a device placed on a page, or something a harness is made of (housing,
/// terminal, seal, wire, cable). A part's harness section says which (ADR 0023 §2, and <see cref="PartValidator"/> checks it
/// against the product group's kind). Ask here, never test a group or a section block directly.
/// </summary>
public static class PartKinds
{
    /// <summary>True for a part that becomes a device on a page (not a housing, terminal, seal, wire type or cable).</summary>
    public static bool IsDevice(Part part)
    {
        ArgumentNullException.ThrowIfNull(part);
        return part is { Housing: null, Terminal: null, Seal: null, WireType: null, Cable: null };
    }

    /// <summary>True for a part whose pin count is chosen per device (splice, ground point, inline connector); gone in P6.</summary>
    public static bool HasDynamicPins(Part part)
    {
        ArgumentNullException.ThrowIfNull(part);
        return part.ConnectionPoints.Any(p => p.IsDynamic);
    }
}
