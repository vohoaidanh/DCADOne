// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.IO.Project.Library;

/// <summary>
/// CR-19: attribute keys written before the keys stopped naming their unit, read under their new key (no migrator, CR-04;
/// a file is written with the new keys the next time it is saved).
/// </summary>
internal static class LegacyAttributes
{
    private static readonly Dictionary<string, string> Renamed = new(StringComparer.Ordinal)
    {
        ["ratingA"] = "rating",
        ["ratedCurrentA"] = "ratedCurrent",
        ["powerW"] = "power",
        ["capacityAh"] = "capacity",
    };

    public static string Key(string key) => Renamed.GetValueOrDefault(key, key);

    public static ValueDictionary<string, string> Keys(ValueDictionary<string, string> attributes) =>
        attributes.Keys.Any(Renamed.ContainsKey)
            ? ValueDictionary.Create(attributes.GroupBy(a => Key(a.Key), StringComparer.Ordinal).Select(g => new KeyValuePair<string, string>(g.Key, g.First().Value)))
            : attributes;
}
