// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Modules.Library.PartEditor.Editing;

/// <summary>CR-53: an I/O block to choose for the channels of a controller; or none (<see cref="IsPlain"/>).</summary>
public sealed record ChannelType(FunctionDefinition Type)
{
    /// <summary>CR-56: the line is a pin nothing is drawn for - a spare one, a shield -, so the table holds every pin of the controller.</summary>
    public bool IsPlain => Type.Id == PartChannels.PlainPin;

    public string Name { get; } = Type.NameIn(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName);

    public IoKind Kind => Type.Io ?? IoKind.Other;

    /// <summary>What the names of its channels start with (<c>DI</c>, <c>CAN</c>), as a drawing writes the kind.</summary>
    public string Prefix { get; } = Type.Id == PartChannels.PlainPin ? string.Empty
        : Type.Io is IoKind.HighSideOut or IoKind.LowSideOut ? "DO" // a digital output to whoever makes the part; a page says which side
        : Type.Io is { } kind && ChannelBox.ShortName(kind).Split(' ')[0] is { Length: > 0 } written ? written : "IO";

    /// <summary>The kind in a word, the sides of an output told apart (<c>HS</c>, <c>PWM</c>); its name when it has none.</summary>
    public string Word { get; } = Type.Io is { } io && ChannelBox.ShortName(io) is { Length: > 0 } word ? word : Type.Id.Id;

    /// <summary>The points a channel has at least.</summary>
    public IReadOnlyList<string> Needed { get; } = Type.IsDynamic ? Type.PointNames(Type.MinPoints ?? 1) : [.. Type.Points.Where(p => !Type.Optional.Contains(p))];

    /// <summary>The points <paramref name="count"/> pins are on, in the type's order: the needed ones, then the optional ones; null when the
    /// type takes no such number.</summary>
    public IReadOnlyList<string>? PointsFor(int count)
    {
        if (Type.IsDynamic)
        {
            return count >= Needed.Count ? Type.PointNames(count) : null;
        }

        if (count < Needed.Count || count > Type.Points.Count)
        {
            return null;
        }

        var used = Needed.Concat(Type.Optional.Take(count - Needed.Count)).ToHashSet(StringComparer.Ordinal);
        return [.. Type.Points.Where(used.Contains)];
    }
}

/// <summary>CR-53: what the channels of a new controller are made of.</summary>
public static class PartChannels
{
    /// <summary>What a line of the table says that is only a pin: never written to a part.</summary>
    public static readonly FunctionTypeId PlainPin = FunctionTypeId.Parse("dcad/only-a-pin");

    /// <summary>The one point of <see cref="PlainPin"/>; no I/O block has it, so nothing changes into a pin by itself.</summary>
    public const string PlainPoint = "pin";

    /// <summary>The I/O blocks of the project and the libraries: inputs, outputs, supplies, buses (the order of <see cref="IoKind"/>), and
    /// last the pin nothing is drawn for.</summary>
    public static IReadOnlyList<ChannelType> TypesOf(IPartCatalog catalog, ProjectDocument? project)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var types = (project?.LocalFunctionTypes.Values ?? []).Concat(catalog.FunctionTypes).DistinctBy(t => t.Id).Where(t => t.Io is not null)
            .Select(t => new ChannelType(t)).OrderBy(t => t.Kind).ThenBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        return types.Count == 0 ? [] :
        [
            .. types,
            new ChannelType(new FunctionDefinition
            {
                Id = PlainPin,
                Names = ValueDictionary<string, string>.Empty.SetItem("en", LibraryStrings.ChannelPlainPin),
                Points = [PlainPoint],
            }),
        ];
    }

    /// <summary>What a pin of a channel carries.</summary>
    public static PinRole RoleOf(IoKind kind, string point) => (kind, point) switch
    {
        (IoKind.GroundIn or IoKind.SensorGround, _) or (IoKind.PowerIn, "M") or (IoKind.SensorSupply, "G") => PinRole.Ground,
        (IoKind.PowerIn or IoKind.SensorSupply, _) => PinRole.Power,
        (IoKind.Can or IoKind.CanFd, "H") => PinRole.CanH,
        (IoKind.Can or IoKind.CanFd, "L") => PinRole.CanL,
        (IoKind.Lin, _) => PinRole.LinBus,
        _ => PinRole.Signal,
    };

    /// <summary>The name of a channel's pin: the channel's, with the point when it has several (<c>CAN0_H</c>).</summary>
    public static string PinName(string channel, string point, int points) => points == 1 || channel.Length == 0 ? channel : $"{channel}_{point}";
}
