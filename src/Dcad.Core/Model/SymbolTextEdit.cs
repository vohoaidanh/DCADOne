// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.Core.Model;

/// <summary>CR-21: the members of a text's look and placement an edit sets.</summary>
[Flags]
public enum SymbolTextMembers
{
    None = 0,
    Height = 1,
    Font = 2,
    Color = 4,
    Bold = 8,
    Italic = 16,
    Rotation = 32,

    /// <summary>CR-22.</summary>
    Frame = 64,

    /// <summary>CR-22.</summary>
    Mask = 128,

    /// <summary>CR-22: where the text sits (<see cref="SymbolText.At"/>).</summary>
    At = 256,
}

/// <summary>
/// CR-21: a change to symbol texts' look - the members it sets (<see cref="Changed"/>) to the values of <see cref="Style"/> and
/// <see cref="Rotation"/>; every other member of each text stays as that text has it. Applied to many texts at once (the
/// selection, every pin number), it never wipes what one of them has of its own and the user did not touch.
/// </summary>
public sealed record SymbolTextEdit(TextStyle Style, Rotation Rotation, SymbolTextMembers Changed)
{
    /// <summary>CR-22: where the text sits when <see cref="SymbolTextMembers.At"/> changed; null = its default place.</summary>
    public Point2? At { get; init; }

    /// <summary>CR-22 *Reset to default*: every member of the look and the placement back to what the levels above give.</summary>
    public static SymbolTextEdit Reset { get; } = new(TextStyle.Empty, Rotation.R0, SymbolTextMembers.Height | SymbolTextMembers.Font
        | SymbolTextMembers.Color | SymbolTextMembers.Bold | SymbolTextMembers.Italic | SymbolTextMembers.Rotation
        | SymbolTextMembers.Frame | SymbolTextMembers.Mask | SymbolTextMembers.At);

    /// <summary>The style members only - what a level above (the project's look of a kind) can take.</summary>
    public TextStyle StyleOver(TextStyle under)
    {
        ArgumentNullException.ThrowIfNull(under);
        return under with
        {
            HeightMm = Changed.HasFlag(SymbolTextMembers.Height) ? Style.HeightMm : under.HeightMm,
            Font = Changed.HasFlag(SymbolTextMembers.Font) ? Style.Font : under.Font,
            Color = Changed.HasFlag(SymbolTextMembers.Color) ? Style.Color : under.Color,
            Bold = Changed.HasFlag(SymbolTextMembers.Bold) ? Style.Bold : under.Bold,
            Italic = Changed.HasFlag(SymbolTextMembers.Italic) ? Style.Italic : under.Italic,
            Frame = Changed.HasFlag(SymbolTextMembers.Frame) ? Style.Frame : under.Frame,
            Mask = Changed.HasFlag(SymbolTextMembers.Mask) ? Style.Mask : under.Mask,
        };
    }

    public bool IsEmpty => Changed == SymbolTextMembers.None;

    /// <summary><paramref name="own"/> with the changed members set; a style left with nothing is dropped.</summary>
    public SymbolText ApplyTo(SymbolText own)
    {
        ArgumentNullException.ThrowIfNull(own);
        var style = StyleOver(own.Style ?? TextStyle.Empty);
        return own with
        {
            Style = style.IsEmpty ? null : style,
            Rotation = Changed.HasFlag(SymbolTextMembers.Rotation) ? Rotation : own.Rotation,
            At = Changed.HasFlag(SymbolTextMembers.At) ? At : own.At,
        };
    }
}
