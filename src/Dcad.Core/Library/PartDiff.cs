// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Library;

/// <summary>A pin that took a new designation (or port) between two versions of a part.</summary>
public sealed record PinRename(LocalPinRef From, LocalPinRef To);

/// <summary>
/// What changed between two versions of a part (D-79, pulled forward by CR-14 for the save preview, K-06): pins renamed,
/// removed and added, and whether the links, the symbol maps or the plain fields changed. Derived, never stored.
/// </summary>
public sealed record PartDiff(
    IReadOnlyList<PinRename> Renamed,
    IReadOnlyList<LocalPinRef> Removed,
    IReadOnlyList<LocalPinRef> Added,
    bool LinksChanged,
    bool SymbolsChanged,
    bool FieldsChanged)
{
    /// <summary>Each pin of the old version that stays, with its pin in the new one (what a device re-pins by).</summary>
    public ValueDictionary<LocalPinRef, LocalPinRef> PinMap { get; init; } = ValueDictionary<LocalPinRef, LocalPinRef>.Empty;

    /// <summary>A device using the part would need re-pinning (a pin renamed or removed; an added pin needs nothing).</summary>
    public bool PinsChanged => Renamed.Count > 0 || Removed.Count > 0 || Added.Count > 0;

    public bool IsEmpty => !PinsChanged && !LinksChanged && !SymbolsChanged && !FieldsChanged;

    /// <summary>
    /// Compares by port and pin designation. A pin whose designation the new version no longer has, at a place of its port
    /// where the new version has a pin the old one did not, with the same name, was renamed (the editor renames in place;
    /// LB-30); other pins that went are removed, other new ones added.
    /// </summary>
    public static PartDiff Compare(Part old, Part @new)
    {
        ArgumentNullException.ThrowIfNull(old);
        ArgumentNullException.ThrowIfNull(@new);
        var renamed = new List<PinRename>();
        var removed = new List<LocalPinRef>();
        var added = new List<LocalPinRef>();
        var map = new Dictionary<LocalPinRef, LocalPinRef>();
        foreach (var oldPort in old.ConnectionPoints)
        {
            var newPort = @new.ConnectionPoints.FirstOrDefault(p => p.Id == oldPort.Id);
            var newIds = newPort?.Pins.Select(p => p.Id).ToHashSet(StringComparer.Ordinal) ?? [];
            var oldIds = oldPort.Pins.Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
            for (var i = 0; i < oldPort.Pins.Count; i++)
            {
                var from = new LocalPinRef(oldPort.Id, oldPort.Pins[i].Id);
                if (newIds.Contains(from.Pin))
                {
                    map[from] = from;
                }
                else if (newPort is not null && i < newPort.Pins.Count && !oldIds.Contains(newPort.Pins[i].Id) && newPort.Pins[i].Name == oldPort.Pins[i].Name)
                {
                    var to = new LocalPinRef(newPort.Id, newPort.Pins[i].Id);
                    renamed.Add(new PinRename(from, to));
                    map[from] = to;
                }
                else
                {
                    removed.Add(from);
                }
            }
        }

        var targets = map.Values.ToHashSet();
        added.AddRange(@new.ConnectionPoints.SelectMany(p => p.Pins.Select(pin => new LocalPinRef(p.Id, pin.Id))).Where(p => !targets.Contains(p)));
        var pinFieldsChanged = map.Any(m => !(Find(old, m.Key) with { Id = string.Empty }).Equals(Find(@new, m.Value) with { Id = string.Empty }));
        return new PartDiff(renamed, removed, added, !old.InternalLinks.Equals(@new.InternalLinks) || old.DynamicLinks != @new.DynamicLinks,
            !old.Functions.Equals(@new.Functions), pinFieldsChanged || !Plain(old).Equals(Plain(@new)))
        {
            PinMap = ValueDictionary.Create(map),
        };
    }

    private static PinDef Find(Part part, LocalPinRef pin) => part.ConnectionPoints.First(p => p.Id == pin.Port).Pins.First(p => p.Id == pin.Pin);

    // The part without its pins and what the other flags compare (and without its revision, which a save sets).
    private static Part Plain(Part part) => part with
    {
        ConnectionPoints = [.. part.ConnectionPoints.Select(p => p with { Pins = [] })],
        InternalLinks = [],
        DynamicLinks = default,
        Functions = [],
        Revision = 0,
    };
}
