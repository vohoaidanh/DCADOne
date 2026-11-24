// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Model;

namespace Dcad.Core.Commands.Sheets;

/// <summary>Duplicates a sheet with fresh item ids for all symbols, drawings, labels, texts and shapes (PG-07, CMD-DUPSHEET).</summary>
public sealed record DuplicateSheet(SheetId SourceSheetId, SheetId NewSheetId, int NewNumber, string? NewTitle = null) : DocumentCommand
{
    public override string Description => $"Duplicate sheet {SourceSheetId} to sheet {NewNumber}";

    public override IReadOnlyList<string> DescriptionArguments => [$"{SourceSheetId}", $"{NewNumber}"];

    protected internal override CommandResult Execute(ProjectDocument document, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(document);
        if (!document.Sheets.TryGetValue(SourceSheetId, out var source))
        {
            return CommandErrors.NotFound("Sheet", SourceSheetId);
        }

        if (document.Sheets.ContainsKey(NewSheetId))
        {
            return CommandErrors.AlreadyExists("Sheet", NewSheetId);
        }

        if (NewNumber < 1)
        {
            return CommandResult.Failure("SHEET_NUMBER_INVALID", "Sheet numbers start at 1.", $"sheet:{NewSheetId}");
        }

        if (document.Sheets.Values.Any(s => s.Number == NewNumber))
        {
            return CommandResult.Failure("SHEET_NUMBER_DUPLICATE", $"Sheet number {NewNumber} is already in use.", $"sheet:{NewSheetId}");
        }

        var symbolMap = new Dictionary<SymbolInstanceId, SymbolInstanceId>();
        var newSymbols = new Dictionary<SymbolInstanceId, SymbolInstance>();
        foreach (var symbol in source.Symbols.Values)
        {
            var id = SymbolInstanceId.New();
            symbolMap[symbol.Id] = id;
            newSymbols[id] = symbol with { Id = id };
        }

        var newWireGraphics = new Dictionary<WireGraphicId, WireGraphic>();
        foreach (var wg in source.WireGraphics.Values)
        {
            var id = WireGraphicId.New();
            newWireGraphics[id] = wg with
            {
                Id = id,
                Start = MovedAnchor(wg.Start, symbolMap),
                End = MovedAnchor(wg.End, symbolMap),
            };
        }

        var newLabels = new Dictionary<SignalLabelId, SignalLabel>();
        foreach (var label in source.Labels.Values)
        {
            var id = SignalLabelId.New();
            newLabels[id] = label with { Id = id };
        }

        var newTexts = new Dictionary<TextNoteId, TextNote>();
        foreach (var text in source.Texts.Values)
        {
            var id = TextNoteId.New();
            newTexts[id] = text with { Id = id };
        }

        var newGraphics = new Dictionary<SheetGraphicId, SheetGraphic>();
        foreach (var graphic in source.Graphics.Values)
        {
            var id = SheetGraphicId.New();
            newGraphics[id] = graphic with { Id = id };
        }

        var duplicatedSheet = new Sheet
        {
            Id = NewSheetId,
            Number = NewNumber,
            Title = NewTitle ?? source.Title,
            Kind = source.Kind,
            HarnessId = source.HarnessId,
            PlotFrameId = source.PlotFrameId,
            TitleBlock = source.TitleBlock,
            Ext = source.Ext,
            Symbols = ValueDictionary.Create(newSymbols),
            WireGraphics = ValueDictionary.Create(newWireGraphics),
            Labels = ValueDictionary.Create(newLabels),
            Texts = ValueDictionary.Create(newTexts),
            Graphics = ValueDictionary.Create(newGraphics),
        };

        return CommandResult.Success(document with
        {
            Sheets = document.Sheets.Add(NewSheetId, duplicatedSheet),
        });
    }

    private static GraphicAnchor MovedAnchor(GraphicAnchor anchor, Dictionary<SymbolInstanceId, SymbolInstanceId> symbolMap) =>
        anchor is PinGraphicAnchor pin && symbolMap.TryGetValue(pin.Symbol, out var newSym)
            ? pin with { Symbol = newSym }
            : anchor;
}
