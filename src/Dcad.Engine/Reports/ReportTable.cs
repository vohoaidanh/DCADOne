// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Engine.Reports;

/// <summary>What a report cell holds: text (<see cref="string"/>), a number (<see cref="double"/>), a count
/// (<see cref="int"/>) or a yes / no (<see cref="bool"/>, written by each renderer in its own way).</summary>
public enum ReportValueKind
{
    Text,
    Number,
    Count,
    Boolean,
}

/// <summary>A column of a report: a stable key (the header is the renderer's, in the chosen language) and its kind.</summary>
public sealed record ReportColumn(string Key, ReportValueKind Kind);

/// <summary>
/// RP-03: one report as plain rows - derived from the document, never stored, no UI types. A cell is null, a
/// <see cref="string"/>, a <see cref="double"/>, an <see cref="int"/> or a <see cref="bool"/> after its column's kind.
/// </summary>
public sealed record ReportTable(string Id, IReadOnlyList<ReportColumn> Columns, IReadOnlyList<IReadOnlyList<object?>> Rows)
{
    /// <summary>The index of the column <paramref name="key"/>; -1 when the report has no such column.</summary>
    public int ColumnIndex(string key)
    {
        for (var i = 0; i < Columns.Count; i++)
        {
            if (string.Equals(Columns[i].Key, key, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }
}

/// <summary>The reports dcad builds (RP-03); a plugin's report has an id of its own.</summary>
public static class ReportIds
{
    public const string Devices = "devices";

    public const string Wires = "wires";

    public const string Bom = "bom";

    /// <summary>CR-31: every channel of every controller (<see cref="Electrical.IoList"/>).</summary>
    public const string IoList = "io-list";

    /// <summary>CR-31: every pin of every controller (<see cref="Electrical.Pinout"/>).</summary>
    public const string Pinout = "pinout";

    /// <summary>CR-31: the vehicle networks (CAN, LIN…) with their members.</summary>
    public const string Networks = "networks";

    /// <summary>dcad's reports in the order an export lists them.</summary>
    public static IReadOnlyList<string> All { get; } = [Devices, Wires, Bom, IoList, Pinout, Networks];
}
