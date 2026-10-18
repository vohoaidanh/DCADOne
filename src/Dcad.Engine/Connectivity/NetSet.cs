// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;

namespace Dcad.Engine.Connectivity;

/// <summary>
/// All nets of one NetBuilder.Build run, with lookups by pin and by wire. The pin/wire indexes are
/// plain hash dictionaries (not ValueDictionary): NetSet is derived, never persisted and never compared
/// for equality, so it does not need ValueDictionary's ordered-tree structural-equality guarantees, and
/// a hash index keeps lookups at O(1) for the 50k-pin performance budget (docs/06 section 1).
/// </summary>
public sealed class NetSet
{
    private readonly Dictionary<PinRef, Net> _byPin;
    private readonly Dictionary<WireId, Net> _byWire;

    private NetSet(ValueList<Net> all, Dictionary<PinRef, Net> byPin, Dictionary<WireId, Net> byWire)
    {
        All = all;
        _byPin = byPin;
        _byWire = byWire;
    }

    /// <summary>All nets, sorted by NetId.</summary>
    public ValueList<Net> All { get; }

    public Net? TryGetByPin(PinRef pin) => _byPin.TryGetValue(pin, out var net) ? net : null;

    public Net? TryGetByWire(WireId wire) => _byWire.TryGetValue(wire, out var net) ? net : null;

    internal static NetSet Create(IEnumerable<Net> nets)
    {
        var ordered = ValueList.From(nets.OrderBy(n => n.Id.Value, StringComparer.Ordinal));
        var byPin = new Dictionary<PinRef, Net>();
        var byWire = new Dictionary<WireId, Net>();
        foreach (var net in ordered)
        {
            foreach (var pin in net.Members)
            {
                byPin[pin] = net;
            }

            foreach (var wire in net.WireIds)
            {
                byWire[wire] = net;
            }
        }

        return new NetSet(ordered, byPin, byWire);
    }
}
