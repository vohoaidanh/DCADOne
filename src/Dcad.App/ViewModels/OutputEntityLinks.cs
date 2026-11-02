// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text.RegularExpressions;
using Dcad.Core;
using Dcad.Core.Model;

namespace Dcad.App.ViewModels;

/// <summary>Finds what a message names (SH-12), so any message can link it, whoever wrote it: a device's tag, alone or
/// leading a pin (<c>K1</c>, <c>K1.X1.86</c>), and a number after the word "wire" (<c>wire 14</c>). The lookups are built
/// once per snapshot, the first time a message needs them.</summary>
public sealed partial class OutputEntityLinks
{
    private static readonly string[] WireWords = ["wire", "dây"];

    private ProjectDocument? _indexed;
    private Dictionary<string, DeviceId> _devices = [];
    private Dictionary<string, WireId> _wires = [];

    /// <summary>The message in pieces; all of it one plain piece when it names nothing.</summary>
    public IReadOnlyList<OutputLinePart> Split(string message, ProjectDocument? document)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (document is null)
        {
            return [new OutputLinePart(message)];
        }

        Index(document);
        var parts = new List<OutputLinePart>();
        var position = 0;
        string? previous = null;
        foreach (Match match in Word().Matches(message))
        {
            var word = match.Value.TrimEnd('.'); // the end of a sentence
            if (Find(word, previous) is { } entity)
            {
                if (match.Index > position)
                {
                    parts.Add(new OutputLinePart(message[position..match.Index]));
                }

                parts.Add(new OutputLinePart(word, entity));
                position = match.Index + word.Length;
            }

            previous = word;
        }

        if (position < message.Length)
        {
            parts.Add(new OutputLinePart(message[position..]));
        }

        return parts;
    }

    private EntityRef? Find(string word, string? previous)
    {
        if (previous is not null
            && WireWords.Contains(previous, StringComparer.OrdinalIgnoreCase)
            && _wires.TryGetValue(word, out var wire))
        {
            return EntityRef.Of(wire);
        }

        if (_devices.TryGetValue(word, out var device))
        {
            return EntityRef.Of(device);
        }

        var dot = word.IndexOf('.', StringComparison.Ordinal);
        return dot > 0 && _devices.TryGetValue(word[..dot], out device) ? EntityRef.Of(device) : null;
    }

    private void Index(ProjectDocument document)
    {
        if (ReferenceEquals(_indexed, document))
        {
            return;
        }

        _indexed = document;
        _devices = new Dictionary<string, DeviceId>(document.Devices.Count, StringComparer.Ordinal);
        foreach (var device in document.Devices.Values)
        {
            _devices.TryAdd(device.Tag, device.Id);
        }

        _wires = new Dictionary<string, WireId>(document.Wires.Count, StringComparer.Ordinal);
        foreach (var wire in document.Wires.Values)
        {
            _wires.TryAdd(wire.Number, wire.Id);
        }
    }

    [GeneratedRegex(@"[^\s,;:()\[\]?!'""]+", RegexOptions.CultureInvariant)]
    private static partial Regex Word();
}
