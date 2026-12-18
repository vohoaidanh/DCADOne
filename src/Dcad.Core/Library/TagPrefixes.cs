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

    /// <summary>The prefix of the group, else of the nearest group above it that has one, else "A".</summary>
    public static string For(ProductGroupId group)
    {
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
    public static string For(IPartCatalog catalog, FunctionTypeId type) => For(ProductGroups.StartingWith(catalog, type) ?? ProductGroupId.Generic);

    /// <summary>The prefix of a part's devices: the part's own <see cref="Part.TagPrefix"/>, else its group's (SF-09).</summary>
    public static string For(Part part)
    {
        ArgumentNullException.ThrowIfNull(part);
        return part.TagPrefix ?? For(part.Group);
    }
}
