// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Text.RegularExpressions;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Model;

namespace Dcad.Modules.Schematic.Devices;

/// <summary>How RETAG walks the pages (DP-08).</summary>
public enum RetagOrder
{
    /// <summary>Left to right, then top to bottom.</summary>
    LeftToRight,

    /// <summary>Top to bottom, then left to right.</summary>
    TopToBottom,
}

/// <summary>One tag RETAG changes.</summary>
public sealed record RetagChange(DeviceId Device, string From, string To);

/// <summary>
/// DP-08 Renumber tags, plain C#: per tag prefix (the letters before the trailing number), the devices asked for are
/// ordered by page number, then by where their first placed symbol is in the chosen order, and numbered from the start;
/// a number a device outside the set has is skipped. Unplaced devices and tags with no trailing number keep their tags.
/// With <c>closeGaps</c> off each prefix starts from its own lowest number instead of the start.
/// </summary>
public static partial class Retag
{
    public static IReadOnlyList<RetagChange> Plan(ProjectDocument document, IReadOnlyCollection<DeviceId> devices, RetagOrder order, int start, bool closeGaps = true)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(devices);
        var chosen = devices.Where(document.Devices.ContainsKey).ToHashSet();
        var firstPlace = new Dictionary<DeviceId, (int Page, Point2 At)>();
        foreach (var sheet in document.Sheets.Values.OrderBy(s => s.Number))
        {
            foreach (var symbol in sheet.Symbols.Values)
            {
                if (chosen.Contains(symbol.DeviceId) && (!firstPlace.TryGetValue(symbol.DeviceId, out var known) || Before((sheet.Number, symbol.Position), known, order)))
                {
                    firstPlace[symbol.DeviceId] = (sheet.Number, symbol.Position);
                }
            }
        }

        var changes = new List<RetagChange>();
        var groups = chosen.Where(firstPlace.ContainsKey).Select(id => document.Devices[id])
            .Select(d => (Device: d, Split: Split(d.Tag))).Where(x => x.Split is not null)
            .GroupBy(x => x.Split!.Value.Prefix, StringComparer.Ordinal);
        foreach (var group in groups)
        {
            var others = document.Devices.Values.Where(d => !chosen.Contains(d.Id)).Select(d => d.Tag).ToHashSet(StringComparer.Ordinal);
            var number = closeGaps ? start : group.Min(x => x.Split!.Value.Number);
            foreach (var (device, _) in group.OrderBy(x => firstPlace[x.Device.Id].Page).ThenBy(x => Key(firstPlace[x.Device.Id].At, order)).ThenBy(x => Second(firstPlace[x.Device.Id].At, order)))
            {
                while (others.Contains(group.Key + number.ToString(CultureInfo.InvariantCulture)))
                {
                    number++; // taken by a device outside the set
                }

                var tag = group.Key + number.ToString(CultureInfo.InvariantCulture);
                if (tag != device.Tag)
                {
                    changes.Add(new RetagChange(device.Id, device.Tag, tag));
                }

                number++;
            }
        }

        return changes;
    }

    /// <summary>The one step of <paramref name="changes"/>: every tag goes through a temporary one first, so K3 → K1 and
    /// K1 → K3 never meet.</summary>
    public static IDocumentCommand Command(IReadOnlyList<RetagChange> changes, string description)
    {
        ArgumentNullException.ThrowIfNull(changes);
        IDocumentCommand[] commands =
        [
            .. changes.Select((c, i) => (IDocumentCommand)new RenameDeviceTag(c.Device, $"~retag-{i.ToString(CultureInfo.InvariantCulture)}")),
            .. changes.Select(c => (IDocumentCommand)new RenameDeviceTag(c.Device, c.To)),
        ];
        return new Transaction(description, commands);
    }

    /// <summary>"K12" → ("K", 12); null when the tag has no trailing number or nothing before it.</summary>
    public static (string Prefix, int Number)? Split(string tag)
    {
        var match = TrailingNumber().Match(tag ?? string.Empty);
        return match.Success && int.TryParse(match.Groups[2].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? (match.Groups[1].Value, n) : null;
    }

    private static double Key(Point2 at, RetagOrder order) => order == RetagOrder.LeftToRight ? at.X : at.Y;

    private static double Second(Point2 at, RetagOrder order) => order == RetagOrder.LeftToRight ? at.Y : at.X;

    private static bool Before((int Page, Point2 At) a, (int Page, Point2 At) b, RetagOrder order) =>
        a.Page != b.Page ? a.Page < b.Page : Key(a.At, order) != Key(b.At, order) ? Key(a.At, order) < Key(b.At, order) : Second(a.At, order) < Second(b.At, order);

    [GeneratedRegex(@"^(.*?[^0-9])([0-9]+)$")]
    private static partial Regex TrailingNumber();
}
