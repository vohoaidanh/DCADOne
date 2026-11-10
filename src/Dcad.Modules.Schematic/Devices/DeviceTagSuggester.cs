// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core.Library;

namespace Dcad.Modules.Schematic.Devices;

/// <summary>
/// Suggests the next free device tag for a part category: the IEC 81346 letter recommended (not
/// enforced) by docs/04-domain-model.md section 2 plus the next number after the highest one already
/// used with that prefix (K1, K2 exist -> K3). The user can always overwrite the suggestion.
/// </summary>
public static class DeviceTagSuggester
{
    private static readonly Dictionary<PartCategory, string> Prefixes = new()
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

    public static string PrefixFor(PartCategory category) => Prefixes.GetValueOrDefault(category, "A");

    /// <summary>The prefix of a part's devices: the part's own <see cref="Part.TagPrefix"/>, else its category's (SF-09).</summary>
    public static string PrefixFor(Part part)
    {
        ArgumentNullException.ThrowIfNull(part);
        return part.TagPrefix ?? PrefixFor(part.Category);
    }

    public static string Suggest(Part part, IEnumerable<string> existingTags)
    {
        ArgumentNullException.ThrowIfNull(part);
        return Suggest(PrefixFor(part), existingTags);
    }

    public static string Suggest(PartCategory category, IEnumerable<string> existingTags) =>
        Suggest(PrefixFor(category), existingTags);

    private static string Suggest(string prefix, IEnumerable<string> existingTags)
    {
        ArgumentNullException.ThrowIfNull(existingTags);
        var highest = 0;
        // Case-insensitive like DocumentValidator's DEVICE_TAG_DUPLICATE: "k1" already takes "K1".
        foreach (var raw in existingTags)
        {
            var tag = raw.Trim();
            if (tag.Length > prefix.Length
                && tag.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                && int.TryParse(tag.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var number))
            {
                highest = Math.Max(highest, number);
            }
        }

        return prefix + (highest + 1).ToString(CultureInfo.InvariantCulture);
    }
}
