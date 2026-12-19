// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Extensions;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Model;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>
/// MATCHPROP (SR-HOME-15): the item selected when the command started is the source; each click on an item of the same
/// kind copies its look - wire: CSA, colour, wire type; text: height, alignment, bold, italic, frame (a label takes the
/// height); symbol: rotation, mirror and the second text line. One step per click ("Match properties"); Esc ends.
/// </summary>
public sealed class MatchPropertiesTool(EntityRef source, Action<string> report) : ITool
{
    public EntityRef Source { get; } = source;

    public void PointerDown(ToolContext context, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (SelectTool.HitTest(context.Scene, worldPoint, context.State.Viewport.Zoom, context.State.IsSelectable)?.Owner is not { } target
            || target == Source)
        {
            return;
        }

        if (Copy(context.Document, Source, target) is { } command)
        {
            if (command is not Transaction { Commands.Count: 0 })
            {
                context.Commands.Add(command); // a target that already looks the same takes no step
            }
        }
        else
        {
            report(SchematicStrings.MatchKindDiffers);
        }
    }

    public void PointerMove(ToolContext context, Point2 worldPoint)
    {
    }

    public void PointerUp(ToolContext context, Point2 worldPoint)
    {
    }

    public void Cancel(ToolContext context)
    {
    }

    /// <summary>The step that gives <paramref name="target"/> the look of <paramref name="source"/>; null when they are not
    /// of kinds that match (or either is gone).</summary>
    public static IDocumentCommand? Copy(ProjectDocument document, EntityRef source, EntityRef target)
    {
        ArgumentNullException.ThrowIfNull(document);
        var Step = SchematicStrings.UndoMatchProperties;
        switch (source.Kind, target.Kind)
        {
            case (EntityKind.Wire, EntityKind.Wire)
                when document.Wires.TryGetValue(new WireId(source.Id), out var from) && document.Wires.TryGetValue(new WireId(target.Id), out var to):
                return new Transaction(Step, [new UpdateWire(to with { CsaMm2 = from.CsaMm2, Color = from.Color, WireTypePartId = from.WireTypePartId })]);

            case (EntityKind.Text or EntityKind.Label, EntityKind.Text or EntityKind.Label):
                return CopyText(document, source, target, Step);

            case (EntityKind.Symbol, EntityKind.Symbol):
                return CopySymbol(document, new SymbolInstanceId(source.Id), new SymbolInstanceId(target.Id), Step);

            default:
                return null;
        }
    }

    private static Transaction? CopyText(ProjectDocument document, EntityRef source, EntityRef target, string step)
    {
        var (fromText, fromLabel, _) = Find(document, source);
        var (toText, toLabel, sheet) = Find(document, target);
        var height = fromText?.HeightMm ?? fromLabel?.HeightMm;
        if (height is not { } h || sheet is null)
        {
            return null;
        }

        if (toLabel is not null)
        {
            return new Transaction(step, [new UpdateLabel(sheet.Value, toLabel with { HeightMm = h })]);
        }

        var text = fromText is null
            ? toText! with { HeightMm = h }
            : toText! with { HeightMm = h, HAlign = fromText.HAlign, VAlign = fromText.VAlign, Bold = fromText.Bold, Italic = fromText.Italic, Framed = fromText.Framed };
        return new Transaction(step, [new UpdateText(sheet.Value, text)]);
    }

    private static (TextNote? Text, SignalLabel? Label, SheetId? Sheet) Find(ProjectDocument document, EntityRef item)
    {
        foreach (var sheet in document.Sheets.Values)
        {
            if (item.Kind == EntityKind.Text && sheet.Texts.TryGetValue(new TextNoteId(item.Id), out var text))
            {
                return (text, null, sheet.Id);
            }

            if (item.Kind == EntityKind.Label && sheet.Labels.TryGetValue(new SignalLabelId(item.Id), out var label))
            {
                return (null, label, sheet.Id);
            }
        }

        return (null, null, null);
    }

    private static Transaction? CopySymbol(ProjectDocument document, SymbolInstanceId sourceId, SymbolInstanceId targetId, string step)
    {
        var from = document.Sheets.Values.Select(s => s.Symbols.GetValueOrDefault(sourceId)).OfType<SymbolInstance>().FirstOrDefault();
        var sheet = document.Sheets.Values.FirstOrDefault(s => s.Symbols.ContainsKey(targetId));
        if (from is null || sheet is null)
        {
            return null;
        }

        var to = sheet.Symbols[targetId];
        if (SymbolLock.IsLocked(to))
        {
            return null;
        }

        var commands = new List<IDocumentCommand>();
        var rotation = to.Rotation;
        if (to.IsBox)
        {
            rotation = from.Rotation; // CR-50: a box is not turned
        }
        else if (to.Mirrored != from.Mirrored)
        {
            commands.Add(new TurnSymbols(sheet.Id, ValueList.From([targetId]), to.Position, Rotation.R0, Mirror: true));
            rotation = (Rotation)((4 - (int)rotation) % 4); // as TurnSymbols mirrors
        }

        var by = (Rotation)(((int)from.Rotation - (int)rotation + 4) % 4);
        if (by != Rotation.R0)
        {
            commands.Add(new TurnSymbols(sheet.Id, ValueList.From([targetId]), to.Position, by));
        }

        // CR-19: which texts show (not where): each field the source sets, and the target's own settings it does not.
        foreach (var field in from.Texts.Keys.Union(to.Texts.Keys))
        {
            var shown = from.Texts.GetValueOrDefault(field)?.Shown;
            var own = to.Texts.GetValueOrDefault(field) ?? new SymbolText();
            if (own.Shown != shown)
            {
                commands.Add(new SetSymbolText(sheet.Id, targetId, field, own with { Shown = shown }));
            }
        }

        return new Transaction(step, commands);
    }
}
