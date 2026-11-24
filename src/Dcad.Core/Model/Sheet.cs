// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;

namespace Dcad.Core.Model;

/// <summary>A schematic sheet. <see cref="Number"/> defines the order.</summary>
public sealed record Sheet
{
    public required SheetId Id { get; init; }

    public required int Number { get; init; }

    public SheetKind Kind { get; init; } = SheetKind.Schematic;

    public HarnessId? HarnessId { get; init; }

    public string Title { get; init; } = string.Empty;

    public required string PlotFrameId { get; init; }

    public ValueDictionary<string, string> TitleBlock { get; init; } = ValueDictionary<string, string>.Empty;

    public ValueDictionary<SymbolInstanceId, SymbolInstance> Symbols { get; init; } = ValueDictionary<SymbolInstanceId, SymbolInstance>.Empty;

    public ValueDictionary<WireGraphicId, WireGraphic> WireGraphics { get; init; } = ValueDictionary<WireGraphicId, WireGraphic>.Empty;

    public ValueDictionary<SignalLabelId, SignalLabel> Labels { get; init; } = ValueDictionary<SignalLabelId, SignalLabel>.Empty;

    public ValueDictionary<TextNoteId, TextNote> Texts { get; init; } = ValueDictionary<TextNoteId, TextNote>.Empty;

    public ValueDictionary<SheetGraphicId, SheetGraphic> Graphics { get; init; } = ValueDictionary<SheetGraphicId, SheetGraphic>.Empty;

    public ValueDictionary<string, string> Ext { get; init; } = ValueDictionary<string, string>.Empty;
}
