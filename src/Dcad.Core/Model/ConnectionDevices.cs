// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core.Collections;
using Dcad.Core.Library;

namespace Dcad.Core.Model;

/// <summary>
/// ADR 0023 §3 ("làm giống Capital"): splices, ground points and inline connectors are devices with no part whose functions
/// are connection blocks. A splice or a ground point has one function per place it is drawn, with the points of the wires
/// that land there (pins <c>P.1</c>, <c>P.2</c> … numbered across the device), and its places are one node; an inline
/// connector has one function per mated cavity, point 1 on one half (<c>M.n</c>) and point 2 on the other (<c>F.n</c>).
/// The one place that makes them.
/// </summary>
public static class ConnectionDevices
{
    /// <summary>The port of a splice's or a ground point's pins.</summary>
    public const string Port = "P";

    /// <summary>The port of one half of an inline connector.</summary>
    public const string Male = "M";

    /// <summary>The port of the other half of an inline connector.</summary>
    public const string Female = "F";

    /// <summary>A new splice or ground point drawn in one place with <paramref name="points"/> points (function <c>1</c>).</summary>
    public static Device New(DeviceId id, string tag, FunctionTypeId type, int points)
    {
        var device = new Device { Id = id, Tag = tag };
        return device with { Functions = device.Functions.SetItem("1", Place(device, type, points)) };
    }

    /// <summary>A new inline connector with <paramref name="cavities"/> mated cavities (functions <c>1</c> … <c>n</c>).</summary>
    public static Device Inline(DeviceId id, string tag, int cavities)
    {
        var functions = Enumerable.Range(1, cavities).Select(i =>
        {
            var n = Number(i);
            return new KeyValuePair<string, DeviceFunction>(n, new DeviceFunction
            {
                Type = FunctionTypes.InlineConnector,
                Points = ValueDictionary.Create([new KeyValuePair<string, LocalPinRef>("1", new(Male, n)), new("2", new(Female, n))]),
            });
        });
        return new Device { Id = id, Tag = tag, Functions = ValueDictionary.Create(functions) };
    }

    /// <summary>
    /// One more place of <paramref name="device"/> (a ground point drawn again): a function of <paramref name="type"/> with
    /// <paramref name="points"/> new pins after the device's last.
    /// </summary>
    public static DeviceFunction Place(Device device, FunctionTypeId type, int points)
    {
        ArgumentNullException.ThrowIfNull(device);
        var next = NextPin(device);
        return new DeviceFunction
        {
            Type = type,
            Points = ValueDictionary.Create(Enumerable.Range(1, points)
                .Select(i => new KeyValuePair<string, LocalPinRef>(Number(i), new LocalPinRef(Port, Number(next + i - 1))))),
        };
    }

    /// <summary>The id of the next place of <paramref name="device"/>: the first free number.</summary>
    public static string NextId(Device device)
    {
        ArgumentNullException.ThrowIfNull(device);
        var i = 1;
        while (device.Functions.ContainsKey(Number(i)))
        {
            i++;
        }

        return Number(i);
    }

    /// <summary>True when <paramref name="device"/> has no part and only connection functions (a splice, a ground point, an inline connector).</summary>
    public static bool Is(Device device)
    {
        ArgumentNullException.ThrowIfNull(device);
        return device.Parts.Count == 0 && device.Functions.Count > 0 && device.Functions.Values.All(f => IsConnection(f.Type));
    }

    /// <summary>True when <paramref name="device"/> is a connection device whose functions are of <paramref name="type"/>.</summary>
    public static bool Is(Device device, FunctionTypeId type) => Is(device) && device.Functions.Values.All(f => f.Type == type);

    /// <summary>True for the connection blocks Core knows (splice, ground point, inline connector).</summary>
    public static bool IsConnection(FunctionTypeId type) =>
        type == FunctionTypes.Splice || type == FunctionTypes.GroundPoint || type == FunctionTypes.InlineConnector;

    /// <summary>The product group a connection device stands in (its body's group): splice, ground point or inline
    /// connector; <see cref="ProductGroupId.Generic"/> for any other device with no part.</summary>
    public static ProductGroupId GroupOf(Device device) =>
        !Is(device) ? ProductGroupId.Generic
        : Is(device, FunctionTypes.Splice) ? ProductGroupId.Splice
        : Is(device, FunctionTypes.GroundPoint) ? ProductGroupId.GroundPoint
        : Is(device, FunctionTypes.InlineConnector) ? ProductGroupId.InlineConnector
        : ProductGroupId.Generic;

    private static int NextPin(Device device) =>
        device.Functions.Values.SelectMany(f => f.Points.Values).Where(p => p.Port == Port)
            .Select(p => int.TryParse(p.Pin, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0)
            .DefaultIfEmpty().Max() + 1;

    private static string Number(int i) => i.ToString(CultureInfo.InvariantCulture);
}
