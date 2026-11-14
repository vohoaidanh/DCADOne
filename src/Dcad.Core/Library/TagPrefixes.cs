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
    private static readonly Dictionary<PartCategory, string> ByCategory = new()
    {
        [PartCategory.Relay] = "K",
        [PartCategory.Fuse] = "F",
        [PartCategory.Switch] = "S",
        [PartCategory.Lamp] = "E",
        [PartCategory.Motor] = "M",
        [PartCategory.Actuator] = "M",
        [PartCategory.Sensor] = "B",
        [PartCategory.Battery] = "G",
        [PartCategory.GroundPoint] = "GP",
        [PartCategory.Splice] = "SP",
        [PartCategory.InlineConnector] = "X",
    };

    public static string For(PartCategory category) => ByCategory.GetValueOrDefault(category, "A");

    /// <summary>The prefix of a part's devices: the part's own <see cref="Part.TagPrefix"/>, else its category's (SF-09).</summary>
    public static string For(Part part)
    {
        ArgumentNullException.ThrowIfNull(part);
        return part.TagPrefix ?? For(part.Category);
    }
}
