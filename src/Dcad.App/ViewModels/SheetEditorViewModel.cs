// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.App.Schematic;
using Dcad.Canvas;
using Dcad.Canvas.Interaction;
using Dcad.Canvas.Rendering;
using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Model;

namespace Dcad.App.ViewModels;

/// <summary>
/// One open sheet (M5-T7): owns its <see cref="Scene"/> (rebuilt from the document on every change),
/// <see cref="InteractionState"/>, snapping and the active <see cref="ITool"/>, and is the host the
/// canvas's pointer events are routed to. Every command a tool emits runs on the session's
/// <see cref="DocumentStore"/> (one undo step each; tools wrap multi-command actions themselves).
/// UI-independent, so editing scenarios are tested without a window.
/// </summary>
public sealed partial class SheetEditorViewModel : ObservableObject, IDisposable
{
    private const double DefaultZoom = 2;

    private readonly DocumentStore _store;
    private readonly WireDefaults _wireDefaults;
    private SnapEngine _snapEngine = new();
    private ITool _activeTool = new SelectTool();
    private bool _singleShot;
    private bool _ortho;
    private bool _disposed;
    private Point2 _lastPointer;

    [ObservableProperty]
    private Sheet? _sheet;

    [ObservableProperty]
    private SheetTemplate? _template;

    [ObservableProperty]
    private Scene _scene = new([]);

    [ObservableProperty]
    private string _title = string.Empty;

    [ObservableProperty]
    private string _activeToolName = "SELECT";

    public SheetEditorViewModel(DocumentStore store, SheetId sheetId, WireDefaults wireDefaults)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(wireDefaults);
        _store = store;
        _wireDefaults = wireDefaults;
        SheetId = sheetId;
        State = new InteractionState(new Viewport(Point2.Origin, DefaultZoom, 800, 600));
        _store.DocumentChanged += OnDocumentChanged;
        Rebuild();
        if (Template is { } template)
        {
            State.Viewport = State.Viewport with { Center = new Point2(template.WidthMm / 2, template.HeightMm / 2) };
        }
    }

    /// <summary>Raised once when the sheet no longer exists (deleted, or undone away); the tab closes.</summary>
    public event EventHandler? SheetRemoved;

    /// <summary>A rejected command or other feedback for the command line / messages panel.</summary>
    public event EventHandler<string>? Message;

    public SheetId SheetId { get; }

    public InteractionState State { get; }

    public ITool ActiveTool => _activeTool;

    public bool IsRemoved { get; private set; }

    /// <summary>The status bar's GRID (F7), SNAP (F3) and ORTHO (F8) toggles.</summary>
    public void ApplyModes(bool snapToGrid, bool snapToObjects, bool ortho)
    {
        _snapEngine = new SnapEngine { SnapToGrid = snapToGrid, SnapToObjects = snapToObjects };
        _ortho = ortho;
        ApplyOrtho(_activeTool);
    }

    public void UseSelect() => UseTool(new SelectTool(), "SELECT", singleShot: false);

    public void UseWire() =>
        UseTool(new WireTool((a, b) => _wireDefaults.Create(_store.Current, _store.Context.Parts, a, b), WireGraphicId.New), "WIRE", singleShot: false);

    public void UseMove() => UseTool(new MoveTool(), "MOVE", singleShot: false);

    /// <summary>PLACEDEVICE: the next click places one symbol of <paramref name="deviceId"/>, then SELECT resumes.</summary>
    public void UsePlaceDevice(DeviceId deviceId, string? symbolId = null) =>
        UseTool(new PlaceSymbolTool(deviceId, SymbolInstanceId.New, symbolId), "PLACEDEVICE", singleShot: true);

    public void UseLabel(string signalName) => UseTool(new PlaceLabelTool(signalName, SignalLabelId.New), "LABEL", singleShot: true);

    public void UseText(string text) => UseTool(new PlaceTextTool(text, TextNoteId.New), "TEXT", singleShot: true);

    /// <summary>SPLICE: the next click on a drawn wire inserts a splice there, then SELECT resumes.</summary>
    public void UseSplice() => UseTool(new InsertSpliceTool(message => Message?.Invoke(this, message)), "SPLICE", singleShot: true);

    public void PointerDown(Point2 worldPoint) => Dispatch(worldPoint, (tool, context) => tool.PointerDown(context, worldPoint));

    public void PointerMove(Point2 worldPoint) => Dispatch(worldPoint, (tool, context) => tool.PointerMove(context, worldPoint));

    public void PointerUp(Point2 worldPoint) => Dispatch(worldPoint, (tool, context) => tool.PointerUp(context, worldPoint));

    /// <summary>Escape: abort the gesture in progress; outside SELECT it also returns to SELECT (docs/07-ui-ux.md section 4).</summary>
    public void Cancel()
    {
        if (_activeTool is SelectTool)
        {
            _activeTool.Cancel(NewContext());
            State.ClearSelection();
            return;
        }

        UseSelect();
    }

    /// <summary>The pointer left the canvas: no snap marker or hover should linger.</summary>
    public void PointerExited() => State.Snap = null;

    /// <summary>ROTATE: the selected symbols turn 90° counter-clockwise around their insertion points.</summary>
    public bool RotateSelection() => RunOnSelectedSymbols(symbols => new RotateSymbols(SheetId, symbols, Rotation.R90));

    /// <summary>MIRROR: the selected symbols are mirrored across their own vertical axis.</summary>
    public bool MirrorSelection() => RunOnSelectedSymbols(symbols => new MirrorSymbols(SheetId, symbols));

    public IReadOnlyList<SymbolInstanceId> SelectedSymbols =>
        State.Selected.Where(o => o.Kind == RenderOwnerKind.SymbolInstance).Select(o => new SymbolInstanceId(o.Id)).ToList();

    public IReadOnlyList<WireId> SelectedWires =>
        State.Selected.Where(o => o.Kind == RenderOwnerKind.Wire).Select(o => new WireId(o.Id)).ToList();

    /// <summary>
    /// DELETE: removes the selected symbols (and, with <paramref name="withDevices"/>, their devices
    /// entirely - every symbol, wire and connector of them) and the selected wires, as one undo step.
    /// </summary>
    public bool DeleteSelection(bool withDevices)
    {
        var symbols = SelectedSymbols;
        var wires = SelectedWires;
        if (Sheet is not { } sheet || (symbols.Count == 0 && wires.Count == 0))
        {
            return false;
        }

        var commands = new List<IDocumentCommand>();
        var devices = symbols.Select(s => sheet.Symbols[s].DeviceId).Distinct().ToList();
        if (withDevices)
        {
            commands.AddRange(devices.Select(d => new DeleteDevice(d)));
        }
        else
        {
            commands.AddRange(symbols.Select(s => new RemoveSymbol(SheetId, s)));
        }

        // A wire may already be gone with a deleted device (DeleteDevice cascades to its wires).
        var cascaded = withDevices
            ? _store.Current.Wires.Values.Where(w => devices.Contains(w.A.Device) || devices.Contains(w.B.Device)).Select(w => w.Id).ToHashSet()
            : [];
        commands.AddRange(wires.Where(w => !cascaded.Contains(w)).Select(w => new DeleteWire(w)));

        var ok = Execute(new Transaction("Delete", commands));
        if (ok)
        {
            State.ClearSelection();
        }

        return ok;
    }

    /// <summary>
    /// OFFSHEET (O): ends the wire being drawn off-sheet at the pointer, connected to <paramref name="otherEnd"/>
    /// (a pin drawn on another sheet - docs/07-ui-ux.md section 6, option 3); the marker points to the nearer
    /// sheet edge. The continuation drawing on the other sheet is M5-T11's pending-wire flow.
    /// </summary>
    public bool FinishWireOffSheet(PinRef otherEnd)
    {
        if (_activeTool is not WireTool { IsRouting: true } wire)
        {
            Message?.Invoke(this, "OFFSHEET: start a wire on a pin first.");
            return false;
        }

        var at = State.Snap?.WorldPoint ?? _lastPointer;
        var direction = Template is { } template && at.X < template.WidthMm / 2 ? Direction.Left : Direction.Right;
        var context = NewContext();
        wire.FinishOffSheet(context, otherEnd, at, direction);
        ApplyCommands(context);
        return context.Commands.Count > 0;
    }

    /// <summary>ZOOM E: fit the whole sheet in the current canvas size.</summary>
    public void ZoomToSheet()
    {
        if (Template is not { } template)
        {
            return;
        }

        var viewport = State.Viewport;
        var zoom = Math.Min(viewport.ScreenWidth / template.WidthMm, viewport.ScreenHeight / template.HeightMm) * 0.95;
        State.Viewport = viewport with { Center = new Point2(template.WidthMm / 2, template.HeightMm / 2), Zoom = Math.Max(zoom, 0.02) };
    }

    /// <summary>Runs a command produced outside a pointer gesture (e.g. a typed command); reports a rejection.</summary>
    public bool Execute(IDocumentCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        var result = _store.Execute(command);
        if (!result.Succeeded)
        {
            Message?.Invoke(this, $"{command.Description}: {string.Join("; ", result.Errors.Select(e => e.Message))}");
        }

        return result.Succeeded;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _store.DocumentChanged -= OnDocumentChanged;
    }

    private bool RunOnSelectedSymbols(Func<ValueList<SymbolInstanceId>, IDocumentCommand> command)
    {
        var symbols = SelectedSymbols;
        return symbols.Count > 0 && Execute(command(ValueList.From(symbols)));
    }

    private void UseTool(ITool tool, string name, bool singleShot)
    {
        _activeTool.Cancel(NewContext());
        ApplyOrtho(tool);
        _activeTool = tool;
        _singleShot = singleShot;
        ActiveToolName = name;
        State.ToolPreview = null;
    }

    private void ApplyOrtho(ITool tool)
    {
        switch (tool)
        {
            case WireTool wire:
                wire.Ortho = _ortho;
                break;
            case MoveTool move:
                move.Ortho = _ortho;
                break;
        }
    }

    private void Dispatch(Point2 worldPoint, Action<ITool, ToolContext> action)
    {
        if (IsRemoved)
        {
            return;
        }

        _lastPointer = worldPoint;
        State.Snap = _snapEngine.Snap(worldPoint, State.Viewport, Scene);
        var context = NewContext();
        action(_activeTool, context);
        ApplyCommands(context);
    }

    private void ApplyCommands(ToolContext context)
    {
        if (context.Commands.Count == 0)
        {
            return;
        }

        var allSucceeded = context.Commands.Aggregate(true, (ok, command) => Execute(command) && ok);
        if (allSucceeded && _singleShot)
        {
            UseSelect();
        }
    }

    private ToolContext NewContext() => new() { Document = _store.Current, SheetId = SheetId, Scene = Scene, State = State };

    private void OnDocumentChanged(object? sender, DocumentChangedEventArgs e) => Rebuild();

    private void Rebuild()
    {
        var document = _store.Current;
        if (!document.Sheets.TryGetValue(SheetId, out var sheet))
        {
            if (!IsRemoved)
            {
                IsRemoved = true;
                SheetRemoved?.Invoke(this, EventArgs.Empty);
            }

            return;
        }

        Sheet = sheet;
        Template = document.SheetTemplates.GetValueOrDefault(sheet.TemplateId);
        Scene = SceneBuilder.Build(sheet, document, _store.Context.Parts);
        Title = string.IsNullOrWhiteSpace(sheet.Title) ? $"Sheet {sheet.Number}" : $"{sheet.Number} {sheet.Title}";

        var owners = Scene.Items.Select(i => i.Owner).ToHashSet();
        if (State.Selected.RemoveWhere(o => !owners.Contains(o)) > 0)
        {
            State.NotifyChanged();
        }
    }
}
