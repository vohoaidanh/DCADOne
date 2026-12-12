// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Engine.Electrical;

/// <summary>A pin of a device that can be on a bus: its kind and whether it is the low line of a pair (CAN_L).</summary>
public sealed record BusPin(LocalPinRef Pin, string Name, BusKind Kind, bool IsLow);

/// <summary>What is wrong with a network (CR-31), said in words by the table and as BUS rules by DRC.</summary>
public enum NetworkIssueKind
{
    /// <summary>A CAN / CAN FD network without exactly two 120 Ω terminations (<see cref="NetworkIssue.Count"/> found).</summary>
    TerminationCount,

    /// <summary>The network has no member.</summary>
    NoMembers,

    /// <summary>A member's bus pin has no wire (<see cref="NetworkIssue.Device"/>, <see cref="NetworkIssue.Pin"/>).</summary>
    PinNotWired,

    /// <summary>A LIN network with more nodes than LIN allows (16; <see cref="NetworkIssue.Count"/> found).</summary>
    TooManyNodes,
}

public sealed record NetworkIssue(NetworkIssueKind Kind, int Count = 0, string Device = "", string Pin = "");

/// <summary>CR-31: vehicle networks - the bus pins a device has, the devices that can join a network, and its checks.</summary>
public static class Networks
{
    /// <summary>The most nodes on one LIN bus.</summary>
    public const int MaxLinNodes = 16;

    /// <summary>The usual CAN termination.</summary>
    public const double CanTerminationOhm = 120;

    /// <summary>The bus a pin of <paramref name="kind"/> is on; null for a pin that is not a bus pin.</summary>
    public static BusKind? BusOf(IoKind kind) => kind switch
    {
        IoKind.Can => BusKind.Can,
        IoKind.CanFd => BusKind.CanFd,
        IoKind.Lin => BusKind.Lin,
        IoKind.Ethernet => BusKind.Ethernet,
        _ => null,
    };

    /// <summary>Whether a pin of bus <paramref name="pin"/> fits a network of <paramref name="network"/> (CAN pins fit CAN FD too).</summary>
    public static bool Fits(BusKind pin, BusKind network) =>
        pin == network || (pin is BusKind.Can or BusKind.CanFd && network is BusKind.Can or BusKind.CanFd);

    /// <summary>The bus pins of <paramref name="device"/>: pins whose channel (configured, else its own) is a bus, or whose
    /// function is CAN H / CAN L / LIN; a pin is the low line when its function is CAN L or its name ends in L ("CAN_L").</summary>
    public static IReadOnlyList<BusPin> BusPins(ProjectDocument document, IPartCatalog catalog, Device device)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(device);
        if (!DeviceParts.TryBody(document, catalog, device, out var part))
        {
            return [];
        }

        // ADR 0023 §8: a pin's kind is its channel's (the I/O function that holds it), the point says high or low.
        var channels = new Dictionary<LocalPinRef, (DeviceChannel Channel, string Point)>();
        foreach (var channel in DeviceIo.Of(document, catalog, device))
        {
            foreach (var (point, held) in channel.Points)
            {
                channels[held] = (channel, point);
            }
        }

        var pins = new List<BusPin>();
        foreach (var local in DevicePins.Of(device, part))
        {
            var pin = PartPins.FindPinDef(part, local);
            var (owner, ownPoint) = channels.TryGetValue(local, out var found) ? found : default;
            var kind = owner?.Kind;
            var bus = kind is { } k ? BusOf(k)
                : pin?.Role is PinRole.CanH or PinRole.CanL ? BusKind.Can
                : pin?.Role is PinRole.LinBus ? BusKind.Lin
                : null;
            if (bus is not { } b)
            {
                continue;
            }

            var name = pin?.Name is { Length: > 0 } n ? n : owner?.Name ?? local.Pin;
            var low = pin?.Role == PinRole.CanL
                || (pin?.Role != PinRole.CanH && owner is not null && ownPoint == "L")
                || (pin?.Role != PinRole.CanH && b is BusKind.Can or BusKind.CanFd
                    && (name.EndsWith('L') || name.EndsWith("_LO", StringComparison.OrdinalIgnoreCase) || name.EndsWith("LOW", StringComparison.OrdinalIgnoreCase)));
            pins.Add(new BusPin(local, name, b, low));
        }

        return pins;
    }

    /// <summary>The devices with a bus pin that fits <paramref name="kind"/>, by tag - those a network of it can take.</summary>
    public static IReadOnlyList<Device> Candidates(ProjectDocument document, IPartCatalog catalog, BusKind kind)
    {
        ArgumentNullException.ThrowIfNull(document);
        return [.. document.Devices.Values
            .Where(d => BusPins(document, catalog, d).Any(p => Fits(p.Kind, kind)))
            .OrderBy(d => d.Tag, Reports.NaturalOrder.Instance)];
    }

    /// <summary>A member for <paramref name="device"/> on a network of <paramref name="kind"/>: its first high pin and, for a
    /// pair bus, its first low pin; null when it has no fitting pin.</summary>
    public static BusMember? DefaultMember(ProjectDocument document, IPartCatalog catalog, Device device, BusKind kind)
    {
        ArgumentNullException.ThrowIfNull(device);
        var pins = BusPins(document, catalog, device).Where(p => Fits(p.Kind, kind)).ToList();
        var high = pins.FirstOrDefault(p => !p.IsLow) ?? pins.FirstOrDefault();
        if (high is null)
        {
            return null;
        }

        // A pair bus: the low pin by its name, else the next bus pin (a part that names its pins CH3, CH4).
        var low = kind is BusKind.Can or BusKind.CanFd
            ? (pins.FirstOrDefault(p => p.IsLow && p != high) ?? pins.FirstOrDefault(p => p != high))?.Pin
            : null;
        return new BusMember(device.Id, high.Pin, low);
    }

    /// <summary>What is wrong with <paramref name="network"/>, in a stable order.</summary>
    public static IReadOnlyList<NetworkIssue> Check(ProjectDocument document, BusNetwork network)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(network);
        var issues = new List<NetworkIssue>();
        if (network.Members.Count == 0)
        {
            issues.Add(new NetworkIssue(NetworkIssueKind.NoMembers));
        }

        if (network.Kind is BusKind.Can or BusKind.CanFd)
        {
            var count = network.Terminations.Count(t => Math.Abs(t.ResistanceOhm - CanTerminationOhm) < 0.5);
            if (count != 2)
            {
                issues.Add(new NetworkIssue(NetworkIssueKind.TerminationCount, count));
            }
        }

        if (network.Kind == BusKind.Lin && network.Members.Count > MaxLinNodes)
        {
            issues.Add(new NetworkIssue(NetworkIssueKind.TooManyNodes, network.Members.Count));
        }

        var wired = document.Wires.Values.SelectMany(w => new[] { w.A, w.B }).ToHashSet();
        foreach (var member in network.Members)
        {
            var tag = document.Devices.TryGetValue(member.Device, out var device) ? device.Tag : "?";
            foreach (var pin in member.Low is { } low ? new[] { member.High, low } : [member.High])
            {
                if (!wired.Contains(new PinRef(member.Device, pin.Port, pin.Pin)))
                {
                    issues.Add(new NetworkIssue(NetworkIssueKind.PinNotWired, 0, tag, $"{pin.Port}.{pin.Pin}"));
                }
            }
        }

        return issues;
    }
}
