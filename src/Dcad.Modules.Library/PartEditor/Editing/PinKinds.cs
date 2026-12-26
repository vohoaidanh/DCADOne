// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text.RegularExpressions;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Modules.Library.PartEditor.Editing;

/// <summary>
/// CR-56: what a pin of a controller is, read from what a datasheet calls it (<c>DIN/AIN</c>, <c>CAN0_H</c>, <c>+5V sensor supply</c>). A
/// pin that may be several things is the first of them, and can also be the others.
/// </summary>
public static partial class PinKinds
{
    // In this order: what is said more closely comes first (a sensor supply is a supply, a CAN shield carries no CAN).
    private static readonly (IoKind? Kind, Regex Words)[] Known =
    [
        (null, Nothing()),
        (IoKind.CanFd, CanFd()),
        (IoKind.Can, Can()),
        (IoKind.Lin, Lin()),
        (IoKind.SensorGround, SensorGround()),
        (IoKind.SensorSupply, SensorSupply()),
        (IoKind.GroundIn, Ground()),
        (IoKind.PwmOut, Pwm()),
        (IoKind.FrequencyIn, Frequency()),
        (IoKind.AnalogInCurrent, AnalogCurrent()),
        (IoKind.AnalogInResistive, AnalogResistive()),
        (IoKind.AnalogOut, AnalogOut()),
        (IoKind.AnalogInVoltage, AnalogIn()),
        (IoKind.HalfBridgeOut, HalfBridge()),
        (IoKind.LowSideOut, LowSide()),
        (IoKind.HighSideOut, HighSide()),
        (IoKind.DigitalIn, DigitalIn()),
        (IoKind.PowerIn, Power()),
    ];

    /// <summary>The kinds a text names, the first the main one; empty when it names none. A pin said to be unused is <see cref="ChannelType.IsPlain"/>.</summary>
    public static IReadOnlyList<ChannelType> Of(string text, IReadOnlyList<ChannelType> types)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(types);
        if (text.Trim().Length == 0)
        {
            return [];
        }

        var said = Plain(text);
        if (types.FirstOrDefault(t => Plain(t.Name) == said || Plain(t.Type.NameIn("en")) == said) is { } named)
        {
            return [named];
        }

        return [.. text.Split('/').Select(part => One(part, types)).OfType<ChannelType>().Distinct()];
    }

    /// <summary>The side of a bus a pin's name says (<c>H</c>, <c>L</c>), with the name without it (<c>CAN0</c>); null when it says none.</summary>
    public static (string Bus, string Point)? SideOf(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var side = Side().Match(name.Trim());
        return !side.Success ? null : (side.Groups["bus"].Value.Trim(' ', '_', '-', '.'), side.Groups["side"].Value.ToUpperInvariant() is "H" or "HI" or "HIGH" or "+" ? "H" : "L");
    }

    private static ChannelType? One(string text, IReadOnlyList<ChannelType> types)
    {
        var said = Plain(text);
        foreach (var (kind, words) in Known)
        {
            if (words.IsMatch(said) && types.FirstOrDefault(t => kind is null ? t.IsPlain : !t.IsPlain && t.Kind == kind) is { } type)
            {
                return type;
            }
        }

        return null;
    }

    private static string Plain(string text) => Spaces().Replace(SymbolStarts.WithoutAccents(text).ToUpperInvariant().Replace('_', ' '), " ").Trim();

    [GeneratedRegex(@"[\s\-]+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"^(?<bus>.*?)[\s_\-.]*(?<side>HIGH|LOW|HI|LO|H|L|\+|-)$", RegexOptions.IgnoreCase)]
    private static partial Regex Side();

    [GeneratedRegex(@"^(N\.? ?C\.?|NOT (USED|CONNECTED)|UNUSED|SPARE|RESERVED?|RES\.?|DU PHONG|KHONG DUNG|TRONG)$|SHIELD|SCREEN|DRAIN WIRE|CHONG NHIEU")]
    private static partial Regex Nothing();

    [GeneratedRegex(@"\bCAN ?FD")]
    private static partial Regex CanFd();

    [GeneratedRegex(@"\bCAN(\b|\d|[HL]\b)")]
    private static partial Regex Can();

    [GeneratedRegex(@"\bLIN\d*\b")]
    private static partial Regex Lin();

    [GeneratedRegex(@"\b(SENS\w*|SIGNAL|ANALOG) ?(GND|GROUND|RETURN)|\b[SA]GND\d*\b|MAT (CAM BIEN|TIN HIEU)")]
    private static partial Regex SensorGround();

    [GeneratedRegex(@"\bSENS\w* ?(SUPPLY|POWER|PWR|VCC|\+)|\bVREF\d*\b|\bVSENS\w*|(^|[ +])(5|8|10) ?V\b|\b5V\d*\b|NGUON CAM BIEN")]
    private static partial Regex SensorSupply();

    [GeneratedRegex(@"\bP?GND\d*\b|\bGROUND\b|\bKL\.? ?31\b|\bMASS\b|\bVSS\b|\bBATT?(ERY)? ?-|\b0 ?V\b|\bMAT\b")]
    private static partial Regex Ground();

    [GeneratedRegex(@"\bPWM\w*|\bPVG\b|\bPROP\w*|\bPO\d+\b")]
    private static partial Regex Pwm();

    [GeneratedRegex(@"\bFREQ\w*|\bF(IN|I)\d*\b|\bPULSE\b|\bENC\w*|\bSPEED\b|\bCOUNTER\b|TAN SO")]
    private static partial Regex Frequency();

    [GeneratedRegex(@"\b\d+ ?(\.\.\.?|TO)? ?20 ?MA\b|\bCURRENT IN\w*|TUONG TU \(DONG")]
    private static partial Regex AnalogCurrent();

    [GeneratedRegex(@"\bRESIST\w*|\bRTD\b|\bNTC\b|\bPT ?100\d?\b|\bTEMP\w*|\bRHEO\w*|\bOHM\w*|DIEN TRO")]
    private static partial Regex AnalogResistive();

    [GeneratedRegex(@"\bAO(UT)?\d*\b|\bANALOG(UE)? ?OUT\w*|NGO RA (ANALOG|TUONG TU)")]
    private static partial Regex AnalogOut();

    [GeneratedRegex(@"\bAI(N)?\d*\b|\bUIN\d*\b|\bANALOG\w*|\bADC\d*\b|TUONG TU")]
    private static partial Regex AnalogIn();

    [GeneratedRegex(@"\bHALF ?BRIDGE\b|\bH ?BRIDGE\b|\bHB\d*\b|NUA CAU")]
    private static partial Regex HalfBridge();

    [GeneratedRegex(@"\bLOW ?SIDE\b|\bLS[DO]?\d*\b|\bSINK\w*")]
    private static partial Regex LowSide();

    [GeneratedRegex(@"\bHIGH ?SIDE\b|\bHS[DO]?\d*\b|\bDO(UT)?\d*\b|\bDIG\w* ?OUT\w*|\bOUT\w*|\bQ\d+\b|\bNGO RA\b")]
    private static partial Regex HighSide();

    [GeneratedRegex(@"\bDI(N)?\d*\b|\bDIG\w* ?IN\w*|\bIN(PUT)?\w*|\bSW(ITCH)?\d*\b|\bI\d+\b|\bNGO VAO\b")]
    private static partial Regex DigitalIn();

    [GeneratedRegex(@"\bSUPPLY\b|\bPOWER\b|\bPWR\w*|\bV?BATT?\w*|\bUB\d*\b|\bKL\.? ?(15|30)\w*|\bVCC\b|\bVDD\b|\bVIN\b|\bV\+|\bB\+|\b(12|24) ?V\b|\bIGN\w*|\bNGUON\b")]
    private static partial Regex Power();
}
