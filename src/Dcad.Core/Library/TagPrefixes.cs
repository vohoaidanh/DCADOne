// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Library;

/// <summary>
/// The device tag letter of a part category: the IEC 81346 letter recommended (not enforced) by docs/04-domain-model.md
/// section 2, "A" for any other. One table for every module - the Schematic module suggests tags with it, the part
/// editor shows it as the placeholder of an empty <see cref="Part.TagPrefix"/> (PE-04).
/// </summary>
public static class TagPrefixes
{
    /// <summary>For a catalog that does not say (a group a missing library brought): dcad's own letters.</summary>
    private static readonly Dictionary<ProductGroupId, string> ByCategory = new()
    {
        [ProductGroupId.Relay] = "K",
        [ProductGroupId.Fuse] = "F",
        [ProductGroupId.Switch] = "S",
        [ProductGroupId.Lamp] = "E",
        [ProductGroupId.Motor] = "M",
        [ProductGroupId.Actuator] = "M",
        [ProductGroupId.Sensor] = "B",
        [ProductGroupId.Battery] = "G",
        [ProductGroupId.GroundPoint] = "GP",
        [ProductGroupId.Splice] = "SP",
        [ProductGroupId.InlineConnector] = "X",
    };

    /// <summary>The prefix the libraries give the group or the nearest group above it (<see cref="ProductGroups.TagPrefixOf"/>);
    /// "A" when nothing says.</summary>
    public static string For(IPartCatalog catalog, ProductGroupId group)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        if (ProductGroups.TagPrefixOf(catalog, group) is { } own)
        {
            return own;
        }

        for (ProductGroupId? at = group; at is { } step; at = step.Parent)
        {
            if (ByCategory.TryGetValue(step, out var prefix))
            {
                return prefix;
            }
        }

        return "A";
    }

    /// <summary>The prefix of a device that starts with a function of this type: the product group a part of it starts in.</summary>
    public static string For(IPartCatalog catalog, FunctionTypeId type) => For(catalog, ProductGroups.StartingWith(catalog, type) ?? ProductGroupId.Generic);

    /// <summary>The prefix of a part's devices: the part's own <see cref="Part.TagPrefix"/>, else its group's (SF-09).</summary>
    public static string For(IPartCatalog catalog, Part part)
    {
        ArgumentNullException.ThrowIfNull(part);
        return part.TagPrefix ?? For(catalog, part.Group);
    }
}
