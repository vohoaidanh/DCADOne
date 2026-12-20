// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Model;

/// <summary>ADR 0023 §3: a symbol on a sheet that draws one function of a device (or, for a stand-in until P6, its generated box).</summary>
public sealed record SymbolInstance
{
    public required SymbolInstanceId Id { get; init; }

    public required DeviceId DeviceId { get; init; }

    /// <summary>The id of the device function drawn (<see cref="Device.Functions"/>); null = the generated box of its pins, or the
    /// functions of <see cref="Box"/>.</summary>
    public string? Function { get; init; }

    /// <summary>CR-50: the functions a channel box draws, in order (<see cref="ChannelBox"/>); empty for every other symbol.</summary>
    public ValueList<BoxFunction> Box { get; init; } = [];

    public bool IsBox => Box.Count > 0;

    /// <summary>The functions the symbol draws: the one, those of its box, or none (a generated box of every pin).</summary>
    public IEnumerable<string> Functions => IsBox ? Box.Select(f => f.Id) : Function is { } one ? [one] : [];

    /// <summary>The function the symbol draws when it draws just one: alone, or on its card (CR-51); null for a box of several and for a
    /// generated box of every pin.</summary>
    public string? Only => Box is [var one] ? one.Id : IsBox ? null : Function;

    /// <summary>The symbol drawing <paramref name="function"/> instead of its <see cref="Only"/> one.</summary>
    public SymbolInstance WithOnly(string? function) =>
        Box is [var one] && function is not null ? this with { Box = [one with { Id = function }] } : this with { Function = function, Box = [] };

    public bool Draws(string function) => IsBox ? Box.Any(f => f.Id == function) : Function == function;

    /// <summary>
    /// ADR 0023 §2, §3: the library symbol this placement draws its function with - one of the function's block (a hall
    /// sensor of the 3-wire sensors); null = the function's own symbol, else the first of its block.
    /// </summary>
    public SymbolRef? Symbol { get; init; }

    public Point2 Position { get; init; }

    public Rotation Rotation { get; init; }

    public bool Mirrored { get; init; }

    /// <summary>
    /// CR-19: how the symbol's texts differ from their defaults, by field (<see cref="TextField"/>): shown or hidden, moved,
    /// turned. What each field says and whether it shows are read through <see cref="SymbolTextFields"/>.
    /// </summary>
    public ValueDictionary<string, SymbolText> Texts { get; init; } = ValueDictionary<string, SymbolText>.Empty;

    /// <summary>A point of the symbol's own drawing (from its insertion point, as drawn upright) on the page: mirrored, turned,
    /// then placed. What belongs to the symbol - its pins, a text moved by hand (<see cref="SymbolText.At"/>) - goes through this.</summary>
    public Point2 ToPage(Point2 local) => (Mirrored ? new Point2(-local.X, local.Y) : local).Rotate(Rotation) + Position;

    /// <summary>The inverse of <see cref="ToPage"/>: a page point in the symbol's own drawing.</summary>
    public Point2 ToSymbol(Point2 page)
    {
        var back = new Point2(page.X - Position.X, page.Y - Position.Y).Rotate((Rotation)((4 - (int)Rotation) % 4));
        return Mirrored ? new Point2(-back.X, back.Y) : back;
    }

    /// <summary>Plugin extension data keyed by <c>pluginId.type</c>, values are compact JSON (ADR 0013).</summary>
    public ValueDictionary<string, string> Ext { get; init; } = ValueDictionary<string, string>.Empty;
}
