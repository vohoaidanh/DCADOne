// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Interaction;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Canvas.Tools;

/// <summary>
/// Places one symbol of <paramref name="deviceId"/> per click (state table: docs/ui/schematic/items/symbols-devices.md
/// section E), snapped if the context has a current snap. <paramref name="symbolId"/> picks one of the part's roles (a
/// relay's "coil" or "contact"); null places the generated symbol showing every pin. With <see cref="Drawing"/> the symbol
/// follows the pointer as a ghost; Space or R, M and Tab turn, mirror and change it in hand.
/// </summary>
public sealed class PlaceSymbolTool(DeviceId deviceId, Func<SymbolInstanceId> nextId, string? symbolId = null) : ITool
{
    private Point2? _position;

    public DeviceId DeviceId => deviceId;

    /// <summary>The role a click places now.</summary>
    public string? Variant { get; private set; } = symbolId;

    public Rotation Rotation { get; private set; } = Rotation.R0;

    public bool Mirrored { get; private set; }

    /// <summary>False: what is in hand is not turned or mirrored (a channel box, CR-50).</summary>
    public bool CanTurn { get; init; } = true;

    /// <summary>The roles Tab cycles through.</summary>
    public IReadOnlyList<string> Variants { get; init; } = [];

    /// <summary>What a role looks like, for the ghost; without one (or for a role it cannot draw) a marker shows the point.</summary>
    public Func<string?, SymbolDef?>? Drawing { get; init; }

    /// <summary>CR-51: the drawing of a role that is not turned but drawn anew for each turn and mirror (the card of an I/O channel, whose
    /// texts stay upright); null for a role that is drawn by <see cref="Drawing"/>. Its first pin is at the pointer.</summary>
    public Func<string?, Rotation, bool, SymbolDef?>? Card { get; init; }

    /// <summary>The command of one click; by default it places the symbol.</summary>
    public Func<SheetId, SymbolInstance, IDocumentCommand>? Placing { get; init; }

    public void PointerDown(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        var position = context.State.Snap?.WorldPoint ?? worldPoint;
        var symbol = new SymbolInstance { Id = nextId(), DeviceId = deviceId, Function = Variant, Position = position, Rotation = Rotation, Mirrored = Mirrored };
        if (Card?.Invoke(Variant, Rotation, Mirrored) is { } card)
        {
            symbol = ChannelBox.Card(symbol) with { Position = CornerOf(card, position) };
        }

        context.Commands.Add(Placing is { } placing ? placing(context.SheetId, symbol) : new PlaceSymbol(context.SheetId, symbol));
    }

    public void PointerMove(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        _position = context.State.Snap?.WorldPoint ?? worldPoint;
        ShowGhost(context);
        context.State.ToolPreview = context.State.Ghost is null ? [_position.Value] : null; // no drawing: at least where it goes
    }

    public void PointerUp(ToolContext context, Point2 worldPoint)
    {
    }

    public void Cancel(ToolContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        _position = null;
        context.State.ToolPreview = null;
        context.State.Ghost = null;
    }

    /// <summary>The role, turn or mirror in hand changed (the Tool tab shows them).</summary>
    public event EventHandler? Changed;

    /// <summary>Space or R: a quarter turn in hand.</summary>
    public void Rotate(ToolContext context) => SetRotation(context, (Rotation)(((int)Rotation + 1) % 4));

    /// <summary>SC-TOOL-02: the turn picked in the Tool tab.</summary>
    public void SetRotation(ToolContext context, Rotation rotation)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!CanTurn)
        {
            return;
        }

        Rotation = rotation;
        ShowGhost(context);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>SC-TOOL-02: the role picked in the Tool tab.</summary>
    public void SetVariant(ToolContext context, string? variant)
    {
        ArgumentNullException.ThrowIfNull(context);
        Variant = variant;
        ShowGhost(context);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>M.</summary>
    public void Mirror(ToolContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (!CanTurn)
        {
            return;
        }

        Mirrored = !Mirrored;
        ShowGhost(context);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Tab: the next role; false when the part has only one.</summary>
    public bool NextVariant(ToolContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (Variants.Count < 2)
        {
            return false;
        }

        var index = Variant is null ? -1 : Variants.ToList().IndexOf(Variant);
        SetVariant(context, Variants[(index + 1) % Variants.Count]);
        return true;
    }

    private static Point2 CornerOf(SymbolDef card, Point2 pin) => pin - card.PinAnchors[0].Position;

    private void ShowGhost(ToolContext context) =>
        context.State.Ghost = _position is { } at && Card?.Invoke(Variant, Rotation, Mirrored) is { } card
            ? new GhostSymbol(card, CornerOf(card, at), Rotation.R0, false)
            : _position is { } position && Drawing?.Invoke(Variant) is { } drawing
            ? new GhostSymbol(drawing, position, Rotation, Mirrored)
            : null;
}
