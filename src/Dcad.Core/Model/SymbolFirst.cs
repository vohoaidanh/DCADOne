// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core.Collections;
using Dcad.Core.Library;

namespace Dcad.Core.Model;

/// <summary>
/// ADR 0023 §3: a symbol drawn first makes a function of its block on a device with no part (EPLAN: a device needs no
/// part). The function's points are the symbol's pins, kept as the device's pins on port <see cref="Port"/>; a name the
/// device already uses gets a counter (<c>1.2</c>).
/// </summary>
public static class SymbolFirst
{
    /// <summary>The port the pins of functions drawn first are on.</summary>
    public const string Port = "P";

    /// <summary>The id and the function <paramref name="symbol"/> adds to <paramref name="device"/> (nothing is written).</summary>
    public static (string Id, DeviceFunction Function) Function(ProjectDocument document, IPartCatalog catalog, Device device, LibrarySymbol symbol)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(symbol);
        var type = FunctionTypes.ForSymbol(symbol);
        var used = device.Functions.Values.SelectMany(f => f.Points.Values).Where(p => p.Port == Port).Select(p => p.Pin).ToHashSet(StringComparer.Ordinal);
        var suffix = string.Empty;
        for (var n = 2; symbol.Pins.Any(p => used.Contains(p.Id + suffix)); n++)
        {
            suffix = "." + n.ToString(CultureInfo.InvariantCulture);
        }

        var points = ValueDictionary.Create(symbol.Pins.Select(p => new KeyValuePair<string, LocalPinRef>(p.Id, new LocalPinRef(Port, p.Id + suffix))));
        return (NextId(device, type), new DeviceFunction { Type = type, Points = points });
    }

    /// <summary>A free function id named after <paramref name="type"/> (<c>fuse</c>, then <c>fuse2</c>).</summary>
    public static string NextId(Device device, FunctionTypeId type)
    {
        ArgumentNullException.ThrowIfNull(device);
        var name = type.Value[(type.Value.LastIndexOf('/') + 1)..];
        var id = name;
        for (var n = 2; device.Functions.ContainsKey(id); n++)
        {
            id = name + n.ToString(CultureInfo.InvariantCulture);
        }

        return id;
    }
}
