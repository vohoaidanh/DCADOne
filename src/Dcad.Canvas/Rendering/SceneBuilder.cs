// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Routing;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine.CrossReferences;
using SkiaSharp;

namespace Dcad.Canvas.Rendering;

/// <summary>Builds a <see cref="Scene"/> of one sheet's entities. See docs/03-architecture.md section 4.</summary>
public static class SceneBuilder
{
    private static readonly ISymbolGenerator DefaultGenerator = new DefaultSymbolGenerator();

    public static Scene Build(
        Sheet sheet,
        ProjectDocument document,
        IPartCatalog catalog,
        ISymbolGenerator? symbolGenerator = null,
        IEnumerable<RenderItem>? extraItems = null,
        CrossReferenceSet? crossReferences = null)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        var generator = symbolGenerator ?? DefaultGenerator;

        var items = new List<RenderItem>();
        var pinWorldPositions = new Dictionary<(SymbolInstanceId Symbol, LocalPinRef Pin), (Point2 Position, Direction Leaving)>();
        var symbols = new SymbolLookup(document, catalog);
        var connected = ConnectedPins(document);
        var drawnHere = sheet.WireGraphics.Values.SelectMany(g => new[] { g.Start, g.End }).OfType<PinGraphicAnchor>().Select(a => (a.Symbol, a.Pin)).ToHashSet();

        foreach (var (_, symbol) in sheet.Symbols)
        {
            BuildSymbol(symbol, document, catalog, symbols, generator, connected, drawnHere, items, pinWorldPositions);
        }

        foreach (var route in Routes(sheet, pinWorldPositions, items, document.Settings.Drawing.KeepWiresApart))
        {
            BuildWire(route, items, document);
        }

        foreach (var (_, label) in sheet.Labels.Where(_ => document.Settings.Drawing.ShowSignalNames)) // CR-32: signal names on or off
        {
            items.Add(new LabelRenderItem
            {
                Owner = EntityRef.Of(label.Id),
                Bounds = TextBounds(label.Position, label.SignalName, label.HeightMm, label.Rotation),
                Position = label.Position,
                Text = label.SignalName,
                HeightMm = label.HeightMm,
                Rotation = label.Rotation,
            });
        }

        foreach (var (_, text) in sheet.Texts)
        {
            var resolvedText = VariableResolver.Resolve(text.Text, document, sheet);
            items.Add(new TextRenderItem
            {
                Owner = EntityRef.Of(text.Id),
                Bounds = TextBounds(text.Position, resolvedText, text.HeightMm, text.Rotation, text.HAlign, text.VAlign),
                Position = text.Position,
                Text = resolvedText,
                HeightMm = text.HeightMm,
                Rotation = text.Rotation,
                HAlign = text.HAlign,
                VAlign = text.VAlign,
                Bold = text.Bold,
                Italic = text.Italic,
                Framed = text.Framed,
            });
        }

        foreach (var (_, graphic) in sheet.Graphics)
        {
            items.Add(new SheetGraphicRenderItem
            {
                Owner = EntityRef.Of(graphic.Id),
                Bounds = PrimitiveBounds(graphic.Primitive),
                Graphic = graphic,
            });
        }

        if (crossReferences is not null)
        {
            AddCrossReferences(sheet, document, crossReferences, items);
        }

        items.AddRange(GeneratedPages.Of(sheet, document, catalog)); // PG-15: derived when drawn, never stored

        if (extraItems is not null)
        {
            items.AddRange(extraItems);
        }

        return new Scene(items);
    }

    private const double CrossReferenceHeightMm = DrawingStyle.CrossReferenceHeightMm;

    /// <summary>"sheet.zone" texts: beyond each off-sheet arrow (its target), and under each symbol of a device drawn more than once.</summary>
    private static void AddCrossReferences(Sheet sheet, ProjectDocument document, CrossReferenceSet crossReferences, List<RenderItem> items)
    {
        var drawing = document.Settings.Drawing;
        foreach (var reference in crossReferences.OffSheetReferences.Where(r => r.Sheet == sheet.Id))
        {
            if (!sheet.WireGraphics.TryGetValue(reference.Graphic, out var graphic)
                || (reference.AtStart ? graphic.Start : graphic.End) is not OffSheetAnchor anchor)
            {
                continue;
            }

            var isUnresolved = reference.Target is null;
            var text = reference.Target is { } target ? drawing.FormatCrossReference(target.SheetNumber, target.Zone) : "?";
            var width = TextBounds(Point2.Origin, text, CrossReferenceHeightMm).Width;
            const double gap = 6; // past the 5 mm arrow flag (XR-02)
            var position = anchor.Direction switch
            {
                Direction.Left => new Point2(anchor.Position.X - gap - width, anchor.Position.Y - CrossReferenceHeightMm / 2),
                Direction.Up => new Point2(anchor.Position.X - width / 2, anchor.Position.Y + gap),
                Direction.Down => new Point2(anchor.Position.X - width / 2, anchor.Position.Y - gap - CrossReferenceHeightMm),
                _ => new Point2(anchor.Position.X + gap, anchor.Position.Y - CrossReferenceHeightMm / 2),
            };

            SheetId? targetSheet = null;
            EntityRef? targetEntity = null;
            Point2? targetPosition = null;
            if (reference.Target is { } t)
            {
                if (document.Sheets.Values.FirstOrDefault(s => s.Number == t.SheetNumber) is { } targetS)
                {
                    targetSheet = targetS.Id;
                    var matchG = targetS.WireGraphics.Values.FirstOrDefault(g => g.WireId == graphic.WireId && g.Id != graphic.Id);
                    if (matchG is not null)
                    {
                        targetEntity = EntityRef.Of(matchG.Id);
                        if (matchG.Start is OffSheetAnchor sAnchor)
                        {
                            targetPosition = sAnchor.Position;
                        }
                        else if (matchG.End is OffSheetAnchor eAnchor)
                        {
                            targetPosition = eAnchor.Position;
                        }
                    }
                }
            }

            items.Add(CrossReferenceText(EntityRef.Of(graphic.Id), position, text, isUnresolved, targetSheet, targetEntity, targetPosition));
        }

        var drawings = items.OfType<SymbolRefRenderItem>().GroupBy(i => i.Owner).ToDictionary(g => g.Key, g => g.First());
        foreach (var reference in crossReferences.DeviceReferences.Where(r => (r.Others.Count > 0 || r.Contacts.Count > 0) && sheet.Symbols.ContainsKey(r.SymbolInstance)))
        {
            var owner = EntityRef.Of(reference.SymbolInstance);
            var symbol = sheet.Symbols[reference.SymbolInstance];
            var hasContacts = reference.Contacts.Count > 0;
            var formattedOthers = reference.Others.Select(o => drawing.FormatCrossReference(o.SheetNumber, o.Zone)).ToList();
            var firstLine = hasContacts ? ContactLine(reference.Contacts[0], drawing) : string.Join(", ", formattedOthers);
            var below = drawings.TryGetValue(owner, out var drawn)
                ? AnchorOf(drawn.Symbol, hasContacts ? SymbolAnchorNames.Contacts : SymbolAnchorNames.CrossReference, symbol, firstLine, CrossReferenceHeightMm)
                  ?? new Point2(drawn.Bounds.MinX, drawn.Bounds.MinY - CrossReferenceHeightMm - 1)
                : symbol.Position;

            SheetId? targetSheet = null;
            EntityRef? targetEntity = null;
            Point2? targetPosition = null;
            if (reference.Others.Count > 0)
            {
                var firstOther = reference.Others[0];
                if (document.Sheets.Values.FirstOrDefault(s => s.Number == firstOther.SheetNumber) is { } otherSheet)
                {
                    targetSheet = otherSheet.Id;
                    var otherSym = otherSheet.Symbols.Values.FirstOrDefault(s => s.DeviceId == symbol.DeviceId && s.Id != symbol.Id);
                    if (otherSym is not null)
                    {
                        targetEntity = EntityRef.Of(otherSym.Id);
                        targetPosition = otherSym.Position;
                    }
                }
            }

            if (!hasContacts)
            {
                items.Add(CrossReferenceText(owner, below, firstLine, isUnresolved: false, targetSheet, targetEntity, targetPosition));
                continue;
            }

            // SY-16: the contact image, one line per contact.
            foreach (var line in reference.Contacts)
            {
                items.Add(CrossReferenceText(owner, below, ContactLine(line, drawing), isUnresolved: false, targetSheet, targetEntity, targetPosition));
                below = new Point2(below.X, below.Y - CrossReferenceHeightMm - 0.5);
            }
        }
    }

    /// <summary>MD-04: <c>NO 13-14 → 3.4B</c>, a spare contact <c>NC 21-22 —</c>; the kind is NO, NC or CO (changeover).</summary>
    private static string ContactLine(ContactImageLine line, DrawingSettings drawing)
    {
        var kind = line.Kind switch
        {
            Engine.Devices.FunctionKind.NormallyOpen => "NO ",
            Engine.Devices.FunctionKind.NormallyClosed => "NC ",
            Engine.Devices.FunctionKind.Changeover => "CO ",
            _ => string.Empty,
        };
        return line.Location is { } at ? $"{kind}{line.Pins} → {drawing.FormatCrossReference(at.SheetNumber, at.Zone)}" : $"{kind}{line.Pins} —";
    }

    private static CrossReferenceRenderItem CrossReferenceText(
        EntityRef owner,
        Point2 position,
        string text,
        bool isUnresolved = false,
        SheetId? targetSheet = null,
        EntityRef? targetEntity = null,
        Point2? targetPosition = null) =>
        new()
        {
            Owner = owner,
            Bounds = TextBounds(position, text, CrossReferenceHeightMm),
            Position = position,
            Text = text,
            HeightMm = CrossReferenceHeightMm,
            IsUnresolved = isUnresolved,
            TargetSheet = targetSheet,
            TargetEntity = targetEntity,
            TargetPosition = targetPosition,
        };

    /// <summary>
    /// Rebuilds only the sheets affected by <paramref name="changes"/> (project data, the sheet itself, a device, local part or
    /// local library symbol used by one of its symbols, or a wire that frees or connects one of its pins); every other sheet's
    /// previous <see cref="Scene"/> is reused unchanged.
    /// The result always equals a full rebuild of <paramref name="after"/> (correctness first).
    /// </summary>
    public static IReadOnlyDictionary<SheetId, Scene> BuildIncremental(
        ProjectDocument after,
        ChangeSet changes,
        IReadOnlyDictionary<SheetId, Scene> previous,
        IPartCatalog catalog,
        ISymbolGenerator? symbolGenerator = null)
    {
        ArgumentNullException.ThrowIfNull(after);
        ArgumentNullException.ThrowIfNull(changes);
        ArgumentNullException.ThrowIfNull(previous);
        ArgumentNullException.ThrowIfNull(catalog);

        var changedDevices = new HashSet<DeviceId>();
        changedDevices.UnionWith(changes.Devices.Added);
        changedDevices.UnionWith(changes.Devices.Removed);
        changedDevices.UnionWith(changes.Devices.Modified);

        var changedParts = new HashSet<PartId>();
        changedParts.UnionWith(changes.LocalParts.Added);
        changedParts.UnionWith(changes.LocalParts.Removed);
        changedParts.UnionWith(changes.LocalParts.Modified);

        var changedSymbols = new HashSet<SymbolRef>(changes.LocalSymbols.Added);
        changedSymbols.UnionWith(changes.LocalSymbols.Removed);
        changedSymbols.UnionWith(changes.LocalSymbols.Modified);
        if (changedSymbols.Count > 0)
        {
            foreach (var partId in after.Devices.Values.SelectMany(DeviceParts.All).Distinct())
            {
                if (PartResolver.TryResolve(after, catalog, partId, out var part) && SymbolResolver.References(after, catalog, part).Any(changedSymbols.Contains))
                {
                    changedParts.Add(partId);
                }
            }
        }

        var addedOrModifiedSheets = new HashSet<SheetId>(changes.Sheets.Added);
        addedOrModifiedSheets.UnionWith(changes.Sheets.Modified);

        var connected = changes.Wires.IsEmpty ? null : ConnectedPins(after);
        var result = new Dictionary<SheetId, Scene>();
        foreach (var (sheetId, sheet) in after.Sheets)
        {
            var affected = changes.ProjectChanged || addedOrModifiedSheets.Contains(sheetId)
                || sheet.Symbols.Values.Any(s => changedDevices.Contains(s.DeviceId)
                    || (after.Devices.TryGetValue(s.DeviceId, out var device) && DeviceParts.All(device).Any(changedParts.Contains)));

            result[sheetId] = !affected && previous.TryGetValue(sheetId, out var reused) && (connected is null || !PinStatesDiffer(reused, sheet, connected))
                ? reused
                : Build(sheet, after, catalog, symbolGenerator);
        }

        return result;
    }

    /// <summary>The pins a wire ends on, anywhere in the project, whichever sheet draws it.</summary>
    private static HashSet<PinRef> ConnectedPins(ProjectDocument document)
    {
        var connected = new HashSet<PinRef>(document.Wires.Count * 2);
        foreach (var wire in document.Wires.Values)
        {
            connected.Add(wire.A);
            connected.Add(wire.B);
        }

        return connected;
    }

    private static bool PinStatesDiffer(Scene scene, Sheet sheet, HashSet<PinRef> connected) =>
        scene.Items.OfType<PinMarkerRenderItem>().Any(pin =>
            sheet.Symbols.TryGetValue(new SymbolInstanceId(pin.Owner.Id), out var symbol)
            && connected.Contains(new PinRef(symbol.DeviceId, pin.Pin.Port, pin.Pin.Pin)) != pin.Connected);

    private static void BuildSymbol(
        SymbolInstance symbol,
        ProjectDocument document,
        IPartCatalog catalog,
        SymbolLookup symbols,
        ISymbolGenerator generator,
        HashSet<PinRef> connected,
        HashSet<(SymbolInstanceId, LocalPinRef)> drawnHere,
        List<RenderItem> items,
        Dictionary<(SymbolInstanceId, LocalPinRef), (Point2 Position, Direction Leaving)> pinWorldPositions)
    {
        if (!document.Devices.TryGetValue(symbol.DeviceId, out var device)
            || !DeviceParts.TryBody(document, catalog, device, out var part))
        {
            return;
        }

        // ADR 0021 §2: the resolver decides the drawing; null = the generator, over the pins the symbol shows.
        var symbolDef = symbols.ForInstance(part, symbol)
            ?? generator.Generate(part, ValueList.From(SymbolResolver.ShownPins(null, part, device, symbol)));

        var localBounds = LocalBounds(symbolDef);
        var worldBounds = TransformBounds(localBounds, symbol);

        items.Add(new SymbolRefRenderItem
        {
            Owner = EntityRef.Of(symbol.Id),
            Bounds = worldBounds,
            Symbol = symbolDef,
            Position = symbol.Position,
            Rotation = symbol.Rotation,
            Mirrored = symbol.Mirrored,
            Locked = SymbolLock.IsLocked(symbol),
        });

        foreach (var anchor in symbolDef.PinAnchors)
        {
            var world = Transform(anchor.Position, symbol);
            var leaving = Transform(anchor.Outward, symbol);
            pinWorldPositions[(symbol.Id, anchor.Pin)] = (world, leaving);
            items.Add(new PinMarkerRenderItem
            {
                Owner = EntityRef.Of(symbol.Id),
                Bounds = PointBounds(world),
                Pin = anchor.Pin,
                Position = world,
                Direction = leaving,
                Connected = connected.Contains(new PinRef(symbol.DeviceId, anchor.Pin.Port, anchor.Pin.Pin)),
                DrawnHere = drawnHere.Contains((symbol.Id, anchor.Pin)),
            });
        }

        AddSymbolTexts(document, catalog, symbol, device, part, symbolDef, worldBounds, items);
    }

    /// <summary>
    /// SY-12…SY-14, CR-19: every text field the symbol shows (<see cref="SymbolTextFields"/>), each where it sits by default or,
    /// moved by hand, centred on its <see cref="SymbolText.At"/> in the symbol's own drawing. A pin's number sits beside its stub, a pin's name at the drawing's anchor for it (a generated box) or inside the
    /// stub; another text at the drawing's anchor of its name (<see cref="TextField.AnchorName"/>), else in a column that starts
    /// at the tag - the tag's anchor, or the upper left of the symbol raised by the lines under it - in field order.
    /// </summary>
    private static void AddSymbolTexts(ProjectDocument document, IPartCatalog catalog, SymbolInstance symbol, Device device, Part part, SymbolDef symbolDef, Rect2 worldBounds, List<RenderItem> items)
    {
        const double lineGap = 0.5;
        var owner = EntityRef.Of(symbol.Id);
        // CR-21: each text with its style and its height - the style's, else its kind's built-in one - worked out once.
        var shown = new List<(string Field, string Text, TextStyle Style)>();
        var heights = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var field in SymbolTextFields.Of(document, catalog, part, device, symbol))
        {
            if (SymbolTextFields.IsShown(document, catalog, part, symbol, field) && SymbolTextFields.Text(document, catalog, part, device, symbol, field) is { Length: > 0 } text)
            {
                var style = SymbolTextFields.StyleOf(document, part, symbol, field);
                shown.Add((field, text, style));
                heights[field] = style.HeightMm ?? DrawingStyle.HeightOf(TextField.KindOf(field));
            }
        }

        double HeightOf(string field) => heights.TryGetValue(field, out var height) ? height : DrawingStyle.HeightOf(TextField.KindOf(field));

        bool Anchored(string field) => symbolDef.Anchors.Any(a => a.Name == TextField.AnchorName(field));
        bool OfAPin(string field) => TextField.TryPinNumber(field, out _) || TextField.TryPinName(field, out _);
        var tagText = SymbolTextFields.Text(document, catalog, part, device, symbol, TextField.Tag);
        var under = shown.Where(x => x.Field != TextField.Tag && !OfAPin(x.Field) && !Anchored(x.Field)).Select(x => x.Field).ToList();
        var top = AnchorOf(symbolDef, TextField.AnchorName(TextField.Tag), symbol, tagText, HeightOf(TextField.Tag), shown.FirstOrDefault(x => x.Field == TextField.Tag).Style?.Font)
                  ?? new Point2(worldBounds.MinX, worldBounds.MaxY + 1 + under.Sum(f => HeightOf(f) + lineGap));

        // The column under the tag: each line as high as its own text, each line's drop added up once.
        var below = new Dictionary<string, double>(StringComparer.Ordinal);
        var drop = 0.0;
        foreach (var field in under)
        {
            drop += HeightOf(field) + lineGap;
            below[field] = drop;
        }

        // A tag that stands over the drawing moves up for the lines under it: a fuse's value is never written across the fuse (CR-55).
        if (top.Y >= worldBounds.MaxY - lineGap && top.Y - drop < worldBounds.MaxY + lineGap && drop > 0)
        {
            top = new Point2(top.X, worldBounds.MaxY + lineGap + drop);
        }

        double Below(string field) => below[field];

        foreach (var (field, full, style) in shown)
        {
            var height = HeightOf(field);
            var bold = style.Bold ?? (TextField.TryChannel(field, out _, out var fact) && fact == ChannelFact.Name); // CR-51: a channel is found by its name
            var text = symbolDef.Anchors.FirstOrDefault(a => a.Name == TextField.AnchorName(field))?.MaxWidthMm is { } most ? Fit(full, most, bold ? height * BoldWidth : height, style.Font) : full;
            var kind = TextField.KindOf(field) switch
            {
                TextField.KindTag => SymbolTextKind.Tag,
                TextField.KindPinNumber => SymbolTextKind.PinNumber,
                TextField.KindPinName => SymbolTextKind.PinName,
                _ => SymbolTextKind.Property,
            };
            Point2? at = kind switch
            {
                SymbolTextKind.Tag => top,
                SymbolTextKind.PinNumber => TextField.TryPinNumber(field, out var pin) && symbolDef.PinAnchors.FirstOrDefault(p => p.Pin == pin) is { } anchor
                    ? PinNumberPosition(anchor, symbol, text, height, style.Font)
                    : null,
                SymbolTextKind.PinName => AnchorOf(symbolDef, TextField.AnchorName(field), symbol, text, height, style.Font)
                    ?? (TextField.TryPinName(field, out var named) && symbolDef.PinAnchors.FirstOrDefault(p => p.Pin == named) is { } pinAnchor
                        ? PinNamePosition(pinAnchor, symbol, text, height, style.Font)
                        : null),
                _ => AnchorOf(symbolDef, TextField.AnchorName(field), symbol, text, bold ? height * BoldWidth : height, style.Font)
                     ?? new Point2(top.X, top.Y - Below(field)),
            };
            if (at is not { } position)
            {
                continue;
            }

            var own = symbol.Texts.GetValueOrDefault(field);
            var rotation = own?.Rotation ?? Rotation.R0;
            if (own?.At is { } placed)
            {
                // Moved by hand: its centre is a point of the symbol's drawing, turned and mirrored with it; the text stays upright.
                var centre = TextBounds(position, text, height, rotation, font: style.Font).Centre;
                var target = symbol.ToPage(placed);
                position = new Point2(position.X + target.X - centre.X, position.Y + target.Y - centre.Y);
            }

            items.Add(new SymbolTextRenderItem
            {
                Owner = owner,
                Bounds = TextBounds(position, text, height, rotation, font: style.Font),
                Kind = kind,
                Field = field,
                Position = position,
                Text = text,
                HeightMm = height,
                Rotation = rotation,
                Bold = bold,
                Italic = style.Italic == true,
                Color = style.Color,
                Font = style.Font,
                Frame = style.Frame == true,
                Mask = style.Mask == true,
            });
        }
    }

    /// <summary>How much wider a bold text is; a width is in proportion to the height it is worked out with.</summary>
    private const double BoldWidth = 1.12;

    /// <summary>Where a text starts to sit at the named anchor. Text stays upright, so on a drawing turned end for end
    /// (mirrored, or at 180 degrees) the alignment reverses, or the text would run off the part of the drawing it belongs to.</summary>
    private static Point2? AnchorOf(SymbolDef symbolDef, string name, SymbolInstance symbol, string text, double height, string? font = null)
    {
        if (symbolDef.Anchors.FirstOrDefault(a => a.Name == name) is not { } anchor)
        {
            return null;
        }

        var at = Transform(anchor.Point, symbol);
        var width = TextBounds(Point2.Origin, text, height, font: font).Width;
        var endForEnd = symbol.Mirrored != (symbol.Rotation == Rotation.R180);
        return anchor.HAlign switch
        {
            HorizontalAlign.Center => new Point2(at.X - (width / 2), at.Y),
            HorizontalAlign.Right when !endForEnd => new Point2(at.X - width, at.Y),
            HorizontalAlign.Left when endForEnd => new Point2(at.X - width, at.Y),
            _ => at,
        };
    }

    /// <summary>The text cut to <paramref name="widthMm"/> at <paramref name="heightMm"/> (the generator's estimate of a character).</summary>
    private static string Fit(string text, double widthMm, double heightMm, string? font)
    {
        var chars = (int)(widthMm / (heightMm * DrawingFonts.WidthFactor(font)));
        return text.Length <= chars ? text : text[..Math.Max(0, chars)];
    }

    /// <summary>Inside the stub's end on the body side, reading away from the pin (a pin name the drawing has no anchor for).</summary>
    private static Point2 PinNamePosition(SymbolPinAnchor anchor, SymbolInstance symbol, string name, double height, string? font)
    {
        const double inside = 3.5;
        var world = Transform(anchor.Position, symbol);
        var ahead = Transform(anchor.Position + WireRouter.Vector(anchor.Outward), symbol);
        var inward = new Point2(world.X - ((ahead.X - world.X) * inside), world.Y - ((ahead.Y - world.Y) * inside));
        var width = TextBounds(Point2.Origin, name, height, font: font).Width;
        return ahead.X > world.X + 1e-6 ? new Point2(inward.X - width, inward.Y - (height / 2))
            : ahead.X < world.X - 1e-6 ? new Point2(inward.X, inward.Y - (height / 2))
            : new Point2(inward.X - (width / 2), ahead.Y > world.Y ? inward.Y - height : inward.Y);
    }

    /// <summary>Beside the stub, within its length, whichever way the placed symbol leaves the pin.</summary>
    private static Point2 PinNumberPosition(SymbolPinAnchor anchor, SymbolInstance symbol, string number, double height, string? font)
    {
        const double gap = 0.4;
        var world = Transform(anchor.Position, symbol);
        var ahead = Transform(anchor.Position + WireRouter.Vector(anchor.Outward), symbol);
        var width = TextBounds(Point2.Origin, number, height, font: font).Width;
        if (Math.Abs(ahead.Y - world.Y) < 1e-6)
        {
            return new Point2(ahead.X < world.X ? world.X + gap : world.X - gap - width, world.Y + gap);
        }

        return new Point2(world.X + gap, ahead.Y > world.Y ? world.Y - gap - height : world.Y + gap);
    }

    /// <summary>The path of every wire drawing of the page whose ends are there: routed, or as it was shaped, and then kept apart (CR-47).</summary>
    private static IEnumerable<(WireGraphic Graphic, SpreadWire Wire)> Routes(
        Sheet sheet,
        Dictionary<(SymbolInstanceId, LocalPinRef), (Point2 Position, Direction Leaving)> pinWorldPositions,
        List<RenderItem> items,
        bool keepApart)
    {
        var graphics = new List<WireGraphic>();
        var wires = new List<SpreadWire>();
        foreach (var (_, graphic) in sheet.WireGraphics)
        {
            if (TryAnchorPoint(graphic.Start, pinWorldPositions, out var start, out var leaving)
                && TryAnchorPoint(graphic.End, pinWorldPositions, out var end, out var leavingEnd))
            {
                var isAuto = graphic.Routing == WireRouting.Auto;
                graphics.Add(graphic);
                wires.Add(new SpreadWire(isAuto ? WireRouter.Route(start, leaving, end, leavingEnd) : [start, .. graphic.Vertices, end], leaving, leavingEnd, isAuto));
            }
        }

        if (!keepApart)
        {
            return graphics.Zip(wires);
        }

        var bodies = items.OfType<SymbolRefRenderItem>().Select(s => s.Bounds).ToList();
        return graphics.Zip(wires.Zip(WireSpreader.Spread(wires, bodies), (wire, points) => wire with { Points = points }));
    }

    private static void BuildWire((WireGraphic Graphic, SpreadWire Wire) route, List<RenderItem> items, ProjectDocument document)
    {
        var (graphic, (points, leaving, leavingEnd, _)) = route;
        var drawing = document.Settings.Drawing;
        document.Wires.TryGetValue(graphic.WireId, out var wire);
        var (colour, stripe) = drawing.ShowWireColours && wire is not null ? WireColours(wire.Color, document) : (null, null);
        if (drawing.ShowWireNumbers && wire is not null)
        {
            var text = drawing.ShowWireSpecs
                ? $"{wire.Number} {WireSizes.Label(wire.CsaMm2, document.Settings.WireSizeDisplay)} {wire.Color}" // CR-24
                : wire.Number;
            var (position, vertical, bounds) = WireLabels.Place(points, WireTexts.LabelOffsetOf(graphic), text, DrawingStyle.WireNumberHeightMm);
            items.Add(new WireLabelRenderItem
            {
                Owner = EntityRef.Of(graphic.WireId),
                Bounds = bounds,
                Graphic = graphic.Id,
                Position = position,
                Text = text,
                HeightMm = DrawingStyle.WireNumberHeightMm,
                Vertical = vertical,
            });
        }

        items.Add(new WireRenderItem
        {
            Owner = EntityRef.Of(graphic.WireId),
            Bounds = PointsBounds(points),
            Points = ValueList.From(points),
            Graphic = graphic.Id,
            Colour = colour,
            Stripe = stripe,
            StartOnPin = graphic.Start is PinGraphicAnchor,
            EndOnPin = graphic.End is PinGraphicAnchor,
            StartLeaving = leaving,
            EndLeaving = leavingEnd,
        });

        if (graphic.Start is OffSheetAnchor startOffSheet)
        {
            items.Add(new OffSheetMarkerRenderItem
            {
                Owner = EntityRef.Of(graphic.Id),
                Bounds = OffSheetMarkerBounds(startOffSheet.Position, startOffSheet.Direction),
                Position = startOffSheet.Position,
                Direction = startOffSheet.Direction,
            });
        }

        if (graphic.End is OffSheetAnchor endOffSheet)
        {
            items.Add(new OffSheetMarkerRenderItem
            {
                Owner = EntityRef.Of(graphic.Id),
                Bounds = OffSheetMarkerBounds(endOffSheet.Position, endOffSheet.Direction),
                Position = endOffSheet.Position,
                Direction = endOffSheet.Direction,
            });
        }
    }

    /// <summary>A wire's colours from the project's table: <c>BASE</c> or <c>BASE/STRIPE</c>. A code the table lacks is drawn as an ordinary wire.</summary>
    private static (SKColor? Colour, SKColor? Stripe) WireColours(string code, ProjectDocument document)
    {
        var parts = code.Split('/');
        var colour = document.ColorTable.TryGetValue(parts[0], out var first) ? ToColour(first.Rgb) : (SKColor?)null;
        var stripe = parts.Length > 1 && document.ColorTable.TryGetValue(parts[1], out var second) ? ToColour(second.Rgb) : (SKColor?)null;
        return (colour, colour is null ? null : stripe);
    }

    private static SKColor ToColour(uint rgb) => new((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

    private static bool TryAnchorPoint(
        GraphicAnchor anchor,
        Dictionary<(SymbolInstanceId, LocalPinRef), (Point2 Position, Direction Leaving)> pinWorldPositions,
        out Point2 point,
        out Direction leaving)
    {
        switch (anchor)
        {
            case OffSheetAnchor offSheet:
                point = offSheet.Position;
                leaving = WireRouter.Opposite(offSheet.Direction); // the arrow points on, away from the wire
                return true;
            case PinGraphicAnchor pin when pinWorldPositions.TryGetValue((pin.Symbol, pin.Pin), out var world):
                (point, leaving) = world;
                return true;
            default:
                point = default;
                leaving = default;
                return false;
        }
    }

    private static Direction Transform(Direction local, SymbolInstance symbol)
    {
        var v = WireRouter.Vector(local);
        var turned = (symbol.Mirrored ? new Point2(-v.X, v.Y) : v).Rotate(symbol.Rotation);
        return WireRouter.Toward(Point2.Origin, turned);
    }

    private static Point2 Transform(Point2 local, SymbolInstance symbol) => symbol.ToPage(local);

    private static Rect2 TransformBounds(Rect2 local, SymbolInstance symbol)
    {
        var a = Transform(new Point2(local.MinX, local.MinY), symbol);
        var b = Transform(new Point2(local.MaxX, local.MaxY), symbol);
        return Rect2.FromCorners(a, b);
    }

    private static Rect2 LocalBounds(SymbolDef symbolDef)
    {
        Rect2? bounds = null;
        foreach (var primitive in symbolDef.Graphics)
        {
            var box = PrimitiveBounds(primitive);
            bounds = bounds is { } existing ? existing.Union(box) : box;
        }

        foreach (var anchor in symbolDef.PinAnchors)
        {
            var box = PointBounds(anchor.Position);
            bounds = bounds is { } existing ? existing.Union(box) : box;
        }

        return bounds ?? new Rect2(0, 0, 0, 0);
    }

    private static Rect2 PrimitiveBounds(Primitive primitive) => primitive switch
    {
        LinePrimitive line => Rect2.FromCorners(line.From, line.To),
        PolylinePrimitive polyline => PointsBounds(polyline.Points),
        ArcPrimitive arc => new Rect2(arc.Center.X - arc.Radius, arc.Center.Y - arc.Radius, arc.Center.X + arc.Radius, arc.Center.Y + arc.Radius),
        CirclePrimitive circle => new Rect2(circle.Center.X - circle.Radius, circle.Center.Y - circle.Radius, circle.Center.X + circle.Radius, circle.Center.Y + circle.Radius),
        RectanglePrimitive rect => Rect2.FromCorners(rect.Corner1, rect.Corner2),
        EllipsePrimitive ellipse => new Rect2(ellipse.Center.X - ellipse.RadiusX, ellipse.Center.Y - ellipse.RadiusY, ellipse.Center.X + ellipse.RadiusX, ellipse.Center.Y + ellipse.RadiusY),
        PathPrimitive path => PathBounds(path.Data),
        TextPrimitive text => TextBounds(text.Position, text.Text, text.HeightMm, text.Rotation, text.HAlign, text.VAlign),
        _ => throw new NotSupportedException($"Unknown primitive type: {primitive.GetType()}"),
    };

    private static Rect2 PathBounds(string data)
    {
        try
        {
            using var p = SKPath.ParseSvgPathData(data);
            if (p is not null)
            {
                var r = p.Bounds;
                return new Rect2(r.Left, r.Top, r.Right, r.Bottom);
            }
        }
        catch
        {
        }

        return new Rect2(0, 0, 0, 0);
    }

    private static Rect2 PointBounds(Point2 point) => new(point.X, point.Y, point.X, point.Y);

    private static Rect2 PointsBounds(IReadOnlyList<Point2> points)
    {
        var bounds = PointBounds(points[0]);
        for (var i = 1; i < points.Count; i++)
        {
            bounds = bounds.Union(PointBounds(points[i]));
        }

        return bounds;
    }

    private static Rect2 OffSheetMarkerBounds(Point2 p, Direction direction)
    {
        var (ux, uy, vx, vy) = direction switch
        {
            Direction.Left => (-1.0, 0.0, 0.0, 1.0),
            Direction.Right => (1.0, 0.0, 0.0, 1.0),
            Direction.Up => (0.0, 1.0, -1.0, 0.0),
            Direction.Down => (0.0, -1.0, 1.0, 0.0),
            _ => (1.0, 0.0, 0.0, 1.0),
        };

        Point2[] pts =
        [
            new(p.X - vx * 1.5, p.Y - vy * 1.5),
            new(p.X + ux * 5.0, p.Y + uy * 5.0),
            new(p.X + vx * 1.5, p.Y + vy * 1.5),
        ];

        return PointsBounds(pts);
    }

    internal static Rect2 TextBounds(
        Point2 position,
        string text,
        double heightMm,
        Rotation rotation = Rotation.R0,
        HorizontalAlign hAlign = HorizontalAlign.Left,
        VerticalAlign vAlign = VerticalAlign.Baseline,
        string? font = null)
    {
        var width = TextWidth(text, heightMm, font);
        var x0 = hAlign switch
        {
            HorizontalAlign.Center => -width / 2,
            HorizontalAlign.Right => -width,
            _ => 0,
        };
        var y0 = vAlign switch
        {
            VerticalAlign.Middle => -heightMm / 2,
            VerticalAlign.Top => -heightMm,
            _ => 0,
        };

        if (rotation == Rotation.R0)
        {
            return new Rect2(position.X + x0, position.Y + y0, position.X + x0 + width, position.Y + y0 + heightMm);
        }

        var c1 = new Point2(x0, y0).Rotate(rotation) + position;
        var c2 = new Point2(x0 + width, y0).Rotate(rotation) + position;
        var c3 = new Point2(x0 + width, y0 + heightMm).Rotate(rotation) + position;
        var c4 = new Point2(x0, y0 + heightMm).Rotate(rotation) + position;

        return PointsBounds([c1, c2, c3, c4]);
    }

    /// <summary>Width estimate of a text in a font (<see cref="DrawingFonts.WidthFactor"/>); exact glyph metrics are a rendering
    /// (Skia) concern, not a layout one.</summary>
    internal static double TextWidth(string text, double heightMm, string? font = null) => Math.Max(1, text.Length) * heightMm * DrawingFonts.WidthFactor(font);
}
