// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Model;

/// <summary>What a placed symbol is (ADR 0021 §1): exactly one of the three.</summary>
public enum SymbolInstanceKind
{
    /// <summary>The generated box of the part's pins (or of its <see cref="SymbolInstance.PinSubset"/>).</summary>
    Generated,

    /// <summary>A role of the device's part (<see cref="SymbolInstance.SymbolId"/>).</summary>
    Role,

    /// <summary>A library symbol bound pin by pin (<see cref="SymbolInstance.Library"/> + <see cref="SymbolInstance.Binding"/>).</summary>
    Bound,
}

/// <summary>A symbol of a device placed on a sheet. A device can have many.</summary>
public sealed record SymbolInstance
{
    public required SymbolInstanceId Id { get; init; }

    public required DeviceId DeviceId { get; init; }

    /// <summary>Symbol of the part; null means an automatically generated symbol.</summary>
    public string? SymbolId { get; init; }

    /// <summary>Pins shown by this instance; empty means all pins of the (auto or defined) symbol.</summary>
    public ValueList<LocalPinRef> PinSubset { get; init; } = [];

    /// <summary>
    /// ADR 0021: a library symbol drawn with this instance's own <see cref="Binding"/> (a bound instance: an I/O point,
    /// an I/O block); null = a role (<see cref="SymbolId"/>) or the generated box. Exactly one of the three.
    /// </summary>
    public SymbolRef? Library { get; init; }

    /// <summary>ADR 0021: symbol pin → device pin, for a bound instance.</summary>
    public ValueDictionary<string, LocalPinRef> Binding { get; init; } = ValueDictionary<string, LocalPinRef>.Empty;

    /// <summary>
    /// What this instance is, from what it stores. Read this (or <see cref="Role"/>) instead of testing
    /// <see cref="SymbolId"/> / <see cref="Library"/>; whether a role actually draws is <see cref="SymbolResolver"/>'s call.
    /// </summary>
    public SymbolInstanceKind Kind => Library is not null ? SymbolInstanceKind.Bound
        : SymbolId is not null ? SymbolInstanceKind.Role
        : SymbolInstanceKind.Generated;

    /// <summary>The role of a role instance; null for a bound or generated one.</summary>
    public string? Role => Kind == SymbolInstanceKind.Role ? SymbolId : null;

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
