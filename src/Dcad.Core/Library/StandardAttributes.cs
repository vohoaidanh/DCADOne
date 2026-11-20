// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Library;

/// <summary>
/// CR-19: the attribute keys every dcad library shares, with their quantity, so a value reads with its unit on any machine
/// (a project's PDF is the same everywhere). A library's <c>attribute-defs.json</c> may say more about them (categories,
/// required); a key not listed here is defined by a library or by the part itself.
/// </summary>
public static class StandardAttributes
{
    public static IReadOnlyList<AttributeDef> All { get; } =
    [
        Number("rating", Quantities.Current, "Rating", "Dòng định mức"),
        Number("ratedCurrent", Quantities.Current, "Rated current", "Dòng tải"),
        Number("power", Quantities.Power, "Power", "Công suất"),
        Number("voltage", Quantities.Voltage, "Voltage", "Điện áp"),
        Number("capacity", Quantities.Charge, "Capacity", "Dung lượng"),
        Number("coilVoltage", Quantities.Voltage, "Coil voltage", "Điện áp cuộn"),
        Number("contactRating", Quantities.Current, "Contact rating", "Dòng tiếp điểm"),
        Number("resistance", Quantities.Resistance, "Resistance", "Điện trở"),
        Number("capacitance", Quantities.Capacitance, "Capacitance", "Điện dung"),
    ];

    public static AttributeDef? Find(string key) => All.FirstOrDefault(d => d.Key == key);

    private static AttributeDef Number(string key, Quantity quantity, string en, string vi) => new(key, AttributeKind.Number)
    {
        Quantity = quantity.Id,
        Names = ValueDictionary.Create([new KeyValuePair<string, string>("en", en), new KeyValuePair<string, string>("vi", vi)]),
    };
}
