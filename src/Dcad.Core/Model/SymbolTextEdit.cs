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
}

/// <summary>
/// CR-21: a change to symbol texts' look - the members it sets (<see cref="Changed"/>) to the values of <see cref="Style"/> and
/// <see cref="Rotation"/>; every other member of each text stays as that text has it. Applied to many texts at once (the
/// selection, every pin number), it never wipes what one of them has of its own and the user did not touch.
/// </summary>
public sealed record SymbolTextEdit(TextStyle Style, Rotation Rotation, SymbolTextMembers Changed)
{
    public bool IsEmpty => Changed == SymbolTextMembers.None;

    /// <summary><paramref name="own"/> with the changed members set; a style left with nothing is dropped.</summary>
    public SymbolText ApplyTo(SymbolText own)
    {
        ArgumentNullException.ThrowIfNull(own);
        var style = own.Style ?? TextStyle.Empty;
        style = style with
        {
            HeightMm = Changed.HasFlag(SymbolTextMembers.Height) ? Style.HeightMm : style.HeightMm,
            Font = Changed.HasFlag(SymbolTextMembers.Font) ? Style.Font : style.Font,
            Color = Changed.HasFlag(SymbolTextMembers.Color) ? Style.Color : style.Color,
            Bold = Changed.HasFlag(SymbolTextMembers.Bold) ? Style.Bold : style.Bold,
            Italic = Changed.HasFlag(SymbolTextMembers.Italic) ? Style.Italic : style.Italic,
        };
        return own with
        {
            Style = style.IsEmpty ? null : style,
            Rotation = Changed.HasFlag(SymbolTextMembers.Rotation) ? Rotation : own.Rotation,
        };
    }
}
