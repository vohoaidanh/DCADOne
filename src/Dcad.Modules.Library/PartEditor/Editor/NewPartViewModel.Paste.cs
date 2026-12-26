// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Library.PartEditor.Editing;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>CR-56: the pin table of a datasheet pasted into the table of a controller, each pin becoming what it is called.</summary>
public sealed partial class NewPartViewModel
{
    /// <summary>What the last paste did; null before one, and once something else is added.</summary>
    [ObservableProperty]
    private string? _pasteText;

    /// <summary>Adds the copied rows. A pin the table has already is changed; the lines that did not say what they are are left selected,
    /// so their type is chosen once for all of them. Pins that name no connector are on the one shown in the line that adds.</summary>
    public void PastePins(string? text)
    {
        var rows = PinTable.Read(text ?? string.Empty);
        if (rows.Count == 0 || !ShowsChannels || _channelTypes.FirstOrDefault(t => t.IsPlain) is not { } plain)
        {
            PasteText = LibraryStrings.ChannelsPasteNothing;
            return;
        }

        var pins = new List<(LocalPinRef At, string Name, string Current, IReadOnlyList<ChannelType> Kinds)>();
        foreach (var row in rows)
        {
            var connector = row.Connector.Length > 0 ? row.Connector : NewChannels.Connector.Trim() is { Length: > 0 } shown ? shown : null;
            var typed = PinKinds.Of(row.Type, _channelTypes);
            var kinds = typed.Count > 0 ? typed : PinKinds.Of(row.Name, _channelTypes);
            pins.AddRange((ChannelSeries.Pins(row.Pin) ?? []).Select(pin => (Names.Read(pin, connector), row.Name, row.MaxCurrent, kinds)));
        }

        pins = [.. pins.DistinctBy(p => p.At)];
        var kept = 0;
        var asked = new List<PartChannelViewModel>();
        _filling = true;
        try
        {
            foreach (var line in Lines(pins, plain))
            {
                var held = Channels.Where(c => c.Pins.Any(p => line.Pins.Contains(Names.Read(p)))).ToList();
                if (held.Exists(c => c.Pins.Any(p => !line.Pins.Contains(Names.Read(p)))) || Pieces.SelectMany(p => p.Points).Any(p => p.Pin.Trim().Length > 0 && line.Pins.Contains(Names.Read(p.Pin))))
                {
                    kept += line.Pins.Count;
                    continue;
                }

                if (held is [var one] && line.Pins.Count == 1)
                {
                    one.Name = line.Name.Length > 0 ? line.Name : one.Name;
                    one.Type = line.Known ? line.Type : one.Type;
                    Set(one, line.Current);
                    continue;
                }

                held.ForEach(c => Channels.Remove(c));
                var function = new PartFunction
                {
                    Id = line.Type.Type.Id.Id,
                    Type = line.Type.Type.Id,
                    Name = line.Name,
                    Points = ValueDictionary.Create(line.Type.PointsFor(line.Pins.Count)!.Zip(line.Pins, (point, pin) => new KeyValuePair<string, LocalPinRef>(point, pin))),
                };
                var added = AddChannel(function, line.Type, isNew: true);
                foreach (var also in line.Also)
                {
                    added.SetAlso(also, on: true);
                }

                Set(added, line.Current);
                if (!line.Known)
                {
                    asked.Add(added);
                }
            }
        }
        finally
        {
            _filling = false;
        }

        PickedChannels.Clear();
        asked.ForEach(PickedChannels.Add);
        NewChannels.Propose();
        Update();
        PasteText = asked.Count > 0 ? LibraryStrings.Format(LibraryStrings.ChannelsPastedUnknown, pins.Count - kept, asked.Count)
            : kept > 0 ? LibraryStrings.Format(LibraryStrings.ChannelsPastedKept, pins.Count - kept, kept)
            : LibraryStrings.Format(LibraryStrings.ChannelsPasted, pins.Count);

        void Set(PartChannelViewModel channel, string current)
        {
            if (current.Length > 0 && channel.HasMaxCurrent && _maxCurrent?.ParseValue(current) is not null)
            {
                channel.MaxCurrent = current;
            }
        }
    }

    private sealed record PastedLine(ChannelType Type, IReadOnlyList<ChannelType> Also, string Name, IReadOnlyList<LocalPinRef> Pins, string Current, bool Known);

    /// <summary>A line per pin, but the two pins of a bus on one.</summary>
    private static IEnumerable<PastedLine> Lines(IReadOnlyList<(LocalPinRef At, string Name, string Current, IReadOnlyList<ChannelType> Kinds)> pins, ChannelType plain)
    {
        var done = new HashSet<LocalPinRef>();
        foreach (var pin in pins)
        {
            if (!done.Add(pin.At))
            {
                continue;
            }

            var kind = pin.Kinds.Count > 0 ? pin.Kinds[0] : null;
            if (kind is { Needed: ["H", "L"] })
            {
                var side = PinKinds.SideOf(pin.Name);
                var other = side is not { } mine ? default
                    : pins.FirstOrDefault(p => !done.Contains(p.At) && p.Kinds.Count > 0 && p.Kinds[0] == kind && PinKinds.SideOf(p.Name) is { } far && far.Point != mine.Point
                        && string.Equals(far.Bus, mine.Bus, StringComparison.OrdinalIgnoreCase));
                if (side is { } first && other.Name is not null)
                {
                    done.Add(other.At);
                    yield return new PastedLine(kind, [], first.Bus, first.Point == "H" ? [pin.At, other.At] : [other.At, pin.At], string.Empty, Known: true);
                    continue;
                }
            }

            // A kind that takes more pins than one (half of a bus) cannot be made of this pin alone.
            yield return kind is null || kind.PointsFor(1) is null
                ? new PastedLine(plain, [], pin.Name, [pin.At], string.Empty, Known: false)
                : new PastedLine(kind, [.. pin.Kinds.Skip(1)], pin.Name, [pin.At], pin.Current, Known: true);
        }
    }
}
