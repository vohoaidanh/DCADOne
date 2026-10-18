// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Library;

/// <summary>
/// Parts shipped with dcad (docs/04-domain-model.md section 6). Lowest resolution priority. The generic
/// placeholders are <see cref="Completeness.Partial"/>: their connector ports have no mating part.
/// </summary>
public static class BuiltInParts
{
    public static PartId Splice { get; } = PartId.Parse("dcad/splice");

    public static PartId GroundPoint { get; } = PartId.Parse("dcad/ground-point");

    public static PartId InlineConnector { get; } = PartId.Parse("dcad/inline-connector");

    public static PartId Generic2Pin { get; } = PartId.Parse("dcad/generic-2pin");

    public static PartId GenericDevice { get; } = PartId.Parse("dcad/generic-device");

    public static ValueList<Part> All { get; } =
    [
        Create(Splice, "Splice", PartCategory.Splice, DynamicLinkRule.ShortWithinPort,
            new PortDef { Id = "P", Kind = PortKind.Solder, IsDynamic = true }),
        Create(GroundPoint, "Body ground point", PartCategory.GroundPoint, DynamicLinkRule.ShortWithinPort,
            new PortDef { Id = "P", Kind = PortKind.Stud, IsDynamic = true }),
        Create(InlineConnector, "Inline connector (two harness halves)", PartCategory.InlineConnector, DynamicLinkRule.ShortAcrossPortsByIndex,
            new PortDef { Id = "M", Kind = PortKind.Connector, IsDynamic = true },
            new PortDef { Id = "F", Kind = PortKind.Connector, IsDynamic = true }),
        Create(Generic2Pin, "Generic two-pin device", PartCategory.Generic, DynamicLinkRule.None,
            new PortDef { Id = "P", Pins = [new PinDef { Id = "1" }, new PinDef { Id = "2" }] }) with { Completeness = Completeness.Partial },
        Create(GenericDevice, "Generic device (choose pin count)", PartCategory.Generic, DynamicLinkRule.None,
            new PortDef { Id = "P", IsDynamic = true }) with { Completeness = Completeness.Partial },
    ];

    public static InMemoryPartCatalog Catalog { get; } = new(All);

    private static Part Create(PartId id, string description, PartCategory category, DynamicLinkRule links, params PortDef[] ports) =>
        new()
        {
            Id = id,
            Manufacturer = "dcad",
            Mpn = id.Mpn,
            Description = description,
            Category = category,
            Ports = ValueList.From(ports),
            DynamicLinks = links,
            Completeness = Completeness.Complete,
            Provenance = new Provenance("built-in") { License = "MPL-2.0" },
        };
}
