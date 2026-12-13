// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core.Collections;

namespace Dcad.Core.Library;

/// <summary>What a shape edit gives: the changed part, or an error code (<c>PART_PIN_IN_USE</c>, …) and what it is about.</summary>
public sealed record PartShapeEdit(Part? Part, string? Error, string? Subject = null)
{
    public static PartShapeEdit Ok(Part part) => new(part, null);

    public static PartShapeEdit Fail(string error, string? subject = null) => new(null, error, subject);
}

/// <summary>
/// P9 (ADR 0023 §2, §4): the one place that edits a part's pins and functions as data - the Parts page has no drawing canvas.
/// A part's pins are named in one list (<c>port.pin</c> when it has several ports, else the pin alone); a function maps its
/// block's points to them.
/// </summary>
public static class PartShape
{
    /// <summary>The part's pins in order, by the names <see cref="WithPins"/> and <see cref="WithPoints"/> take.</summary>
    public static IReadOnlyList<string> Pins(Part part)
    {
        ArgumentNullException.ThrowIfNull(part);
        var several = PartPins.PortCount(part) > 1;
        return [.. PartPins.Enumerate(part).Select(p => several ? $"{p.Port}.{p.Pin}" : p.Pin)];
    }

    /// <summary>
    /// The part with <paramref name="pins"/> as its pins: a pin kept by name keeps its data, a new name is a new pin. A part with
    /// one port (or none: it gets <c>P</c>) takes plain names; a part with several takes <c>port.pin</c>. A pin a function uses
    /// cannot go (<c>PART_PIN_IN_USE</c>); a name twice is <c>PART_PIN_DUPLICATE</c>. A one-block part's function is written out
    /// first, so a pin added or taken away does not lose it.
    /// </summary>
    public static PartShapeEdit WithPins(Part part, IPartCatalog catalog, IReadOnlyList<string> pins)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(pins);
        part = PartFunctions.WrittenOut(part, catalog);
        var names = pins.Select(p => p.Trim()).Where(p => p.Length > 0).ToList();
        if (names.GroupBy(n => n, StringComparer.Ordinal).FirstOrDefault(g => g.Count() > 1) is { } twice)
        {
            return PartShapeEdit.Fail("PART_PIN_DUPLICATE", twice.Key);
        }

        var several = PartPins.PortCount(part) > 1;
        var refs = new List<LocalPinRef>();
        foreach (var name in names)
        {
            if (!TryRef(part, name, several, out var pin))
            {
                return PartShapeEdit.Fail("PART_PIN_UNKNOWN", name);
            }

            refs.Add(pin);
        }

        foreach (var used in part.Functions.SelectMany(f => f.Points.Values))
        {
            if (!refs.Contains(used))
            {
                return PartShapeEdit.Fail("PART_PIN_IN_USE", several ? $"{used.Port}.{used.Pin}" : used.Pin);
            }
        }

        var ports = part.ConnectionPoints.Count > 0 ? part.ConnectionPoints : [new PortDef { Id = "P", Kind = PortKind.Connector }];
        var changed = ports.Select(port => port with
        {
            Pins = [.. refs.Where(r => r.Port == port.Id).Select(r => port.Pins.FirstOrDefault(p => p.Id == r.Pin) ?? new PinDef { Id = r.Pin })],
        });
        return PartShapeEdit.Ok(part with { ConnectionPoints = [.. changed] });
    }

    /// <summary>
    /// The function <paramref name="functionId"/> with its points on <paramref name="points"/> (point → pin name): every pin
    /// must be the part's (<c>PART_PIN_UNKNOWN</c>) and the block must take the points (<c>PART_FUNCTION_POINTS_TYPE</c>).
    /// </summary>
    public static PartShapeEdit WithPoints(Part part, IPartCatalog catalog, string functionId, IReadOnlyList<(string Point, string Pin)> points)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(points);
        part = PartFunctions.WrittenOut(part, catalog);
        var functions = part.Functions.ToList();
        var at = functions.FindIndex(f => f.Id == functionId);
        if (at < 0)
        {
            return PartShapeEdit.Fail("PART_FUNCTION_UNKNOWN", functionId);
        }

        var several = PartPins.PortCount(part) > 1;
        var map = new List<KeyValuePair<string, LocalPinRef>>();
        foreach (var (point, name) in points)
        {
            if (!TryRef(part, name.Trim(), several, out var pin) || !PartPins.Contains(part, pin))
            {
                return PartShapeEdit.Fail("PART_PIN_UNKNOWN", name.Trim());
            }

            map.Add(new(point.Trim(), pin));
        }

        if (FunctionTypes.Find(catalog, functions[at].Type) is { } block && !block.Accepts(map.Select(m => m.Key)))
        {
            return PartShapeEdit.Fail("PART_FUNCTION_POINTS_TYPE", functionId);
        }

        functions[at] = functions[at] with { Points = ValueDictionary.Create(map) };
        return PartShapeEdit.Ok(part with { Functions = [.. functions] });
    }

    /// <summary>The part with one more function of <paramref name="type"/>, each of its points on a new pin numbered after the
    /// part's highest number (a dynamic block its least points).</summary>
    public static Part WithFunction(Part part, IPartCatalog catalog, FunctionTypeId type)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(catalog);
        part = PartFunctions.WrittenOut(part, catalog);
        var block = FunctionTypes.Find(catalog, type);
        var points = block?.PointNames(block.MinPoints ?? 0) ?? [];
        var functions = part.Functions.ToList();
        var port = part.ConnectionPoints.Count > 0 ? part.ConnectionPoints[0] : new PortDef { Id = "P", Kind = PortKind.Connector };
        var next = PartPins.Enumerate(part).Select(p => int.TryParse(p.Pin, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0).DefaultIfEmpty(0).Max();
        var pins = new List<PinDef>();
        var map = new List<KeyValuePair<string, LocalPinRef>>();
        foreach (var point in points)
        {
            var id = (++next).ToString(CultureInfo.InvariantCulture);
            pins.Add(new PinDef { Id = id });
            map.Add(new(point, new LocalPinRef(port.Id, id)));
        }

        var number = 1;
        while (functions.Any(f => f.Id == $"f{number}"))
        {
            number++;
        }

        functions.Add(new PartFunction { Id = $"f{number}", Type = type, Name = block?.NameIn("en") ?? type.Id, Points = ValueDictionary.Create(map) });
        var grown = port with { Pins = [.. port.Pins, .. pins] };
        return part with
        {
            ConnectionPoints = part.ConnectionPoints.Count > 0 ? [grown, .. part.ConnectionPoints.Skip(1)] : [grown],
            Functions = [.. functions],
        };
    }

    /// <summary>The part without the function <paramref name="functionId"/>; its pins stay.</summary>
    public static Part WithoutFunction(Part part, IPartCatalog catalog, string functionId)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(catalog);
        part = PartFunctions.WrittenOut(part, catalog);
        return part with { Functions = [.. part.Functions.Where(f => f.Id != functionId)] };
    }

    private static bool TryRef(Part part, string name, bool several, out LocalPinRef pin)
    {
        if (!several)
        {
            pin = new LocalPinRef(part.ConnectionPoints.Count > 0 ? part.ConnectionPoints[0].Id : "P", name);
            return name.Length > 0;
        }

        var dot = name.IndexOf('.', StringComparison.Ordinal);
        if (dot <= 0 || dot == name.Length - 1 || part.FindPort(name[..dot]) is null)
        {
            pin = default;
            return false;
        }

        pin = new LocalPinRef(name[..dot], name[(dot + 1)..]);
        return true;
    }
}
