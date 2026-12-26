// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;

namespace Dcad.Modules.Library.PartEditor.Editing;

/// <summary>
/// CR-53: how New part writes a pin. <c>5</c> is on the part's first connector; <c>X2.5</c> is pin 5 of the connector X2, which the part
/// has as soon as a pin names it. A part that came with several connectors says the connector of every pin.
/// </summary>
/// <param name="Ports">The connectors the part started with, in their order.</param>
public sealed record PinNames(IReadOnlyList<string> Ports)
{
    public string First { get; } = Ports.Count > 0 ? Ports[0] : "P";

    /// <param name="connector">The connector a pin that names none is on; null for the first.</param>
    public LocalPinRef Read(string text, string? connector = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        var pin = text.Trim();
        if (Ports.Where(p => pin.Length > p.Length + 1 && pin.StartsWith(p + ".", StringComparison.Ordinal)).MaxBy(p => p.Length) is { } known)
        {
            return new LocalPinRef(known, pin[(known.Length + 1)..]);
        }

        // A terminal called ".0" names no connector.
        var dot = pin.IndexOf('.', StringComparison.Ordinal);
        return dot > 0 && dot < pin.Length - 1 ? new LocalPinRef(pin[..dot], pin[(dot + 1)..]) : new LocalPinRef(connector ?? First, pin);
    }

    public string Write(LocalPinRef pin) => Ports.Count <= 1 && Read(pin.Pin) == pin ? pin.Pin : pin.ToString();
}
