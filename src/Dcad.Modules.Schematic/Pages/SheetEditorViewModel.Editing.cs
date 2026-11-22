// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Interaction;
using Dcad.Canvas.Rendering;
using Dcad.Canvas.Routing;
using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Project;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>S7 DP-G1: Select all, the selection filter, the cross-reference switch and the Text Tools of the ribbon.</summary>
public sealed partial class SheetEditorViewModel
{
    private static readonly HashSet<string> PageKinds = new(StringComparer.Ordinal)
    {
        EntityKind.Symbol, EntityKind.Wire, EntityKind.Label, EntityKind.Text, EntityKind.SheetGraphic,
    };

    private bool _showCrossReferences = true;
    private Settings.SchematicSettings? _settings;

    /// <summary>The module's settings (DP-G2) this page follows; set by <see cref="SchematicPages"/>. A page with none uses
    /// the defaults.</summary>
    public Settings.SchematicSettings? Settings
    {
        get => _settings;
        set
        {
            _settings = value;
            if (value is not null && _fitOnFirstSize)
            {
                GridStepMm = value.DefaultGridStepMm; // ST-04: a page seen for the first time starts on this grid
            }

            ApplySettings();
        }
    }

    /// <summary>ST-03: zooming glides instead of jumping.</summary>
    public bool SmoothZoom => _settings?.SmoothZoom ?? true;

    /// <summary>ST-03: lines across the whole page through the pointer.</summary>
    public bool ShowCrosshair => _settings?.Crosshair == true;

    /// <summary>ST-04 *Grid style: Lines*.</summary>
    public bool GridLines => _settings?.GridLines == true;

    /// <summary>ST-03: what is under the pointer lights up.</summary>
    public bool HoverHighlight => _settings?.HoverHighlight ?? true;

    /// <summary>How the pointer snaps on this page now (the status bar's GRID / SNAP and the ST-04 settings).</summary>
    public SnapEngine Snapping => _snapEngine;

    /// <summary>ST-07: a part in hand stays for the next click.</summary>
    public bool RepeatPlacement => _settings?.RepeatPlacement ?? true;

    /// <summary>A setting changed: the bound looks are re-read and snapping is rebuilt.</summary>
    internal void ApplySettings()
    {
        OnPropertyChanged(nameof(SmoothZoom));
        OnPropertyChanged(nameof(ShowCrosshair));
        OnPropertyChanged(nameof(GridLines));
        NewSnapEngine(_snapEngine.SnapToGrid, _snapEngine.SnapToObjects);
        if (!HoverHighlight)
        {
            State.Hover = null;
        }
    }

    /// <summary>SR-VIEW-09: cross-reference texts drawn on this page (never affects a PDF).</summary>
    public bool ShowCrossReferences
    {
        get => _showCrossReferences;
        set
        {
            if (_showCrossReferences != value)
            {
                _showCrossReferences = value;
                Rebuild();
            }
        }
    }

    /// <summary>SR-HOME-06 Select all: every item of this page the selection filter lets through. False when there is none.</summary>
    public bool SelectAll()
    {
        EnsureScene();
        var owners = Scene.Items.Select(i => i.Owner).Where(o => PageKinds.Contains(o.Kind) && State.IsSelectable(o)).ToHashSet();
        if (owners.Count == 0)
        {
            return false;
        }

        State.ReplaceSelection(owners);
        return true;
    }

    /// <summary>MATCHPROP (SR-HOME-15): the one selected item becomes the source and each click copies its look onto
    /// another item of its kind, until Esc. False when not exactly one item is selected.</summary>
    public bool UseMatchProperties()
    {
        var picked = State.Selected.Select(o => o.Kind == EntityKind.WireGraphic && Sheet?.WireGraphics.GetValueOrDefault(new WireGraphicId(o.Id)) is { } g ? EntityRef.Of(g.WireId) : o)
            .Distinct().ToList();
        if (picked is not [var source] || !PageKinds.Contains(source.Kind) || source.Kind == EntityKind.SheetGraphic)
        {
            return false;
        }

        UseTool(new MatchPropertiesTool(source, message => Message?.Invoke(this, new EditorMessage(message, Dcad.Sdk.Ui.MessageSeverity.Warning))), "MATCHPROP", singleShot: false);
        return true;
    }

    /// <summary>Where the page was last right-clicked (its context menu's Add bend / Remove bend act there); null after the
    /// next press.</summary>
    public Point2? ContextPoint { get; set; }

    /// <summary>The wire drawing under <paramref name="at"/> on this page with its drawn path and the segment hit.</summary>
    private (WireGraphic Graphic, IReadOnlyList<Point2> Path, int Segment)? WireSegmentAt(Point2 at)
    {
        EnsureScene();
        if (Sheet is not { } sheet || WireHitTest.Nearest(Scene, at, State.Viewport) is not { } hit)
        {
            return null;
        }

        foreach (var item in Scene.ItemsOf(EntityRef.Of(hit.Wire)).OfType<WireRenderItem>())
        {
            for (var i = 0; i + 1 < item.Points.Count; i++)
            {
                var a = item.Points[i];
                var b = item.Points[i + 1];
                var onSegment = Math.Abs(a.X - b.X) < 1e-6
                    ? Math.Abs(hit.PointOnWire.X - a.X) < 1e-6 && hit.PointOnWire.Y >= Math.Min(a.Y, b.Y) - 1e-6 && hit.PointOnWire.Y <= Math.Max(a.Y, b.Y) + 1e-6
                    : Math.Abs(hit.PointOnWire.Y - a.Y) < 1e-6 && hit.PointOnWire.X >= Math.Min(a.X, b.X) - 1e-6 && hit.PointOnWire.X <= Math.Max(a.X, b.X) + 1e-6;
                if (onSegment && item.Graphic is { } graphicId && sheet.WireGraphics.TryGetValue(graphicId, out var graphic))
                {
                    return (graphic, item.Points, i);
                }
            }
        }

        return null;
    }

    /// <summary>The inner corner of a wire drawing nearest <paramref name="at"/> (within the pick reach) with its path.</summary>
    private (WireGraphic Graphic, IReadOnlyList<Point2> Path, int Vertex)? WireCornerAt(Point2 at)
    {
        EnsureScene();
        if (Sheet is not { } sheet)
        {
            return null;
        }

        var reach = Math.Max(0.8, 8 / State.Viewport.Zoom);
        (WireGraphic, IReadOnlyList<Point2>, int)? best = null;
        var bestDistance = double.MaxValue;
        foreach (var item in Scene.Index.Query(new Rect2(at.X - reach, at.Y - reach, at.X + reach, at.Y + reach)).OfType<WireRenderItem>())
        {
            for (var i = 1; i + 1 < item.Points.Count; i++)
            {
                var distance = Math.Max(Math.Abs(item.Points[i].X - at.X), Math.Abs(item.Points[i].Y - at.Y));
                if (distance <= reach && distance < bestDistance && item.Graphic is { } graphicId && sheet.WireGraphics.TryGetValue(graphicId, out var graphic))
                {
                    (best, bestDistance) = ((graphic, item.Points, i), distance);
                }
            }
        }

        return best;
    }

    /// <summary>CR-19: the text of a placed symbol drawn at <paramref name="at"/> (the smallest when they overlap), or null.</summary>
    public Dcad.Canvas.Rendering.SymbolTextRenderItem? SymbolTextAt(Point2 at)
    {
        BuildScene();
        return Scene.Index.Query(new Rect2(at.X, at.Y, at.X, at.Y))
            .OfType<Dcad.Canvas.Rendering.SymbolTextRenderItem>()
            .Where(t => t.Field.Length > 0 && t.Bounds.Contains(at))
            .MinBy(t => t.Bounds.Width * t.Bounds.Height);
    }

    /// <summary>CR-19: the text at <paramref name="at"/> turns to 90° or back upright; one step. False with no text there.</summary>
    public bool TurnTextAt(Point2 at) =>
        ChangeTextAt(at, t => t with { Rotation = t.Rotation.Add(Rotation.R90) }, SchematicStrings.UndoTurnText); // CR-21: four steps

    /// <summary>
    /// CR-22: what the Text properties dialog opens with for the symbol text at <paramref name="at"/> - what it says, its own entry,
    /// its look without that, where that look comes from and how far it sits from its default place; null with no text there.
    /// </summary>
    public TextPropertiesInput? TextPropertiesAt(Point2 at)
    {
        if (SymbolTextAt(at) is not { } text || ResolveSymbol(new SymbolInstanceId(text.Owner.Id)) is not { } found)
        {
            return null;
        }

        var document = _store.Current;
        var kind = TextField.KindOf(text.Field);
        var own = found.Symbol.Texts.GetValueOrDefault(text.Field);
        var under = SymbolTextFields.StyleUnder(document, found.Part, found.Symbol, text.Field);
        var source = own?.Style is { IsEmpty: false } ? SchematicStrings.TextSourceOwn
            : found.Part.TextStyles.ContainsKey(text.Field) || found.Part.TextStyles.ContainsKey(kind) ? SchematicStrings.TextSourcePart
            : document.Settings.Drawing.TextStyles.ContainsKey(kind) ? SchematicStrings.TextSourceProject
            : SchematicStrings.TextSourceDefault;
        var offset = own?.At is not null && DefaultCentreOf(found.Symbol, text.Field) is { } home
            ? new Point2(Math.Round(text.Bounds.Centre.X - home.X, 2), Math.Round(text.Bounds.Centre.Y - home.Y, 2))
            : Point2.Origin;
        return new TextPropertiesInput(text.Text, kind, found.Device.Tag, own, under,
            under.HeightMm ?? Dcad.Canvas.Rendering.DrawingStyle.HeightOf(kind), offset, source);
    }

    /// <summary>Where the centre of a symbol's text sits on the page when it is not moved by hand (its direction kept).</summary>
    private Point2? DefaultCentreOf(SymbolInstance symbol, string field)
    {
        if (Sheet is not { } sheet)
        {
            return null;
        }

        var own = symbol.Texts.GetValueOrDefault(field) ?? new SymbolText();
        var home = sheet with { Symbols = sheet.Symbols.SetItem(symbol.Id, symbol with { Texts = symbol.Texts.SetItem(field, own with { At = null }) }) };
        return SceneBuilder.Build(home, _store.Current, _store.Context.Parts).ItemsOf(EntityRef.Of(symbol.Id))
            .OfType<Dcad.Canvas.Rendering.SymbolTextRenderItem>().FirstOrDefault(t => t.Field == field)?.Bounds.Centre;
    }

    /// <summary>
    /// CR-21, CR-22 Text properties: <paramref name="edit"/> on the text at <paramref name="at"/>, to <paramref name="scope"/> -
    /// the text (on every selected symbol when its own symbol is selected), every text of its kind on those symbols (all their
    /// pin numbers, shown or not) or on the page, or the project's look of the kind (direction and place stay per text). Only
    /// the members the edit changed are set: each text keeps the rest of its own. <paramref name="offset"/>, when given, puts
    /// this one text that far from its default place (0, 0 = back there). One step; false with no text there or nothing to do.
    /// </summary>
    public bool ApplyTextProperties(Point2 at, SymbolTextEdit edit, TextScope scope, Point2? offset = null)
    {
        ArgumentNullException.ThrowIfNull(edit);
        if ((edit.IsEmpty && offset is null) || SymbolTextAt(at) is not { } text || Sheet is not { } sheet)
        {
            return false;
        }

        var document = _store.Current;
        var kind = TextField.KindOf(text.Field);
        if (scope == TextScope.Project)
        {
            var styles = document.Settings.Drawing.TextStyles;
            var style = ReferenceEquals(edit, SymbolTextEdit.Reset) ? TextStyle.Empty : edit.StyleOver(styles.GetValueOrDefault(kind) ?? TextStyle.Empty);
            var next = style.IsEmpty ? styles.Remove(kind) : styles.SetItem(kind, style);
            return !next.Equals(styles)
                && Execute(new UpdateSettings(document.Settings with { Drawing = document.Settings.Drawing with { TextStyles = next } }));
        }

        var clicked = new SymbolInstanceId(text.Owner.Id);
        IReadOnlyList<SymbolInstanceId> targets = scope == TextScope.Page ? [.. sheet.Symbols.Keys]
            : SelectedSymbols.Contains(clicked) ? SelectedSymbols : [clicked];
        var commands = new List<IDocumentCommand>();
        foreach (var id in targets)
        {
            if (ResolveSymbol(id) is not { } found)
            {
                continue;
            }

            IReadOnlyList<string> fields = scope == TextScope.Text ? [text.Field] : SymbolTextFields.OfKind(document, _store.Context.Parts, found.Part, found.Device, found.Symbol, kind);
            foreach (var field in fields)
            {
                var own = found.Symbol.Texts.GetValueOrDefault(field) ?? new SymbolText();
                var changed = edit.ApplyTo(own);
                if (id == clicked && field == text.Field && offset is { } by)
                {
                    changed = changed with { At = Math.Abs(by.X) < 1e-6 && Math.Abs(by.Y) < 1e-6 ? null : PlaceAt(found.Symbol with { Texts = found.Symbol.Texts.SetItem(field, changed) }, field, by) }; // from its default place in its new look
                }

                if (changed != own)
                {
                    commands.Add(new SetSymbolText(SheetId, id, field, changed));
                }
            }
        }

        return commands.Count > 0 && Execute(new Transaction(SchematicStrings.UndoTextStyle, commands));
    }

    /// <summary>The point of the symbol's drawing a text's centre goes to, <paramref name="offset"/> from its default place on the
    /// page (for the text as <paramref name="symbol"/> has it: its height, font and direction decide that place).</summary>
    private Point2? PlaceAt(SymbolInstance symbol, string field, Point2 offset) =>
        DefaultCentreOf(symbol, field) is { } home ? symbol.ToSymbol(new Point2(home.X + offset.X, home.Y + offset.Y)) : null;

    /// <summary>CR-22: R on a picked text (<see cref="Dcad.Canvas.Interaction.InteractionState.PickedText"/>) turns that text, not its
    /// symbol - a quarter turn the way <paramref name="step"/> says; one step. False with no text picked.</summary>
    public bool TurnPickedText(Rotation step)
    {
        if (State.PickedText is not { } pick || Sheet is not { } sheet || !sheet.Symbols.TryGetValue(new SymbolInstanceId(pick.Owner.Id), out var symbol))
        {
            return false;
        }

        var own = symbol.Texts.GetValueOrDefault(pick.Field) ?? new SymbolText();
        return Execute(new Transaction(SchematicStrings.UndoTurnText, [new SetSymbolText(SheetId, symbol.Id, pick.Field, own with { Rotation = own.Rotation.Add(step) })]));
    }

    /// <summary>A placed symbol of this page with its device and part, or null when one of them is missing.</summary>
    private (SymbolInstance Symbol, Device Device, Part Part)? ResolveSymbol(SymbolInstanceId id)
    {
        var document = _store.Current;
        return Sheet?.Symbols.GetValueOrDefault(id) is { } symbol
               && document.Devices.TryGetValue(symbol.DeviceId, out var device)
               && PartResolver.TryResolve(document, _store.Context.Parts, device.PartId, out var part)
            ? (symbol, device, part)
            : null;
    }

    /// <summary>CR-19: the text at <paramref name="at"/> is hidden on this symbol (Properties ▸ Texts shows it again); one step.</summary>
    public bool HideTextAt(Point2 at) =>
        ChangeTextAt(at, t => t with { Shown = false }, SchematicStrings.UndoHideText);

    private bool ChangeTextAt(Point2 at, Func<SymbolText, SymbolText> change, string step)
    {
        if (SymbolTextAt(at) is not { } text || Sheet is not { } sheet || !sheet.Symbols.TryGetValue(new SymbolInstanceId(text.Owner.Id), out var symbol))
        {
            return false;
        }

        var own = symbol.Texts.GetValueOrDefault(text.Field) ?? new SymbolText();
        return Execute(new Transaction(step, [new SetSymbolText(SheetId, symbol.Id, text.Field, change(own))]));
    }

    /// <summary>Whether <see cref="AddBendAt"/> / <see cref="RemoveBendAt"/> have something at <paramref name="at"/> (the context menu).</summary>
    public bool HasWireAt(Point2 at) => WireSegmentAt(at) is not null;

    /// <inheritdoc cref="HasWireAt"/>
    public bool HasWireCornerAt(Point2 at) => WireCornerAt(at) is not null;

    /// <summary>WR-13 Add bend at <paramref name="at"/> on a wire drawing: a 5 mm notch the user can drag, the drawing Manual;
    /// one step. False with no wire there or a segment too short.</summary>
    public bool AddBendAt(Point2 at) =>
        WireSegmentAt(at) is { } hit && ManualProfile.AddBend(hit.Path, hit.Segment, at) is { } bent && SetManualPath(hit.Graphic, bent, SchematicStrings.UndoAddBend);

    /// <summary>WR-13 Remove bend: the corner at <paramref name="at"/> goes; one step. False with none there or when the
    /// wire would have to leave a pin the other way.</summary>
    public bool RemoveBendAt(Point2 at) =>
        WireCornerAt(at) is { } hit && ManualProfile.RemoveBend(hit.Path, hit.Vertex) is { } kept && SetManualPath(hit.Graphic, kept, SchematicStrings.UndoRemoveBend);

    private bool SetManualPath(WireGraphic graphic, IReadOnlyList<Point2> path, string step) =>
        Execute(new Transaction(step, [new UpdateWireGraphic(SheetId, graphic with { Routing = WireRouting.Manual, Vertices = ValueList.From(path.Skip(1).Take(path.Count - 2)) })]));

    /// <summary>ADDBEND / REMOVEBEND: at the context menu's point when it was just opened on a wire, else a click picks.</summary>
    public void UseBendTool(bool remove) =>
        UseTool(new BendTool(this, remove, message => Message?.Invoke(this, new EditorMessage(message, Dcad.Sdk.Ui.MessageSeverity.Warning))), remove ? "REMOVEBEND" : "ADDBEND", singleShot: true);

    /// <summary>The click of ADDBEND / REMOVEBEND.</summary>
    private sealed class BendTool(SheetEditorViewModel page, bool remove, Action<string> report) : ITool
    {
        public void PointerDown(ToolContext context, Point2 worldPoint)
        {
            if (!(remove ? page.RemoveBendAt(worldPoint) : page.AddBendAt(worldPoint)))
            {
                report(remove ? SchematicStrings.RemoveBendNothing : SchematicStrings.AddBendNothing);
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
    }

    /// <summary>DP-G3: the pins of a highlighted net get the hover ring on this page, until the selection changes.</summary>
    public void RingPins(IReadOnlySet<PinRef> pins)
    {
        ArgumentNullException.ThrowIfNull(pins);
        EnsureScene();
        if (Sheet is not { } sheet)
        {
            return;
        }

        State.RingedPins = [.. Scene.Items.OfType<PinMarkerRenderItem>()
            .Where(m => sheet.Symbols.TryGetValue(new SymbolInstanceId(m.Owner.Id), out var symbol) && pins.Contains(new PinRef(symbol.DeviceId, m.Pin.Port, m.Pin.Pin)))
            .Select(m => m.Position)];
    }

    private QuickInsertViewModel? _quickInsert;

    /// <summary>DP-01: the Quick insert box shown at the cursor, or null.</summary>
    public QuickInsertViewModel? QuickInsert
    {
        get => _quickInsert;
        private set => SetProperty(ref _quickInsert, value);
    }

    /// <summary>INSERT (I): opens Quick insert on this page; the running tool stays until a row is taken.</summary>
    public void OpenQuickInsert(QuickInsertViewModel box)
    {
        ArgumentNullException.ThrowIfNull(box);
        box.Closed += (_, _) =>
        {
            if (ReferenceEquals(QuickInsert, box))
            {
                QuickInsert = null;
            }
        };
        QuickInsert = box;
    }

    private InPlaceEditViewModel? _inPlaceEdit;

    /// <summary>DP-03: the in-place editor over the selected symbol's tag or wire's number, or null.</summary>
    public InPlaceEditViewModel? InPlaceEdit
    {
        get => _inPlaceEdit;
        private set => SetProperty(ref _inPlaceEdit, value);
    }

    /// <summary>F2 on one selected symbol or wire (DP-03): its in-place editor; false when neither is selected alone.</summary>
    public bool OpenInPlaceEdit()
    {
        EnsureScene();
        InPlaceEditViewModel? box = null;
        if (SelectedSymbols is [var symbol] && SelectedWires.Count == 0)
        {
            var at = Scene.ItemsOf(EntityRef.Of(symbol)).OfType<SymbolTextRenderItem>().FirstOrDefault(t => t.Kind == SymbolTextKind.Tag)?.Position
                ?? Scene.ItemsOf(EntityRef.Of(symbol)).OfType<SymbolRefRenderItem>().First().Position;
            box = InPlaceEditViewModel.ForSymbol(_store, SheetId, symbol, at);
        }
        else if (SelectedWires is [var wire] && SelectedSymbols.Count == 0)
        {
            var items = Scene.ItemsOf(EntityRef.Of(wire)).ToList();
            var at = items.OfType<WireLabelRenderItem>().FirstOrDefault()?.Position
                ?? (items.OfType<WireRenderItem>().FirstOrDefault()?.Points is { Count: > 0 } path ? path[path.Count / 2] : Point2.Origin);
            box = InPlaceEditViewModel.ForWire(_store, wire, at);
        }

        if (box is null)
        {
            return false;
        }

        box.Closed += (_, _) =>
        {
            if (ReferenceEquals(InPlaceEdit, box))
            {
                InPlaceEdit = null;
            }
        };
        InPlaceEdit = box;
        return true;
    }

    /// <summary>
    /// DP-04: <paramref name="symbol"/>, just placed with two pins on one straight segment of a wire drawn only on this
    /// page, cuts it - the wire runs to the first pin, a new wire (the next number, the same CSA, colour, type and signal)
    /// from the second, both drawn Auto. DP-05 (setting *Connect facing pins*): its free pins are wired to the free pins
    /// they face. Either joins the placement's undo step. Alt held (or the setting off) inserts nothing.
    /// </summary>
    internal void AfterPlaced(SymbolInstanceId symbol, bool alt)
    {
        BuildScene();
        if (!alt && (_settings?.InsertIntoWire ?? true) && IntoWire(symbol) is { } cut)
        {
            ExecuteMergedStep(cut);
            BuildScene();
        }

        if (_settings?.AutoConnect == true && FacingWires(symbol) is { } wires)
        {
            ExecuteMergedStep(wires);
        }
    }

    private void ExecuteMergedStep(IDocumentCommand command)
    {
        var result = _store.ExecuteMerged(command);
        if (!result.Succeeded)
        {
            Message?.Invoke(this, new EditorMessage(SchematicStrings.Said(command.Description, string.Join("; ", result.Errors.Select(e => e.Message))), Dcad.Sdk.Ui.MessageSeverity.Warning));
        }
    }

    /// <summary>DP-04: the commands that put <paramref name="symbolId"/> into the wire its two pins sit on, or null.</summary>
    internal IDocumentCommand? IntoWire(SymbolInstanceId symbolId)
    {
        var document = _store.Current;
        if (Sheet is not { } sheet || !sheet.Symbols.TryGetValue(symbolId, out var symbol) || PinFacing.WireUnder(Scene, symbolId) is not { } cut
            || cut.Wire.Graphic is not { } graphicId || !sheet.WireGraphics.TryGetValue(graphicId, out var graphic)
            || !document.Wires.TryGetValue(graphic.WireId, out var wire) || wire.CableId is not null
            || document.Sheets.Values.Sum(s => s.WireGraphics.Values.Count(g => g.WireId == wire.Id)) != 1
            || graphic.Start is not PinGraphicAnchor start || graphic.End is not PinGraphicAnchor end
            || !sheet.Symbols.TryGetValue(start.Symbol, out var startSymbol))
        {
            return null;
        }

        var startIsA = new PinRef(startSymbol.DeviceId, start.Pin.Port, start.Pin.Pin) == wire.A;
        var (nearA, nearB) = startIsA ? (cut.NearStart, cut.NearEnd) : (cut.NearEnd, cut.NearStart);
        var (anchorA, anchorB) = startIsA ? ((GraphicAnchor)start, (GraphicAnchor)end) : (end, start);
        var first = wire with { B = new PinRef(symbol.DeviceId, nearA.Port, nearA.Pin) };
        var second = wire with
        {
            Id = WireId.New(),
            Number = WireDefaults.NextFreeNumber(document),
            NumberLocked = false,
            A = new PinRef(symbol.DeviceId, nearB.Port, nearB.Pin),
        };
        var tag = document.Devices.GetValueOrDefault(symbol.DeviceId)?.Tag ?? "?";
        return new Transaction(SchematicStrings.Format(SchematicStrings.UndoPlaceIntoWire, tag, wire.Number),
        [
            new RemoveWireGraphic(SheetId, graphic.Id),
            new UpdateWire(first),
            new AddWire(second),
            new AddWireGraphic(SheetId, new WireGraphic { Id = WireGraphicId.New(), WireId = first.Id, Start = anchorA, End = new PinGraphicAnchor(symbolId, nearA) }),
            new AddWireGraphic(SheetId, new WireGraphic { Id = WireGraphicId.New(), WireId = second.Id, Start = new PinGraphicAnchor(symbolId, nearB), End = anchorB }),
        ]);
    }

    /// <summary>DP-05: a new wire from each free pin of <paramref name="symbolId"/> to the free pin it faces, or null.</summary>
    internal IDocumentCommand? FacingWires(SymbolInstanceId symbolId)
    {
        var document = _store.Current;
        if (Sheet is not { } sheet || !sheet.Symbols.TryGetValue(symbolId, out var symbol))
        {
            return null;
        }

        var wired = document.Wires.Values.SelectMany(w => new[] { w.A, w.B }).ToHashSet();
        var pairs = PinFacing.Partners(Scene, PinFacing.PinsOf(Scene, symbolId), EntityRef.Of(symbolId),
            pin => wired.Contains(new PinRef(symbol.DeviceId, pin.Port, pin.Pin)));
        if (pairs.Count == 0)
        {
            return null;
        }

        var commands = new List<IDocumentCommand>();
        var probe = document;
        foreach (var pair in pairs)
        {
            var target = sheet.Symbols[new SymbolInstanceId(pair.To.Owner.Id)];
            var wire = new Wire
            {
                Id = WireId.New(),
                Number = WireDefaults.NextFreeNumber(probe),
                A = new PinRef(symbol.DeviceId, pair.From.Pin.Port, pair.From.Pin.Pin),
                B = new PinRef(target.DeviceId, pair.To.Pin.Port, pair.To.Pin.Pin),
                CsaMm2 = _wireDefaults.LastCsaMm2,
                Color = _wireDefaults.LastColor,
                WireTypePartId = _wireDefaults.LastWireType,
            };
            probe = probe with { Wires = probe.Wires.Add(wire.Id, wire) }; // the next one takes the next number
            commands.Add(new AddWire(wire));
            commands.Add(new AddWireGraphic(SheetId, new WireGraphic
            {
                Id = WireGraphicId.New(),
                WireId = wire.Id,
                Start = new PinGraphicAnchor(symbolId, pair.From.Pin),
                End = new PinGraphicAnchor(target.Id, pair.To.Pin),
            }));
        }

        return new Transaction(SchematicStrings.Format(SchematicStrings.UndoConnectFacing, pairs.Count), commands);
    }

    /// <summary>DP-05: the dashed lines from the pins of the symbol in hand to the pins they would be wired to.</summary>
    internal void ShowFacingPreview()
    {
        if (_settings?.AutoConnect != true || State.Ghost is not { } ghost)
        {
            return;
        }

        var pairs = PinFacing.Partners(Scene, PinFacing.PinsOf(ghost));
        State.ToolPreviews = pairs.Count == 0 ? null : [.. pairs.Select(p => (IReadOnlyList<Point2>)[p.From.Position, p.To.Position])];
    }

    private PinRef? _chainedFrom;

    /// <summary>DP-07 (H while the wire tool runs): chain wires on or off - the setting *Chain wires*.</summary>
    public bool ToggleChain()
    {
        if (_activeTool is not WireTool || _settings is null)
        {
            return false;
        }

        _settings.WireChain = !_settings.WireChain;
        Message?.Invoke(this, new EditorMessage(_settings.WireChain ? SchematicStrings.ChainOn : SchematicStrings.ChainOff, Dcad.Sdk.Ui.MessageSeverity.Info));
        return true;
    }

    /// <summary>DP-07: a new wire starts at <paramref name="end"/> (the rubber band from there); its pin takes no
    /// second-wire question. Esc ends the chain and the tool stays.</summary>
    private void ChainFrom(WireTool tool, PinGraphicAnchor end)
    {
        BuildScene();
        if (Sheet is not { } sheet || !sheet.Symbols.TryGetValue(end.Symbol, out var symbol)
            || Scene.ItemsOf(EntityRef.Of(end.Symbol)).OfType<PinMarkerRenderItem>().FirstOrDefault(m => m.Pin == end.Pin) is not { } marker)
        {
            return;
        }

        _chainedFrom = new PinRef(symbol.DeviceId, end.Pin.Port, end.Pin.Pin);
        var context = NewContext();
        tool.PointerDown(context, marker.Position);
        tool.PointerUp(context, marker.Position);
    }

    /// <summary>DP-06: the dragged selection is copied to where it was dropped (as paste: new tags and numbers) and the
    /// originals stay; one step. False when nothing of it can be copied (the drag then moves).</summary>
    private bool DuplicateDragged(SelectTool select, Point2 delta)
    {
        if (CopySelection() is not { } copy)
        {
            return false;
        }

        select.Cancel(NewContext());
        var result = copy.Paste(_store.Current, _store.Context.Parts, SheetId, [delta]);
        var command = new Transaction(SchematicStrings.Format(SchematicStrings.UndoDuplicateItems, result.Pasted.Count), [result.Command]);
        if (Execute(command))
        {
            State.ReplaceSelection(result.Pasted);
        }

        return true;
    }

    /// <summary>The selected texts as they are now.</summary>
    public IReadOnlyList<TextNote> SelectedTextNotes =>
        Sheet is { } sheet ? [.. SelectedTexts.Where(sheet.Texts.ContainsKey).Select(id => sheet.Texts[id])] : [];

    /// <summary>The selected labels as they are now.</summary>
    public IReadOnlyList<SignalLabel> SelectedSignalLabels =>
        Sheet is { } sheet ? [.. SelectedLabels.Where(sheet.Labels.ContainsKey).Select(id => sheet.Labels[id])] : [];

    /// <summary>SR-TXT-05 / 06: every selected text bold (framed) unless all are, then none; one step. False with no text selected.</summary>
    public bool ToggleTextStyle(bool frame)
    {
        var texts = SelectedTextNotes;
        if (texts.Count == 0)
        {
            return false;
        }

        var on = !texts.All(t => frame ? t.Framed : t.Bold);
        return ChangeTexts(frame ? SchematicStrings.UndoFrame : SchematicStrings.UndoBold, texts.Select(t => frame ? t with { Framed = on } : t with { Bold = on }), []);
    }

    /// <summary>SR-TXT-02: the height of the selected texts and labels, one step. False with none selected.</summary>
    public bool SetTextHeight(double heightMm)
    {
        var texts = SelectedTextNotes;
        var labels = SelectedSignalLabels;
        return (texts.Count > 0 || labels.Count > 0)
            && ChangeTexts(SchematicStrings.UndoTextHeight, texts.Select(t => t with { HeightMm = heightMm }), labels.Select(l => l with { HeightMm = heightMm }));
    }

    /// <summary>SR-TXT-03: the alignment of the selected texts, one step. False with no text selected.</summary>
    public bool SetTextAlign(HorizontalAlign align)
    {
        var texts = SelectedTextNotes;
        return texts.Count > 0 && ChangeTexts(SchematicStrings.UndoTextAlign, texts.Select(t => t with { HAlign = align }), []);
    }

    private bool ChangeTexts(string description, IEnumerable<TextNote> texts, IEnumerable<SignalLabel> labels)
    {
        var sheet = Sheet!;
        IDocumentCommand[] commands =
        [
            .. texts.Where(t => sheet.Texts[t.Id] != t).Select(t => (IDocumentCommand)new UpdateText(SheetId, t)),
            .. labels.Where(l => sheet.Labels[l.Id] != l).Select(l => (IDocumentCommand)new UpdateLabel(SheetId, l)),
        ];
        return commands.Length == 0 || Execute(new Transaction(description, commands));
    }
}

/// <summary>The kinds the selection filter (SR-HOME-08) lets be selected.</summary>
[Flags]
public enum SelectionFilterKinds
{
    None = 0,
    Symbols = 1,
    Wires = 2,
    Labels = 4,
    Texts = 8,
    Graphics = 16,
    All = Symbols | Wires | Labels | Texts | Graphics,
}
