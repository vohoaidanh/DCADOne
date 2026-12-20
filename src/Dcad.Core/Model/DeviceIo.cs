// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core.Collections;
using Dcad.Core.Library;

namespace Dcad.Core.Model;

/// <summary>A kind a channel may be set to, and the block that is it.</summary>
public sealed record IoChoice(FunctionTypeId Type, IoKind Kind);

/// <summary>
/// ADR 0023 §8: one I/O channel of a device - a device function whose block is an I/O channel. Read through
/// <see cref="DeviceIo"/>, never built elsewhere.
/// </summary>
public sealed record DeviceChannel
{
    /// <summary>The device function's id.</summary>
    public required string Function { get; init; }

    /// <summary>The block the channel is now (its template or an alternative).</summary>
    public required FunctionTypeId Type { get; init; }

    /// <summary>The configured kind: the block's <c>io</c>.</summary>
    public required IoKind Kind { get; init; }

    /// <summary>The kinds the channel may be set to: its template first, then the part function's alternatives.</summary>
    public ValueList<IoChoice> Choices { get; init; } = [];

    /// <summary>The maker's channel name (<c>OUT_HS_03</c>), else the function's id.</summary>
    public required string Name { get; init; }

    /// <summary>The block's point name to the device's pin.</summary>
    public ValueDictionary<string, LocalPinRef> Points { get; init; } = ValueDictionary<string, LocalPinRef>.Empty;

    /// <summary>The channel's pins in the device's pin order.</summary>
    public ValueList<LocalPinRef> Pins { get; init; } = [];

    /// <summary>The part function's values, overridden by the device function's (numbers in their base unit, CR-19).</summary>
    public ValueDictionary<string, string> Values { get; init; } = ValueDictionary<string, string>.Empty;

    public string Signal { get; init; } = string.Empty;

    public DeviceId? Load { get; init; }

    public string Notes { get; init; } = string.Empty;

    /// <summary>Set to an alternative rather than its template.</summary>
    public bool IsConfigured => Choices.Count > 0 && Type != Choices[0].Type;

    /// <summary>The project says something about the channel: a kind, a signal, a load, a load current or notes.</summary>
    public bool IsAssigned => IsConfigured || Signal.Length > 0 || Load is not null || LoadCurrentA is not null || Notes.Length > 0;

    /// <summary>The most the channel gives, in amperes; null = not known.</summary>
    public double? MaxCurrentA => Number(DeviceIo.MaxCurrent);

    /// <summary>The current the project says the load draws, in amperes; null = not given.</summary>
    public double? LoadCurrentA => Number(DeviceIo.LoadCurrent);

    /// <summary>The block of <paramref name="kind"/> the channel may be set to; null when it may not.</summary>
    public FunctionTypeId? TypeFor(IoKind kind) => Choices.FirstOrDefault(c => c.Kind == kind)?.Type;

    /// <summary>Whether the channel may be set to <paramref name="kind"/>.</summary>
    public bool Supports(IoKind kind) => Choices.Any(c => c.Kind == kind);

    /// <summary>A value as a number; null when it is not given or not a number.</summary>
    public double? Number(string key) =>
        Values.TryGetValue(key, out var text) && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : null;
}

/// <summary>
/// ADR 0023 §8: a device's I/O channels - the one reader of channels. A channel is a device function whose block has an
/// <c>io</c> kind; its name and limits come from the part function it is copied from, its signal, load, notes and values
/// set in the project from the device function.
/// </summary>
public static class DeviceIo
{
    /// <summary>The field of a channel's rated current (CR-19, amperes).</summary>
    public const string MaxCurrent = "maxCurrent";

    /// <summary>The field of the current the project says a channel's load draws (amperes).</summary>
    public const string LoadCurrent = "loadCurrent";

    /// <summary>The channels of <paramref name="device"/> in its pin order (a channel by its first pin).</summary>
    public static IReadOnlyList<DeviceChannel> Of(ProjectDocument document, IPartCatalog catalog, Device device)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(device);
        if (device.Functions.Count == 0)
        {
            return [];
        }

        var order = DevicePins.Of(document, catalog, device).Select((pin, i) => (pin, i)).ToDictionary(e => e.pin, e => e.i);
        DeviceParts.TryMain(document, catalog, device, out var part);
        var channels = new List<DeviceChannel>();
        foreach (var (id, function) in device.Functions)
        {
            if (Channel(document, catalog, part, id, function, order) is { } channel)
            {
                channels.Add(channel);
            }
        }

        return [.. channels.OrderBy(c => c.Pins.Count > 0 ? order.GetValueOrDefault(c.Pins[0], int.MaxValue) : int.MaxValue).ThenBy(c => c.Function, StringComparer.Ordinal)];
    }

    /// <summary>The channel that is the function <paramref name="id"/> of <paramref name="device"/>, its pins by name; null when the device has
    /// no such function or it is no channel.</summary>
    public static DeviceChannel? Find(ProjectDocument document, IPartCatalog catalog, Device device, string id)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(device);
        DeviceParts.TryMain(document, catalog, device, out var part);
        return device.Functions.TryGetValue(id, out var function) ? Channel(document, catalog, part, id, function, []) : null;
    }

    private static DeviceChannel? Channel(ProjectDocument document, IPartCatalog catalog, Part? part, string id, DeviceFunction function, Dictionary<LocalPinRef, int> order)
    {
        if (!FunctionTypes.TryFind(document, catalog, function.Type, out var block) || block.Io is not { } kind)
        {
            return null;
        }

        var template = part is not null && function.PartFunction is { } name ? PartFunctions.Find(document, catalog, part, name) : null;
        return new DeviceChannel
        {
            Function = id,
            Type = function.Type,
            Kind = kind,
            Choices = Choices(document, catalog, template, function, kind),
            Name = template is { Name.Length: > 0 } ? template.Name : id,
            Points = function.Points,
            Pins = ValueList.From(function.Points.Values.OrderBy(p => order.GetValueOrDefault(p, int.MaxValue)).ThenBy(p => p.ToString(), StringComparer.Ordinal)),
            Values = (template?.Values ?? ValueDictionary<string, string>.Empty).SetItems(function.Values),
            Signal = function.Signal,
            Load = function.Load,
            Notes = function.Notes,
        };
    }

    /// <summary>Whether <paramref name="device"/> has an I/O channel.</summary>
    public static bool HasChannels(ProjectDocument document, IPartCatalog catalog, Device device)
    {
        ArgumentNullException.ThrowIfNull(device);
        return device.Functions.Values.Any(f => FunctionTypes.TryFind(document, catalog, f.Type, out var block) && block.Io is not null);
    }

    /// <summary>The channel that holds <paramref name="pin"/>; null when no channel does.</summary>
    public static DeviceChannel? At(ProjectDocument document, IPartCatalog catalog, Device device, LocalPinRef pin) =>
        Of(document, catalog, device).FirstOrDefault(c => c.Pins.Contains(pin));

    // The template first, then the part function's alternatives that are I/O blocks; a device function of no part has its own.
    private static ValueList<IoChoice> Choices(ProjectDocument document, IPartCatalog catalog, PartFunction? template, DeviceFunction function, IoKind kind)
    {
        if (template is null)
        {
            return [new IoChoice(function.Type, kind)];
        }

        var choices = new List<IoChoice>();
        foreach (var type in template.Alternatives.Prepend(template.Type))
        {
            if (FunctionTypes.TryFind(document, catalog, type, out var block) && block.Io is { } io && choices.All(c => c.Type != type))
            {
                choices.Add(new IoChoice(type, io));
            }
        }

        return [.. choices];
    }
}
