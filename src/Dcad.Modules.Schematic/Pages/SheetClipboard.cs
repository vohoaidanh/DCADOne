// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Project;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Devices;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>A copied symbol: the symbol as it was placed, its device, and how it looked, for the paste preview.</summary>
public sealed record CopiedSymbol(SymbolInstance Symbol, Device Device, SymbolDef Look);

/// <summary>A copied wire between two copied symbols: the wire, its drawing here, and the path it was drawn along.</summary>
public sealed record CopiedWire(Wire Wire, WireGraphic Graphic, IReadOnlyList<Point2> Path);

/// <summary>What <see cref="SheetClipboard.Paste(ProjectDocument, IPartCatalog, SheetId, IReadOnlyList{Point2})"/> builds: the one undo step, and what it adds.</summary>
public sealed record PasteResult(IDocumentCommand Command, IReadOnlyList<EntityRef> Pasted);

/// <summary>
/// The internal clipboard of the drawing (SE-10): the selected symbols with their devices, the wires drawn between them,
/// the selected labels, texts and shapes. Pasting makes it all new - new devices with the next tags, new wires with the next
/// numbers, nothing linked to the originals - so it works on another page or in another project, which gets the parts,
/// locations and colours it lacks (<see cref="Definitions"/>). <see cref="Origin"/> is the point the pointer holds while it
/// is placed.
/// </summary>
public sealed record SheetClipboard(
    IReadOnlyList<CopiedSymbol> Symbols,
    IReadOnlyList<CopiedWire> Wires,
    IReadOnlyList<SignalLabel> Labels,
    IReadOnlyList<TextNote> Texts,
    IReadOnlyList<SheetGraphic> Shapes,
    IReadOnlyList<Rect2> Boxes,
    Point2 Origin,
    BringDefinitions Definitions)
{
    /// <summary>What the clipboard holds from the page it was copied on: the symbols, labels, texts and shapes (a wire goes with its symbols).</summary>
    public IReadOnlyList<EntityRef> Held =>
        [.. Symbols.Select(s => EntityRef.Of(s.Symbol.Id)), .. Labels.Select(l => EntityRef.Of(l.Id)), .. Texts.Select(t => EntityRef.Of(t.Id)), .. Shapes.Select(s => EntityRef.Of(s.Id))];

    /// <summary>The clipboard of what is selected on <paramref name="sheet"/>, or null when nothing there can be copied. Its centre is
    /// on the page's own grid (<paramref name="gridStepMm"/>), the one the paste snaps to.</summary>
    public static SheetClipboard? From(ProjectDocument document, Sheet sheet, Scene scene, IReadOnlyCollection<EntityRef> selected, double gridStepMm)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(scene);
        ArgumentNullException.ThrowIfNull(selected);
        var looks = scene.Items.OfType<SymbolRefRenderItem>().ToDictionary(i => i.Owner, i => i);
        var symbols = new List<CopiedSymbol>();
        foreach (var owner in selected.Where(o => o.Kind == EntityKind.Symbol))
        {
            if (sheet.Symbols.TryGetValue(new SymbolInstanceId(owner.Id), out var symbol)
                && document.Devices.TryGetValue(symbol.DeviceId, out var device) && looks.TryGetValue(owner, out var look))
            {
                symbols.Add(new CopiedSymbol(symbol, device, look.Symbol));
            }
        }

        var copied = symbols.Select(s => s.Symbol.Id).ToHashSet();
        var devices = symbols.Select(s => s.Device.Id).ToHashSet();
        var paths = scene.Items.OfType<WireRenderItem>().Where(i => i.Graphic is not null).ToDictionary(i => i.Graphic!.Value, i => i.Points);
        var wires = new List<CopiedWire>();
        // A drawing between two copied symbols, or from a copied symbol to an off-sheet arrow (DP-G3), when both pins'
        // devices are copied: the copy is wired the same way.
        bool Holds(GraphicAnchor anchor) => anchor is PinGraphicAnchor pin ? copied.Contains(pin.Symbol) : anchor is OffSheetAnchor;
        foreach (var graphic in sheet.WireGraphics.Values)
        {
            if (Holds(graphic.Start) && Holds(graphic.End) && (graphic.Start is PinGraphicAnchor || graphic.End is PinGraphicAnchor)
                && document.Wires.TryGetValue(graphic.WireId, out var wire) && devices.Contains(wire.A.Device) && devices.Contains(wire.B.Device)
                && paths.TryGetValue(graphic.Id, out var path))
            {
                wires.Add(new CopiedWire(wire, graphic, path));
            }
        }

        var copiedWires = wires.Select(w => w.Wire.Id).ToHashSet();
        var labels = selected.Where(o => o.Kind == EntityKind.Label).Select(o => new SignalLabelId(o.Id)).Where(sheet.Labels.ContainsKey)
            .Select(id => sheet.Labels[id] with { AttachedWireId = sheet.Labels[id].AttachedWireId is { } w && copiedWires.Contains(w) ? w : null }).ToList();
        var texts = selected.Where(o => o.Kind == EntityKind.Text).Select(o => new TextNoteId(o.Id)).Where(sheet.Texts.ContainsKey).Select(id => sheet.Texts[id]).ToList();
        var shapes = selected.Where(o => o.Kind == EntityKind.SheetGraphic).Select(o => new SheetGraphicId(o.Id)).Where(sheet.Graphics.ContainsKey).Select(id => sheet.Graphics[id]).ToList();
        if (symbols.Count == 0 && labels.Count == 0 && texts.Count == 0 && shapes.Count == 0)
        {
            return null;
        }

        var held = new HashSet<EntityRef>(labels.Select(l => EntityRef.Of(l.Id)).Concat(texts.Select(t => EntityRef.Of(t.Id))).Concat(shapes.Select(s => EntityRef.Of(s.Id))));
        var boxes = scene.Items.Where(i => i is not SymbolRefRenderItem && held.Contains(i.Owner))
            .Select(i => new Rect2(i.Bounds.MinX, i.Bounds.MinY, i.Bounds.MaxX, i.Bounds.MaxY)).ToList();
        var extent = symbols.Select(s => looks[EntityRef.Of(s.Symbol.Id)].Bounds).Concat(boxes).Concat(wires.SelectMany(w => w.Path).Select(p => new Rect2(p.X, p.Y, p.X, p.Y)))
            .Aggregate((Rect2?)null, (all, one) => all is { } known ? known.Union(one) : one);
        double OnGrid(double mm) => Math.Round(mm / gridStepMm, MidpointRounding.AwayFromZero) * gridStepMm;
        var centre = extent is { } box ? new Point2(OnGrid((box.MinX + box.MaxX) / 2), OnGrid((box.MinY + box.MaxY) / 2)) : Point2.Origin;
        var definitions = BringDefinitions.Of(document, symbols.Select(s => s.Device).DistinctBy(d => d.Id), wires.Select(w => w.Wire).DistinctBy(w => w.Id), symbols.Select(s => s.Symbol));
        return new SheetClipboard(symbols, wires, labels, texts, shapes, boxes, centre, definitions);
    }

    /// <summary>The one undo step that pastes this onto <paramref name="sheet"/>, every item moved by <paramref name="delta"/>.</summary>
    public PasteResult Paste(ProjectDocument document, IPartCatalog catalog, SheetId sheet, Point2 delta) =>
        Paste(document, catalog, sheet, [delta]);

    /// <summary>A paste of several copies at once (SE-11), each moved by its own delta: one undo step for all.</summary>
    public PasteResult Paste(ProjectDocument document, IPartCatalog catalog, SheetId sheet, IReadOnlyList<Point2> deltas)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(deltas);
        var tags = document.Devices.Values.Select(d => d.Tag).ToList();
        var highest = document.Wires.Values.Select(w => int.TryParse(w.Number, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0).DefaultIfEmpty(0).Max();
        var twists = document.Wires.Values.Select(w => w.TwistGroup).OfType<string>().ToHashSet(StringComparer.Ordinal);
        var shields = document.Wires.Values.Select(w => w.ShieldGroup).OfType<string>().ToHashSet(StringComparer.Ordinal);
        document = Definitions.AddTo(document); // another project: read the copied devices with the parts that come along
        var commands = new List<IDocumentCommand> { Definitions };
        var pasted = new List<EntityRef>();
        foreach (var delta in deltas)
        {
            var originals = Symbols.Select(s => s.Device).DistinctBy(d => d.Id).ToList();
            var devices = originals.ToDictionary(d => d.Id, _ => DeviceId.New());

            // DP-G3: an output's load device stays its load when the load is copied too (the copy's), else it is cleared.
            DeviceId? Load(DeviceFunction function) => function.Load is { } load ? devices.GetValueOrDefault(load) is var copy && copy != default ? copy : null : null;
            foreach (var original in originals)
            {
                var tag = DeviceParts.TryBody(document, catalog, original, out var part)
                    ? DeviceTagSuggester.Suggest(catalog, part, tags)
                    : DeviceTagSuggester.Suggest(catalog, ProductGroupId.Generic, tags);
                tags.Add(tag);
                commands.Add(new AddDevice(original with
                {
                    Id = devices[original.Id],
                    Tag = tag,
                    ParentId = null,
                    HarnessConnectors = ValueDictionary<string, HarnessConnector>.Empty, // AddDevice makes the new device's own
                    Functions = original.Functions.UpdateAll(f => f.Load is null ? f : f with { Load = Load(f) }),
                }));
            }

            var symbols = new Dictionary<SymbolInstanceId, SymbolInstanceId>();
            foreach (var copied in Symbols)
            {
                var id = SymbolInstanceId.New();
                symbols[copied.Symbol.Id] = id;
                commands.Add(new PlaceSymbol(sheet, copied.Symbol with { Id = id, DeviceId = devices[copied.Device.Id], Position = copied.Symbol.Position + delta }));
                pasted.Add(EntityRef.Of(id));
            }

            var wires = new Dictionary<WireId, WireId>();
            var twistOf = GroupsOfTheirOwn(Wires.GroupBy(w => w.Wire.TwistGroup).Where(g => g.Count() > 1).Select(g => g.Key), twists, "T"); // one wire twists with nothing
            var shieldOf = GroupsOfTheirOwn(Wires.Select(w => w.Wire.ShieldGroup), shields, "SH");
            foreach (var copied in Wires)
            {
                var wire = copied.Wire with
                {
                    Id = WireId.New(),
                    Number = (++highest).ToString(CultureInfo.InvariantCulture),
                    NumberLocked = false,
                    A = copied.Wire.A with { Device = devices[copied.Wire.A.Device] },
                    B = copied.Wire.B with { Device = devices[copied.Wire.B.Device] },
                    CableId = null,
                    CoreId = null,
                    TwistGroup = copied.Wire.TwistGroup is { } twist ? twistOf.GetValueOrDefault(twist) : null,
                    ShieldGroup = copied.Wire.ShieldGroup is { } shield ? shieldOf.GetValueOrDefault(shield) : null,
                    HarnessId = copied.Wire.HarnessId is { } harness && document.Harnesses.ContainsKey(harness) ? harness : null,
                    RouteViaSegments = [], // the way of the original through its harness
                };
                wires[copied.Wire.Id] = wire.Id;
                commands.Add(new AddWire(wire));
                commands.Add(new AddWireGraphic(sheet, copied.Graphic with
                {
                    Id = WireGraphicId.New(),
                    WireId = wire.Id,
                    Start = Moved(copied.Graphic.Start, symbols, delta),
                    End = Moved(copied.Graphic.End, symbols, delta),
                    Vertices = ValueList.From(copied.Graphic.Vertices.Select(v => v + delta)),
                }));
            }

            foreach (var label in Labels)
            {
                var added = label with { Id = SignalLabelId.New(), Position = label.Position + delta, AttachedWireId = label.AttachedWireId is { } w ? wires.GetValueOrDefault(w) : null };
                commands.Add(new AddLabel(sheet, added));
                pasted.Add(EntityRef.Of(added.Id));
            }

            foreach (var text in Texts)
            {
                var added = text with { Id = TextNoteId.New(), Position = text.Position + delta };
                commands.Add(new AddText(sheet, added));
                pasted.Add(EntityRef.Of(added.Id));
            }

            foreach (var shape in Shapes)
            {
                var added = shape with { Id = SheetGraphicId.New(), Primitive = shape.Primitive.MovedBy(delta) };
                commands.Add(new AddSheetGraphic(sheet, added));
                pasted.Add(EntityRef.Of(added.Id));
            }
        }

        return new PasteResult(new Transaction(deltas.Count == 1 ? "Paste" : $"Paste {deltas.Count} copies", commands), pasted);
    }

    /// <summary>The copies are twisted or shielded among themselves, never with the originals: each group gets a name that is
    /// free (its own name where nothing has it), and <paramref name="taken"/> knows it from then on.</summary>
    private static Dictionary<string, string> GroupsOfTheirOwn(IEnumerable<string?> groups, HashSet<string> taken, string prefix)
    {
        var own = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var group in groups.OfType<string>().Distinct(StringComparer.Ordinal))
        {
            own[group] = taken.Contains(group) ? WireNetEdits.NextGroup(taken, prefix) : group;
            taken.Add(own[group]);
        }

        return own;
    }

    private static GraphicAnchor Moved(GraphicAnchor anchor, Dictionary<SymbolInstanceId, SymbolInstanceId> symbols, Point2 delta) => anchor switch
    {
        PinGraphicAnchor pin => pin with { Symbol = symbols[pin.Symbol] },
        OffSheetAnchor arrow => arrow with { Position = arrow.Position + delta },
        _ => anchor,
    };
}
