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
        ArgumentNullException.ThrowIfNull(symbol);
        return Make(device, FunctionTypes.ForSymbol(symbol), [.. symbol.Pins.Select(p => p.Id)]);
    }

    /// <summary>
    /// P8: the id and the function of <paramref name="block"/> added to <paramref name="device"/> with no symbol (*Add function…*):
    /// its required points, or <paramref name="count"/> for a dynamic block (nothing is written).
    /// </summary>
    public static (string Id, DeviceFunction Function) Function(Device device, FunctionDefinition block, int count = 2)
    {
        ArgumentNullException.ThrowIfNull(block);
        return Make(device, block.Id, block.IsDynamic ? block.PointNames(count) : [.. block.Points.Where(p => !block.Optional.Contains(p))]);
    }

    private static (string Id, DeviceFunction Function) Make(Device device, FunctionTypeId type, IReadOnlyList<string> pins)
    {
        ArgumentNullException.ThrowIfNull(device);
        var used = device.Functions.Values.SelectMany(f => f.Points.Values).Where(p => p.Port == Port).Select(p => p.Pin).ToHashSet(StringComparer.Ordinal);
        var suffix = string.Empty;
        for (var n = 2; pins.Any(p => used.Contains(p + suffix)); n++)
        {
            suffix = "." + n.ToString(CultureInfo.InvariantCulture);
        }

        var points = ValueDictionary.Create(pins.Select(p => new KeyValuePair<string, LocalPinRef>(p, new LocalPinRef(Port, p + suffix))));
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
