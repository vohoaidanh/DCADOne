// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Library;

namespace Dcad.Modules.Library.PartEditor.Editing;

/// <summary>
/// The I/O kind of a pin as the pin table writes and reads it (CR-15): a short code (DI, HS, CAN…), the enum name also
/// read when pasted. A pin with a kind is a channel the I/O symbols bind to (MD-14, ADR 0021).
/// </summary>
public static class IoKinds
{
    private static readonly (IoKind Kind, string Code)[] Codes =
    [
        (IoKind.DigitalIn, "DI"), (IoKind.AnalogInVoltage, "AI-V"), (IoKind.AnalogInCurrent, "AI-mA"), (IoKind.AnalogInResistive, "AI-R"),
        (IoKind.FrequencyIn, "FI"), (IoKind.HighSideOut, "HS"), (IoKind.LowSideOut, "LS"), (IoKind.HalfBridgeOut, "HB"),
        (IoKind.PwmOut, "PWM"), (IoKind.SensorSupply, "SUP"), (IoKind.SensorGround, "SGND"), (IoKind.PowerIn, "PWR"),
        (IoKind.GroundIn, "GND"), (IoKind.Can, "CAN"), (IoKind.CanFd, "CANFD"), (IoKind.Lin, "LIN"), (IoKind.Ethernet, "ETH"),
        (IoKind.Other, "IO"),
    ];

    public static IReadOnlyList<IoKind> All { get; } = [.. Codes.Select(c => c.Kind)];

    public static string Code(IoKind kind) => Codes.First(c => c.Kind == kind).Code;

    /// <summary>The kind a code or an enum name gives (any case); null when neither.</summary>
    public static IoKind? Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var t = text.Trim();
        foreach (var (kind, code) in Codes)
        {
            if (string.Equals(code, t, StringComparison.OrdinalIgnoreCase) || string.Equals(kind.ToString(), t, StringComparison.OrdinalIgnoreCase))
            {
                return kind;
            }
        }

        return null;
    }

    /// <summary>A channel the box draws on the right: an output or a supply it gives.</summary>
    public static bool IsOutput(IoKind kind) => kind is IoKind.HighSideOut or IoKind.LowSideOut or IoKind.HalfBridgeOut or IoKind.PwmOut or IoKind.SensorSupply;

    /// <summary>A channel the box draws on the left under power and ground.</summary>
    public static bool IsInput(IoKind kind) =>
        kind is IoKind.DigitalIn or IoKind.AnalogInVoltage or IoKind.AnalogInCurrent or IoKind.AnalogInResistive or IoKind.FrequencyIn;
}
