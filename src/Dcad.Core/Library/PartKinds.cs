// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Validation;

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

    /// <summary>The kind the part's harness section says: housing, terminal, seal, wire or cable; a device when it has none.</summary>
    public static PartKind SectionKind(Part part)
    {
        ArgumentNullException.ThrowIfNull(part);
        return part.Housing is not null ? PartKind.Housing
            : part.Terminal is not null ? PartKind.Terminal
            : part.Seal is not null ? PartKind.Seal
            : part.WireType is not null ? PartKind.Wire
            : part.Cable is not null ? PartKind.Cable
            : PartKind.Device;
    }

    /// <summary>
    /// ADR 0023 §2: the part's group is in <paramref name="catalog"/>, and its section fits the group's kind - a housing's
    /// section in a housing group; no section in a group of devices, accessories or a plugin's kind.
    /// </summary>
    public static IReadOnlyList<ValidationError> Check(Part part, IPartCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(part);
        var subject = $"part:{part.Id}";
        if (ProductGroups.Find(catalog, part.Group) is null)
        {
            return [new("PART_GROUP_UNKNOWN", $"Part '{part.Id}' is in product group '{part.Group}', which no library has.", subject)];
        }

        var section = SectionKind(part);
        var group = ProductGroups.KindOf(catalog, part.Group) ?? PartKind.Device;
        var fits = section == PartKind.Device ? !Sectioned.Contains(group) : section == group;
        return fits ? [] : [new("PART_KIND_GROUP", $"Part '{part.Id}' is a {section} but its group '{part.Group}' holds {group} parts.", subject)];
    }

    /// <summary>The kinds whose parts carry a harness section.</summary>
    private static readonly PartKind[] Sectioned = [PartKind.Housing, PartKind.Terminal, PartKind.Seal, PartKind.Wire, PartKind.Cable];
}
