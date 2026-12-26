// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Immutable;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.Canvas;
using Dcad.Canvas.Interaction;
using Dcad.Canvas.Rendering;
using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Extensions;
using Dcad.Core.Commands.Project;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Devices;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>
/// One open sheet (M5-T7): owns its <see cref="Scene"/> (rebuilt from the document on every change while shown, see <see cref="IsShown"/>),
/// <see cref="InteractionState"/>, snapping and the active <see cref="ITool"/>, and is the host the
/// canvas's pointer events are routed to. Every command a tool emits runs on the session's
/// <see cref="DocumentStore"/> (one undo step each; tools wrap multi-command actions themselves).
/// UI-independent, so editing scenarios are tested without a window.
/// </summary>
public sealed partial class SheetEditorViewModel : ObservableObject, IDisposable, IVisibilityAware
{
    private const double DefaultZoom = 2;
    internal const double DefaultGridStepMm = 2.5;
    private const double MinGridStepMm = 0.1;
    private const double MaxGridStepMm = 100;
    private const double MarginFraction = 0.05;
    private const double ZoomStepFactor = 1.2;

    private readonly DocumentStore _store;
    private readonly WireDefaults _wireDefaults;
    private readonly IUiSelection? _selection;
    private HashSet<EntityRef> _publishedSelection = [];

    private SnapEngine _snapEngine = new();
    private const double NudgeFreeMm = 0.5;

    /// <summary>How far along a wire from a pin a second wire's splice goes: three grid steps, clear of the pin and its stub.</summary>
    private const double SpliceDistanceMm = 7.5;

    private static readonly TimeSpan NudgeMergeWindow = TimeSpan.FromSeconds(1);

    private (DateTimeOffset At, ProjectDocument From, ProjectDocument After, IReadOnlySet<EntityRef> Targets)? _lastNudge;

    private ITool _activeTool;
    private PlaceToolOptionsViewModel? _placementOptions;
    private WireToolOptionsViewModel? _wireOptions;
    private PendingSplice? _pendingSplice;
    private (Transaction Command, int WentAuto)? _pendingReconnect;
    private bool _keepWireThroughChange;

    private bool _singleShot;
    private bool _ortho;
    private bool _disposed;
    private Point2 _lastPointer;
    private PendingSecondWire? _pendingSecondWire;
    private bool _fitOnFirstSize = true;
    private double _gridStepMm = DefaultGridStepMm;
    private bool _showGrid = true;
    private bool _showMarkers = true;
    private Viewport? _pageFit;
    private Viewport? _beforePageFit;
    private (ITool Tool, string Name, bool SingleShot)? _beforeZoomWindow;
    private (ProjectDocument Document, string Key, string? Role, SymbolDef? Drawing)? _ghostDrawing;
    private PlacementRef? _dragged;
    private DeviceId _deviceFromPart;
    private bool _isShown = true;
    private bool _sceneStale;

    [ObservableProperty]
    private Sheet? _sheet;

    partial void OnSheetChanged(Sheet? value)
    {
        OnPropertyChanged(nameof(ShowEmptyHint));
    }

    /// <summary>PG-18: Centered hint on an empty schematic page.</summary>
    public bool ShowEmptyHint => Sheet is { } s
        && s.Kind == SheetKind.Schematic
        && s.Symbols.Count == 0
        && s.WireGraphics.Count == 0
        && s.Texts.Count == 0;

    [ObservableProperty]
    private PlotFrame? _plotFrame;

    /// <summary>CR-25: the project the page is drawn from - the title block shows its fields as printed.</summary>
    [ObservableProperty]
    private ProjectDocument? _document;

    private Scene _scene = new([]);

    [ObservableProperty]
    private string _title = string.Empty;

    [ObservableProperty]
    private string _activeToolName = "SELECT";

    /// <summary>CR-20: the command whose tool runs here - the one the user picked (PLACEPART, GROUND, RECTANGLE...), which the
    /// ribbon shows pressed; <see cref="ActiveToolName"/> names the tool itself.</summary>
    [ObservableProperty]
    private string _toolCommand = "SELECT";

    partial void OnActiveToolNameChanged(string value) => ToolCommand = CommandOfTool(value);

    /// <summary>The command a tool's name stands for where the two differ.</summary>
    private static string CommandOfTool(string name) => name == "RECT" ? "RECTANGLE" : name;

    /// <param name="selection">The shared selection (M5-T9, <see cref="IUiHost.Selection"/>) this canvas publishes to and
    /// mirrors; null for an isolated editor.</param>
    public SheetEditorViewModel(DocumentStore store, SheetId sheetId, WireDefaults wireDefaults, IUiSelection? selection = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(wireDefaults);
        _store = store;
        _wireDefaults = wireDefaults;
        _activeTool = NewSelectTool();
        _selection = selection;
        SheetId = sheetId;
        State = new InteractionState(new Viewport(Point2.Origin, DefaultZoom, 800, 600));
        _store.DocumentChanged += OnDocumentChanged;
        Rebuild();
        if (PlotFrame is { } frame)
        {
            State.Viewport = State.Viewport with { Center = new Point2(frame.Format.WidthMm / 2, frame.Format.HeightMm / 2) };
        }

        if (_selection is not null)
        {
            Mirror(_selection);
            State.Changed += OnStateChanged;
            _selection.Changed += OnSharedSelectionChanged;
        }
    }

    /// <summary>Raised once when the sheet no longer exists (deleted, or undone away); the tab closes.</summary>
    public event EventHandler? SheetRemoved;

    /// <summary>A rejected command or other feedback for the command line / messages panel.</summary>
    public event EventHandler<EditorMessage>? Message;

    /// <summary>
    /// A new wire would land on a pin that already has one: the prompt to show; answer with
    /// <see cref="AnswerSecondWire"/>. Without a subscriber the wire is simply allowed.
    /// </summary>
    public event EventHandler<string>? SecondWireQuestion;

    /// <summary>The pending off-sheet wire this sheet was continuing ended: true = completed here, false = cancelled (Esc, another tool).</summary>
    public event EventHandler<bool>? PendingWireEnded;

    /// <summary>An off-sheet wire tool ended: true = completed, false = cancelled.</summary>
    public event EventHandler<bool>? OffSheetWireEnded;

    public SheetId SheetId { get; }

    public InteractionState State { get; }

    /// <summary>The clock nudges are merged by.</summary>
    public TimeProvider Time { get; init; } = TimeProvider.System;

    public ITool ActiveTool => _activeTool;

    public bool IsRemoved { get; private set; }

    /// <summary>The status bar's GRID (F7), SNAP (F3) and ORTHO (F8) toggles.</summary>
    public void ApplyModes(bool snapToGrid, bool snapToObjects, bool ortho)
    {
        NewSnapEngine(snapToGrid, snapToObjects);
        _ortho = ortho;
        ApplyOrtho(_activeTool);
    }

    public void UseSelect() => UseTool(NewSelectTool(), "SELECT", singleShot: false);

    /// <summary>Clears the current selection on this sheet and updates the shared selection (TB-07).</summary>
    public void ClearSelection()
    {
        if (State.Selected.Count > 0)
        {
            State.Selected.Clear();
            State.NotifyChanged();
        }
    }

    public void UseWire()
    {
        var tool = NewWireTool();
        UseTool(tool, "WIRE", singleShot: false);
        WireOptions = new WireToolOptionsViewModel(this, tool, _wireDefaults, () => _store.Current, _store.Context.Parts);
    }

    public void UseMove() => UseTool(new MoveTool(), "MOVE", singleShot: false);

    /// <summary>
    /// PLACEDEVICE: the next click places one symbol of <paramref name="deviceId"/>, then SELECT resumes. With no role named
    /// it takes the first one the device has not placed yet (SY-17), so PD K1 twice gives the coil, then the contact.
    /// </summary>
    /// <param name="command">The command the ribbon shows pressed while it is in hand (GROUND places a ground point this way).</param>
    public void UsePlaceDevice(DeviceId deviceId, string? symbolId = null, string command = "PLACEDEVICE")
    {
        var document = _store.Current;
        var parts = _store.Context.Parts;
        var roles = !document.Devices.TryGetValue(deviceId, out var device) ? []
            : DeviceParts.TryBody(document, parts, device, out var part) ? SymbolResolver.Roles(document, parts, part)
            : OwnPlaces(device);
        var placed = document.Sheets.Values.SelectMany(s => s.Symbols.Values).Where(s => s.DeviceId == deviceId).SelectMany(s => s.Functions).ToHashSet();
        var role = symbolId ?? roles.FirstOrDefault(r => !placed.Contains(r)) ?? (roles.Count > 0 ? roles[0] : null);
        if (symbolId is null && roles.Count > 0 && roles.All(placed.Contains) && device is not null)
        {
            // ADR 0023 §3: a function is drawn once - a device whose functions are all drawn has nothing left to place.
            Message?.Invoke(this, new EditorMessage(SchematicStrings.Format(SchematicStrings.DeviceFullyPlaced, device.Tag), MessageSeverity.Info));
            return;
        }
        var tool = new PlaceSymbolTool(deviceId, SymbolInstanceId.New, role)
        {
            Variants = roles,
            Drawing = variant => DrawingOf(deviceId, variant),
            Card = (variant, by, mirror) => CardOf(deviceId, variant, by, mirror),
        };
        UseTool(tool, "PLACEDEVICE", singleShot: true, command);
        PlacementOptions = new PlaceToolOptionsViewModel(this, tool, () => _store.Current.Devices.TryGetValue(deviceId, out var shown) ? shown.Tag : string.Empty, repeats: false);
        ClaimPlacementKeys();
    }

    // ADR 0023 §3: the places of a device with no part (a splice, a temporary box) are its own functions, each drawn by its
    // block's symbol or the generator - in number order ("1", "2", … "10"). A ground point names none: GroundPlacement
    // takes its first undrawn place, else adds one.
    private static IReadOnlyList<string> OwnPlaces(Device device) =>
        device.Parts.Count > 0 || ConnectionDevices.Is(device, FunctionTypes.GroundPoint) ? [] : [.. device.Functions.Keys.OrderBy(k => int.TryParse(k, CultureInfo.InvariantCulture, out var n) ? n : int.MaxValue).ThenBy(k => k, StringComparer.Ordinal)];

    /// <summary>
    /// SY-19, SY-20: each click makes a new device of the part with the next free tag and places it, one undo step per
    /// click, until Esc. The tag can be changed afterwards; nothing is written before a click. False when no part has the id:
    /// the running tool stays.
    /// </summary>
    public bool UsePlacePart(PartId partId)
    {
        var document = _store.Current;
        var parts = _store.Context.Parts;
        if (!PartResolver.TryResolve(document, parts, partId, out var part))
        {
            return false;
        }

        var roles = SymbolResolver.Roles(document, parts, part);
        string NextTag() => DeviceTagSuggester.Suggest(_store.Context.Parts, part, _store.Current.Devices.Values.Select(d => d.Tag));
        var tool = new PlaceSymbolTool(default, SymbolInstanceId.New, roles.Count > 0 ? roles[0] : null)
        {
            Variants = roles,
            Drawing = role => DrawingOf(partId, role),
            Card = (role, by, mirror) => CardOf(partId, role, by, mirror),
            Placing = (sheet, symbol) =>
            {
                var tag = NextTag();
                var device = new Device { Id = DeviceId.New(), Tag = tag, Parts = DeviceParts.Only(partId) };
                _deviceFromPart = device.Id;
                return new Transaction(SchematicStrings.Format(SchematicStrings.UndoPlace, tag), [new AddDevice(device), new PlaceSymbol(sheet, symbol with { DeviceId = device.Id })]);
            },
        };
        UseTool(tool, "PLACEDEVICE", singleShot: !RepeatPlacement, "PLACEPART");
        PlacementOptions = new PlaceToolOptionsViewModel(this, tool, () => SchematicStrings.Format(SchematicStrings.ToolOptionNewDevice, NextTag()), repeats: RepeatPlacement);
        ClaimPlacementKeys();
        _pieces = roles.Count > 1 ? new PartPieces(partId, default, [.. roles]) : null;
        TakenInHand(Dcad.Sdk.Library.CatalogItemKey.Of(partId));
        return true;
    }

    /// <summary>CR-55: the part in hand is drawn in pieces, and the device just made still has these to place.</summary>
    private sealed record PartPieces(PartId Part, DeviceId Device, List<string> Left);

    private PartPieces? _pieces;

    /// <summary>
    /// CR-55: a click placed a piece of a part (a relay's coil): the next click places its next piece (the contact), and the click after
    /// the last one a new device. Esc leaves the rest in the Devices navigator. Off with the setting that also rules kits of symbols (SF-06).
    /// </summary>
    private void AfterPieceClick(string? placed)
    {
        if (_pieces is not { } pieces || !SymbolDefaults.PlaceRemaining || !RepeatPlacement)
        {
            return;
        }

        var left = pieces.Left.Where(r => r != placed).ToList();
        if (left.Count == 0)
        {
            UsePlacePart(pieces.Part);
            return;
        }

        var device = pieces.Device == default ? _deviceFromPart : pieces.Device;
        var tool = new PlaceSymbolTool(device, SymbolInstanceId.New, left[0])
        {
            Variants = left,
            Drawing = role => DrawingOf(device, role),
            Card = (role, by, mirror) => CardOf(device, role, by, mirror),
        };
        UseTool(tool, "PLACEDEVICE", singleShot: false, "PLACEPART");
        PlacementOptions = new PlaceToolOptionsViewModel(
            this, tool, () => _store.Current.Devices.TryGetValue(device, out var shown) ? SchematicStrings.Format(SchematicStrings.ToolOptionPiecesLeft, shown.Tag, left.Count) : string.Empty, repeats: true);
        ClaimPlacementKeys();
        _pieces = pieces with { Device = device, Left = left };
    }

    /// <summary>Esc with pieces of a device left: a new device of the part is in hand again, the pieces wait in the navigator.</summary>
    private bool LeavePieces()
    {
        if (_pieces is not { } pieces || pieces.Device == default || _activeTool is not PlaceSymbolTool)
        {
            return false;
        }

        UseSelect();
        return true;
    }

    /// <summary>CR-40 d: a part or a symbol was taken in hand, from wherever it came (its <see cref="Dcad.Sdk.Library.CatalogItemKey"/>) -
    /// the one place that says what was used.</summary>
    public event EventHandler<string>? ItemInHand;

    /// <summary>A drag over the page only shows the item: it counts when it is dropped (<see cref="Drop"/>).</summary>
    private void TakenInHand(string item)
    {
        if (!_startingDrag)
        {
            ItemInHand?.Invoke(this, item);
        }
    }

    private bool _startingDrag;

    /// <summary>
    /// GROUND (SR-INS-07, CR-29): a ground symbol in hand at once, of ground point <paramref name="deviceId"/>. A ground
    /// point not in the project yet (<paramref name="tag"/>) is made by the first click, in the same undo step - nothing is
    /// written when the placing is cancelled. Each further symbol of it is a place of its own (<see cref="GroundPlacement"/>).
    /// </summary>
    /// <param name="style">The style of the symbol (<see cref="GroundStyle"/>) when it is not the project's.</param>
    public void UsePlaceGround(DeviceId deviceId, string tag, string? style = null)
    {
        SymbolInstance Styled(SymbolInstance symbol) => style is null || style == _store.Current.Settings.Drawing.GroundSymbol
            ? symbol
            : symbol with { Ext = symbol.Ext.SetItem(GroundStyle.Key, $"\"{style}\"") };
        var tool = new PlaceSymbolTool(deviceId, SymbolInstanceId.New, null)
        {
            Drawing = _ => GroundDrawing(deviceId, tag),
            Placing = (sheet, symbol) =>
            {
                _deviceFromPart = deviceId; // DevicePlaced names the ground point
                return GroundPlacement.Placing(_store.Current, sheet, Styled(symbol), tag);
            },
        };
        UseTool(tool, "PLACEDEVICE", singleShot: !RepeatPlacement, "GROUND");
        PlacementOptions = new PlaceToolOptionsViewModel(this, tool, () => tag, repeats: RepeatPlacement);
        ClaimPlacementKeys();
    }

    /// <summary>
    /// CR-30: the ground symbol just placed (<paramref name="placedId"/>, the last undo step) belongs to another ground
    /// point: its placing is undone and done again, at the same place, for <paramref name="deviceId"/> (made when the
    /// project does not have it), with what placing does after (DP-04 / DP-05). False when it is no longer the last step.
    /// </summary>
    public bool PlaceGroundAgain(SymbolInstanceId placedId, DeviceId deviceId, string tag)
    {
        if (!_store.Current.Sheets.TryGetValue(SheetId, out var sheet) || !sheet.Symbols.TryGetValue(placedId, out var placed) || !_store.Undo())
        {
            return false;
        }

        if (_store.Current.Sheets.TryGetValue(SheetId, out var undone) && undone.Symbols.ContainsKey(placedId))
        {
            _store.Redo(); // the last step was not its placing (it was moved, or another symbol placed since)
            return false;
        }

        var symbol = placed with { Id = SymbolInstanceId.New(), DeviceId = deviceId, Function = null };
        if (!Execute(GroundPlacement.Placing(_store.Current, SheetId, symbol, tag)))
        {
            _store.Redo(); // the first placing stays
            return false;
        }

        AfterPlaced(symbol.Id, alt: false);
        LastPlacedSymbol = symbol.Id;
        return true;
    }

    /// <summary>CR-30: the symbol the last click placed (the ground question asks about it).</summary>
    public SymbolInstanceId? LastPlacedSymbol { get; private set; }

    /// <summary>SY-18, SY-19, MD-02: a device (or one piece of it), part or symbol dragged over the page: its placement
    /// preview follows; false = not something this project can place.</summary>
    public bool DragOver(PlacementRef payload, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(payload);
        if (_dragged != payload || _activeTool is not PlaceSymbolTool)
        {
            _startingDrag = true;
            try
            {
                _dragged = StartPlacing(payload) ? payload : null;
            }
            finally
            {
                _startingDrag = false;
            }
        }

        if (_dragged is null)
        {
            return false;
        }

        PointerMove(worldPoint);
        return true;
    }

    /// <summary>The drag went off the page without dropping: nothing is in hand any more.</summary>
    public void DragLeft()
    {
        if (_dragged is not null)
        {
            _dragged = null;
            UseSelect();
        }
    }

    /// <summary>SY-18, SY-19, MD-02: what is dropped on the page is placed where it lands; a part or symbol then stays in
    /// hand and counts as used (<see cref="ItemInHand"/>). False when nothing was taken.</summary>
    public bool Drop(PlacementRef payload, Point2 worldPoint)
    {
        ArgumentNullException.ThrowIfNull(payload);
        if (!DragOver(payload, worldPoint))
        {
            if (!payload.IsNone)
            {
                Message?.Invoke(this, new EditorMessage(SchematicStrings.DroppedItemUnknown, MessageSeverity.Warning));
            }

            return false;
        }

        _dragged = null;
        PointerDown(worldPoint);
        PointerUp(worldPoint);
        if (payload.Part is { } part)
        {
            TakenInHand(Dcad.Sdk.Library.CatalogItemKey.Of(part));
        }
        else if (payload.Symbol is { } symbol)
        {
            TakenInHand(Dcad.Sdk.Library.CatalogItemKey.Of(symbol));
        }

        return true;
    }

    private bool StartPlacing(PlacementRef payload)
    {
        if (payload.Device is { } deviceId)
        {
            if (!_store.Current.Devices.ContainsKey(deviceId))
            {
                return false;
            }

            UsePlaceDevice(deviceId, payload.Role);
            return true;
        }

        if (payload.Part is { } partId)
        {
            return UsePlacePart(partId);
        }

        return payload.Symbol is { } symbolRef && UsePlaceSymbol(symbolRef);
    }

    /// <summary>The place keys (Space, R, M, Tab, Esc) belong to this page now, wherever the focus is: a tool started
    /// elsewhere, or a drop-down of the Tool tab that closed.</summary>
    public event EventHandler? PlacementKeysClaimed;

    /// <summary>A click placed a symbol of this device (what PLACEAGAIN repeats, on any page: SR-INS-03).</summary>
    public event EventHandler<DeviceId>? DevicePlaced;

    /// <summary>What the Tool tab shows while the wire tool runs (SC-TOOL-01); null otherwise.</summary>
    public WireToolOptionsViewModel? WireOptions
    {
        get => _wireOptions;
        private set
        {
            var previous = _wireOptions;
            if (SetProperty(ref _wireOptions, value))
            {
                previous?.Dispose();
            }
        }
    }

    /// <summary>Backspace while drawing a wire: the last via point goes; false = not for the wire tool (WR-06).</summary>
    public bool WireRemoveVia()
    {
        if (_activeTool is not WireTool { IsRouting: true } wire)
        {
            return false;
        }

        wire.RemoveLastVia(NewContext());
        return true;
    }

    /// <summary>Space with the wire tool running: the other way round the next step (SC-TOOL-01); false = not for it.</summary>
    public bool WireFlipBend()
    {
        if (_activeTool is not WireTool wire)
        {
            return false;
        }

        wire.FlipFirstBend(NewContext());
        return true;
    }

    /// <summary>What the Tool tab shows while a symbol is in hand (SC-TOOL-02); null otherwise.</summary>
    public PlaceToolOptionsViewModel? PlacementOptions
    {
        get => _placementOptions;
        private set => SetProperty(ref _placementOptions, value);
    }

    /// <summary>The Tool tab stays while a zoom window runs in front of the place tool: its picks reach the tool that waits.</summary>
    public void PlacementSetVariant(string? variant) => ToolInHand?.SetVariant(NewContext(), variant);

    public void PlacementSetRotation(Rotation rotation) => ToolInHand?.SetRotation(NewContext(), rotation);

    public void ClaimPlacementKeys() => PlacementKeysClaimed?.Invoke(this, EventArgs.Empty);

    /// <summary>The place tool, running or waiting behind a zoom window.</summary>
    private PlaceSymbolTool? ToolInHand => (_beforeZoomWindow?.Tool ?? _activeTool) as PlaceSymbolTool;

    /// <summary>The place tool's own keys: Space or R turn, M mirrors, Tab changes the role (SY-17); false = not for it.</summary>
    public bool PlacementRotate(bool clockwise = false)
    {
        if (_activeTool is PlaceSymbolTool symbolTool)
        {
            // DP-G3: Shift+Space / Shift+R turn the other way.
            symbolTool.SetRotation(NewContext(), (Rotation)(((int)symbolTool.Rotation + (clockwise ? 3 : 1)) % 4));
            return true;
        }

        if (_activeTool is PlaceTextTool textTool)
        {
            textTool.Rotate(NewContext());
            return true;
        }

        if (_activeTool is PlaceLabelTool labelTool)
        {
            labelTool.Rotate(NewContext());
            return true;
        }

        if (_activeTool is OffSheetWireTool offSheetTool)
        {
            offSheetTool.Rotate(NewContext());
            return true;
        }

        return false;
    }

    public bool PlacementMirror(bool topBottom = false)
    {
        if (_activeTool is OffSheetWireTool offSheetTool)
        {
            offSheetTool.Mirror(NewContext());
            return true;
        }

        // DP-G3: Shift+M mirrors top to bottom - a left-right mirror turned half way.
        return OnPlaceTool(t =>
        {
            t.Mirror(NewContext());
            if (topBottom)
            {
                t.SetRotation(NewContext(), (Rotation)(((int)t.Rotation + 2) % 4));
            }
        });
    }

    public bool PlacementNextVariant() => OnPlaceTool(t => t.NextVariant(NewContext()));

    private bool OnPlaceTool(Action<PlaceSymbolTool> act)
    {
        if (_activeTool is not PlaceSymbolTool tool)
        {
            return false;
        }

        act(tool);
        return true;
    }

    /// <summary>What the role draws in the document as it is now, kept while nothing changes: the tool asks on every pointer move.</summary>
    private SymbolDef? DrawingOf(PartId partId, string? role) =>
        Remembered($"part:{partId}", role, document => PartResolver.TryResolve(document, _store.Context.Parts, partId, out var part)
            ? Draw(document, part, default, role)
            : null);

    private SymbolDef? DrawingOf(DeviceId deviceId, string? role) =>
        Remembered($"device:{deviceId}", role, document => document.Devices.TryGetValue(deviceId, out var device)
            && DeviceParts.TryBody(document, _store.Context.Parts, device, out var body)
            ? Draw(document, body, deviceId, role)
            : null);

    private SymbolDef? CardOf(PartId partId, string? role, Rotation by, bool mirror) =>
        Remembered($"card:{partId}:{by}:{mirror}", role, document => PartResolver.TryResolve(document, _store.Context.Parts, partId, out var part)
            ? CardOf(document, part, default, role, by, mirror)
            : null);

    private SymbolDef? CardOf(DeviceId deviceId, string? role, Rotation by, bool mirror) =>
        Remembered($"card:{deviceId}:{by}:{mirror}", role, document => document.Devices.TryGetValue(deviceId, out var device)
            && DeviceParts.TryBody(document, _store.Context.Parts, device, out var body)
            ? CardOf(document, body, deviceId, role, by, mirror)
            : null);

    // CR-51: an I/O channel in hand, drawn as its card; null for any other function.
    private SymbolDef? CardOf(ProjectDocument document, Part part, DeviceId deviceId, string? role, Rotation by, bool mirror) =>
        ChannelBox.IsCardOf(document, _store.Context.Parts, part, role)
            ? SymbolResolver.ForInstance(document, _store.Context.Parts, part,
                ChannelBox.Card(new SymbolInstance { Id = default, DeviceId = deviceId, Function = role, Rotation = by, Mirrored = mirror }))
            : null;

    // A ground place in hand: the drawing of a new place of the ground point (its style's symbol), made up when the project
    // does not have the ground point yet.
    private SymbolDef? GroundDrawing(DeviceId deviceId, string tag) =>
        Remembered($"ground:{deviceId}", null, document =>
        {
            var preview = ConnectionDevices.New(deviceId, tag, FunctionTypes.GroundPoint, 1);
            var shown = document with { Devices = document.Devices.SetItem(deviceId, preview) };
            return DeviceParts.TryBody(shown, _store.Context.Parts, preview, out var body) ? Draw(shown, body, deviceId, "1") : null;
        });

    private SymbolDef? Draw(ProjectDocument document, Part part, DeviceId deviceId, string? role)
    {
        var parts = _store.Context.Parts;
        var drawing = role is null ? null
            : SymbolResolver.ForInstance(document, parts, part, new SymbolInstance { Id = default, DeviceId = deviceId, Function = role });
        if (drawing is not null || (role is not null && PartFunctions.Find(document, parts, part, role) is null))
        {
            return drawing;
        }

        // The generator: the box of the function's points, else of every pin.
        var pins = role is not null && document.Devices.TryGetValue(deviceId, out var device)
            ? SymbolResolver.ShownPins(null, part, device, new SymbolInstance { Id = default, DeviceId = deviceId, Function = role })
            : [.. PartPins.Enumerate(part)];
        return new DefaultSymbolGenerator().Generate(part, [.. pins]);
    }

    private SymbolDef? Remembered(string key, string? role, Func<ProjectDocument, SymbolDef?> make)
    {
        var document = _store.Current;
        if (_ghostDrawing is { } known && ReferenceEquals(known.Document, document) && known.Key == key && known.Role == role)
        {
            return known.Drawing;
        }

        var drawing = make(document);
        _ghostDrawing = (document, key, role, drawing);
        return drawing;
    }

    /// <summary>The symbol in hand goes until the pointer next moves over the page; a key meanwhile turns it unseen.</summary>
    public void HideGhost() => (_activeTool as PlaceSymbolTool)?.Cancel(SceneFreeContext());

    /// <summary>LABEL: the next click on a wire names its signal and draws the name there (CR-32: through <see cref="SignalNames"/>,
    /// so the wire takes the name and its other pages show it too).</summary>
    public void UseLabel(string signalName) => UseTool(
        new PlaceLabelTool(signalName, SignalLabelId.New)
        {
            Naming = (sheet, label) => label.AttachedWireId is { } wire
                ? new Transaction(SchematicStrings.UndoSignalName, SignalNames.Set(_store.Current, _store.Context.Parts, [wire], label.SignalName, (sheet, label)))
                : new AddLabel(sheet, label),
        },
        "LABEL",
        singleShot: true);

    /// <summary>CR-32: a label renamed renames its wire's signal, and so every label of it; a label on no wire only itself.</summary>
    public bool RenameLabel(SignalLabel label, string name)
    {
        ArgumentNullException.ThrowIfNull(label);
        if (SignalNames.Clean(name) is not { } signal)
        {
            return false;
        }

        return label.AttachedWireId is { } wire
            ? Execute(new Transaction(SchematicStrings.UndoSignalName, SignalNames.Set(_store.Current, _store.Context.Parts, [wire], signal)))
            : Execute(new UpdateLabel(SheetId, label with { SignalName = signal }));
    }

    public void UseOffSheetWire(OffSheetWireTool? existingTool = null)
    {
        var tool = existingTool ?? new OffSheetWireTool(
            (a, b) => _wireDefaults.Create(_store.Current, _store.Context.Parts, a, b),
            WireGraphicId.New,
            statusReporter: msg => Message?.Invoke(this, new EditorMessage(msg, MessageSeverity.Info)));
        UseTool(tool, "OFFSHEET", singleShot: true);
    }

    public void UseText(string text) => UseTool(new PlaceTextTool(text, TextNoteId.New), "TEXT", singleShot: true);

    public void UseLine() => UseTool(new DrawLineTool(SheetGraphicId.New), "LINE", singleShot: true);

    public void UseRectangle() => UseTool(new DrawRectangleTool(SheetGraphicId.New), "RECT", singleShot: true);

    public void UseEllipse() => UseTool(new DrawEllipseTool(SheetGraphicId.New), "ELLIPSE", singleShot: true);

    public void UsePolyline() => UseTool(new DrawPolylineTool(SheetGraphicId.New), "POLYLINE", singleShot: true);

    public bool PolylineFinish()
    {
        if (_activeTool is DrawPolylineTool polyline)
        {
            var succeeded = polyline.Finish(NewContext());
            UseSelect();
            return succeeded;
        }

        return false;
    }

    /// <summary>SPLICE: the next click on a drawn wire inserts a splice there, then SELECT resumes.</summary>
    public void UseSplice() => UseTool(new InsertSpliceTool(_store.Context.Parts, message => Message?.Invoke(this, new EditorMessage(message, MessageSeverity.Warning))), "SPLICE", singleShot: true);

    /// <param name="worldPoint">Where the pointer is.</param>
    /// <param name="modifiers">The keys held: Alt means no snapping at all (CV-05).</param>
    public void PointerDown(Point2 worldPoint, ToolModifiers modifiers = ToolModifiers.None)
    {
        ContextPoint = null; // a context menu's point is good until the next press
        DropPointQuestions(); // a new press passes over an unanswered question: its answer must not land on a later one
        if (!AskToSplice(worldPoint))
        {
            Dispatch(worldPoint, modifiers, (tool, context) => tool.PointerDown(context, worldPoint));
        }
    }

    public void PointerMove(Point2 worldPoint, ToolModifiers modifiers = ToolModifiers.None) => Dispatch(worldPoint, modifiers, (tool, context) => tool.PointerMove(context, worldPoint));

    public void PointerUp(Point2 worldPoint, ToolModifiers modifiers = ToolModifiers.None)
    {
        // DP-06: Ctrl held when a drag of the selection ends duplicates instead of moving.
        if (modifiers.HasFlag(ToolModifiers.Ctrl) && _activeTool is SelectTool { MoveDelta: { } delta } select && DuplicateDragged(select, delta))
        {
            return;
        }

        Dispatch(worldPoint, modifiers, (tool, context) => tool.PointerUp(context, worldPoint));
    }

    /// <summary>Escape: abort the gesture in progress; outside SELECT it also returns to SELECT (docs/07-ui-ux.md section 4). A wire being
    /// drawn goes first and the tool stays, so a second Esc leaves it (WR-06).</summary>
    public void Cancel()
    {
        DropPointQuestions();
        if (LeaveSymbolDevice() || LeavePieces())
        {
            return;
        }

        if (_activeTool is WireTool { IsRouting: true } routing)
        {
            routing.Cancel(NewContext());
            return;
        }

        if (_activeTool is OffSheetWireTool { IsInProgress: true } offSheetInProgress)
        {
            offSheetInProgress.Cancel(NewContext());
            OffSheetWireEnded?.Invoke(this, false);
            UseSelect();
            return;
        }

        if (_activeTool is DrawLineTool lineTool && lineTool.IsDrawing)
        {
            lineTool.Cancel(NewContext());
            return;
        }

        if (_activeTool is DrawRectangleTool rectTool && rectTool.IsDrawing)
        {
            rectTool.Cancel(NewContext());
            return;
        }

        if (_activeTool is DrawEllipseTool ellipseTool && ellipseTool.IsDrawing)
        {
            ellipseTool.Cancel(NewContext());
            return;
        }

        if (_activeTool is DrawPolylineTool polylineTool && polylineTool.IsDrawing)
        {
            polylineTool.Cancel(NewContext());
            return;
        }

        if (_activeTool is ZoomWindowTool)
        {
            EndZoomWindow();
            return;
        }

        if (_activeTool is SelectTool select)
        {
            var gesture = select.IsInGesture;
            select.Cancel(NewContext());
            if (!gesture)
            {
                State.ClearSelection(); // the first Esc ends a drag and keeps what it held (SE-03)
            }

            return;
        }

        UseSelect();
    }

    /// <summary>The press ended, with or without a release: a drag does not go on with no button held (another window took
    /// the pointer, the tab went away).</summary>
    public void PointerCaptureLost() => EndMove();

    /// <summary>A press under way on the select or move tool ends, and nothing is written. The tool stays.</summary>
    private void EndMove()
    {
        if (_activeTool is SelectTool { IsInGesture: true } or MoveTool)
        {
            _activeTool.Cancel(SceneFreeContext());
        }
    }

    /// <summary>The pointer left the canvas, or the page moved under it: no snap marker or hover should linger.</summary>
    public void PointerExited()
    {
        State.Snap = null;
        State.Hover = null;
        State.HoverPin = null;
        State.HoverText = null;
        HideGhost();
    }

    /// <summary>
    /// An arrow key (SE-06): the selection moves by one grid step, ten with Shift, 0.5 mm with Alt. Nudges less than a
    /// second apart, with nothing else in between, undo as one step. False when there is nothing to nudge, or a press or
    /// another tool is under way.
    /// </summary>
    /// <param name="dx">-1, 0 or 1 along X.</param>
    /// <param name="dy">-1, 0 or 1 along Y (up).</param>
    /// <param name="modifiers">The keys held; an arrow with Ctrl is not a nudge.</param>
    public bool Nudge(int dx, int dy, ToolModifiers modifiers)
    {
        if (IsRemoved || modifiers.HasFlag(ToolModifiers.Ctrl) || _activeTool is not SelectTool { IsInGesture: false } || Sheet is not { } sheet)
        {
            return false;
        }

        var targets = SheetMove.Targets(sheet, State.Selected);
        if (targets.Count == 0)
        {
            return false;
        }

        var step = modifiers.HasFlag(ToolModifiers.Alt) ? NudgeFreeMm : modifiers.HasFlag(ToolModifiers.Shift) ? 10 * GridStepMm : GridStepMm;
        var move = SheetMove.Move(Scene, sheet, targets, new Point2(dx * step, dy * step));
        var command = move.Command;
        var now = Time.GetUtcNow();
        var joins = _lastNudge is { } last && ReferenceEquals(last.After, _store.Current) && last.Targets.SetEquals(targets) && now - last.At <= NudgeMergeWindow;
        var from = joins ? _lastNudge!.Value.From : _store.Current;
        if (Report(command, joins ? _store.ExecuteMerged(command) : _store.Execute(command)))
        {
            // Back where it began the step is gone from the history, so the next nudge has nothing to join.
            _lastNudge = Equals(from, _store.Current) ? null : (now, from, _store.Current, targets);
            ReportWentAuto(move.WentAuto);
        }

        return true;
    }

    /// <summary>RESETROUTING (WR-12): the drawings of the selected wires go back to automatic routing, or all of the page's. False when nothing changes.</summary>
    public bool ResetRouting(bool wholePage)
    {
        if (Sheet is not { } sheet)
        {
            return false;
        }

        var wires = SelectedWires.ToHashSet();
        var graphics = sheet.WireGraphics.Values
            .Where(g => g.Routing == WireRouting.Manual && (wholePage || wires.Contains(g.WireId)))
            .Select(g => g.Id)
            .ToList();
        return graphics.Count > 0 && Execute(new SetWireRouting(SheetId, ValueList.From(graphics), WireRouting.Auto));
    }

    /// <summary>ROTATE (SE-07): the selected symbols turn 90° counter-clockwise (<paramref name="clockwise"/>: the other way) around the
    /// centre of their bounding box (<see cref="TurnCentre"/>) - one symbol in place - and the wires between them and their texts turn with them.</summary>
    public bool RotateSelection(bool clockwise = false) =>
        TurnPickedText(clockwise ? Rotation.R270 : Rotation.R90) // CR-22: a text picked on its symbol turns by itself
        || TurnSelection(clockwise ? Rotation.R270 : Rotation.R90, mirror: false);

    /// <summary>SY-12, CR-19: the selected symbols' texts go back to their default places, upright; what shows stays. One step.</summary>
    public bool ResetTextsOfSelection()
    {
        if (Sheet is not { } sheet)
        {
            return false;
        }

        var commands = SelectedSymbols
            .SelectMany(id => sheet.Symbols[id].Texts
                .Where(t => t.Value.At is not null || t.Value.Rotation != Rotation.R0)
                .Select(t => (IDocumentCommand)new SetSymbolText(sheet.Id, id, t.Key, t.Value with { At = null, Rotation = Rotation.R0 })))
            .ToList();
        return SelectedSymbols.Count > 0 && (commands.Count == 0 || Execute(new Transaction(SchematicStrings.UndoResetTexts, commands)));
    }

    /// <summary>SY-13: pin numbers on or off for the whole project, one undo step.</summary>
    public void TogglePinNumbers() => ChangeDrawing(d => d with { ShowPinNumbers = !d.ShowPinNumbers });

    /// <summary>WR-16: wire numbers on or off for the whole project, one undo step.</summary>
    public void ToggleWireNumbers() => ChangeDrawing(d => d with { ShowWireNumbers = !d.ShowWireNumbers });

    /// <summary>CR-32: the signal names (labels) drawn or not, for the whole project and its print, one undo step.</summary>
    public void ToggleSignalNames() => ChangeDrawing(d => d with { ShowSignalNames = !d.ShowSignalNames });

    /// <summary>WR-17: wires in their colours, on or off for the whole project, one undo step.</summary>
    public void ToggleWireColours() => ChangeDrawing(d => d with { ShowWireColours = !d.ShowWireColours });

    /// <summary>WR-17: CSA and colour beside the wire numbers (CR-58: which come on with them), on or off for the whole project, one undo step.</summary>
    public void ToggleWireSpecs() => ChangeDrawing(d => d with { ShowWireSpecs = !(d.ShowWireNumbers && d.ShowWireSpecs), ShowWireNumbers = true });

    private void ChangeDrawing(Func<DrawingSettings, DrawingSettings> change)
    {
        var settings = _store.Current.Settings;
        Execute(new UpdateSettings(settings with { Drawing = change(settings.Drawing) }));
    }

    /// <summary>Space with nothing else claiming it (SE-07): rotates the selection, but never while a tool or a drag is in progress -
    /// the document would change under the gesture.</summary>
    public bool RotateSelectionWhenIdle(bool clockwise = false) => _activeTool is SelectTool { IsInGesture: false } && RotateSelection(clockwise);

    /// <summary>MIRROR (SE-08): the selected symbols are mirrored across the vertical line through the centre of their bounding box.</summary>
    public bool MirrorSelection() => TurnSelection(Rotation.R0, mirror: true);

    /// <summary>DP-G3 Shift+M: the selected symbols mirrored top to bottom (a left-right mirror and a half turn, one step).</summary>
    public bool MirrorSelectionTopBottom()
    {
        if (Sheet is not { } sheet)
        {
            return false;
        }

        var symbols = SelectedSymbols.Where(id => !SymbolLock.IsLocked(sheet.Symbols[id]) && !sheet.Symbols[id].IsBox).ToList();
        if (symbols.Count == 0)
        {
            return false;
        }

        var centre = TurnCentre(sheet, symbols);
        return Execute(new Transaction(SchematicStrings.UndoMirrorTopBottom,
        [
            new TurnSymbols(SheetId, ValueList.From(symbols), centre, Rotation.R0, Mirror: true),
            new TurnSymbols(SheetId, ValueList.From(symbols), centre, Rotation.R180),
        ]));
    }

    /// <summary>COPY (SE-10): what is selected here - symbols with their devices, the wires drawn between them, texts, labels and shapes - as
    /// a clipboard; null when nothing selected can be copied.</summary>
    public SheetClipboard? CopySelection()
    {
        EnsureScene();
        return Sheet is { } sheet ? SheetClipboard.From(_store.Current, sheet, Scene, State.Selected, _gridStepMm) : null;
    }

    /// <summary>PASTE (SE-10): <paramref name="clipboard"/> follows the pointer; a click pastes it there, until Esc.</summary>
    public void UsePaste(SheetClipboard clipboard)
    {
        ArgumentNullException.ThrowIfNull(clipboard);
        UseTool(new PasteTool(clipboard, _store.Context.Parts), "PASTE", singleShot: false);
    }

    /// <summary>Pastes <paramref name="clipboard"/> at once, one copy for each of <paramref name="deltas"/> (each from where the items
    /// were copied), as one undo step (SE-11, SE-12), and selects the copies.</summary>
    public bool PasteNow(SheetClipboard clipboard, IReadOnlyList<Point2> deltas)
    {
        ArgumentNullException.ThrowIfNull(clipboard);
        ArgumentNullException.ThrowIfNull(deltas);
        var result = clipboard.Paste(_store.Current, _store.Context.Parts, SheetId, deltas);
        if (!Execute(result.Command))
        {
            return false;
        }

        State.ReplaceSelection(result.Pasted);
        return true;
    }

    /// <summary>ALIGN / DISTRIBUTE (SE-13): the selected symbols line up by their insertion points, in one step.</summary>
    public bool AlignSelection(SymbolAlignment how)
    {
        var symbols = SelectedSymbols;
        if (symbols.Count == 0 || Sheet is not { } before)
        {
            return false;
        }

        if (!Execute(new AlignSymbols(SheetId, ValueList.From(symbols), how)))
        {
            return false;
        }

        var after = _store.Current.Sheets[SheetId];
        ReportWentAuto(AlignSymbols.WiresGoingAuto(before, symbols.Where(id => before.Symbols[id].Position != after.Symbols[id].Position)));
        return true;
    }

    /// <summary>SELECTDEVICE (SE-14): every symbol on this page of the devices of the selected symbols. False when no symbol is selected.</summary>
    public bool SelectSameDevice() => SelectSymbolsLike(byPart: false);

    /// <summary>SELECTSAME (SE-14): every symbol on this page whose device has the part of a selected symbol's device.</summary>
    public bool SelectSamePart() => SelectSymbolsLike(byPart: true);

    private bool SelectSymbolsLike(bool byPart)
    {
        var chosen = SelectedSymbols;
        if (chosen.Count == 0 || Sheet is not { } sheet)
        {
            return false;
        }

        var document = _store.Current;
        object? KeyOf(SymbolInstance symbol) =>
            byPart ? (document.Devices.TryGetValue(symbol.DeviceId, out var device) ? DeviceParts.MainId(device) : null) : symbol.DeviceId;
        var keys = chosen.Select(id => KeyOf(sheet.Symbols[id])).OfType<object>().ToHashSet();
        State.ReplaceSelection(sheet.Symbols.Values.Where(s => KeyOf(s) is { } key && keys.Contains(key)).Select(s => EntityRef.Of(s.Id)));
        return true;
    }

    /// <summary>LOCK / UNLOCK (SE-16): the selected symbols cannot be moved, turned or aligned, nor taken by a window selection, one step.</summary>
    public bool LockSelection(bool locked)
    {
        var symbols = SelectedSymbols;
        if (symbols.Count == 0 || Sheet is not { } sheet)
        {
            return false;
        }

        var commands = symbols.Where(id => SymbolLock.IsLocked(sheet.Symbols[id]) != locked)
            .Select(id => (IDocumentCommand)new SetExtensionData(EntityRef.Of(id), SymbolLock.Key, locked ? "1" : null)).ToList();
        return commands.Count == 0 || Execute(new Transaction(locked ? SchematicStrings.UndoLockPosition : SchematicStrings.UndoUnlockPosition, commands));
    }

    /// <summary>Whether every selected symbol is locked (the context menu offers Unlock then, else Lock); false with none selected.</summary>
    public bool SelectionIsLocked =>
        Sheet is { } sheet && SelectedSymbols is { Count: > 0 } symbols && symbols.All(id => SymbolLock.IsLocked(sheet.Symbols[id]));

    private bool TurnSelection(Rotation by, bool mirror)
    {
        if (Sheet is not { } sheet)
        {
            return false;
        }

        var commands = new List<IDocumentCommand>();

        // CR-50: the sides of a channel box are its channels'; turning it would only lay its names over each other. CR-51: the card of one
        // channel is drawn anew with its pin the other way.
        if (SelectedSymbols.Any(id => sheet.Symbols[id].Box.Count > 1))
        {
            Message?.Invoke(this, new EditorMessage(SchematicStrings.BoxNotTurned, MessageSeverity.Warning));
            return false;
        }

        // A locked symbol (SE-16) is not turned.
        var symbols = SelectedSymbols.Where(id => !SymbolLock.IsLocked(sheet.Symbols[id])).ToList();
        foreach (var id in symbols.Where(id => sheet.Symbols[id].IsBox).ToList())
        {
            symbols.Remove(id);
            var channel = sheet.Symbols[id].Box[0];
            commands.Add(new SetBox(SheetId, id, [channel with { Side = ChannelBox.Turned(channel.Side, by, mirror) }]));
        }

        var goingAuto = 0;
        if (symbols.Count > 0)
        {
            goingAuto = TurnSymbols.WiresGoingAuto(sheet, symbols);
            commands.Add(new TurnSymbols(SheetId, ValueList.From(symbols), TurnCentre(sheet, symbols), by, mirror));
        }

        var texts = SelectedTexts;
        foreach (var textId in texts)
        {
            if (sheet.Texts.TryGetValue(textId, out var text))
            {
                var newRot = mirror ? (Rotation)((4 - (int)text.Rotation) % 4) : text.Rotation.Add(by);
                commands.Add(new UpdateText(SheetId, text with { Rotation = newRot }));
            }
        }

        var labels = SelectedLabels;
        foreach (var labelId in labels)
        {
            if (sheet.Labels.TryGetValue(labelId, out var label))
            {
                var newRot = mirror ? (Rotation)((4 - (int)label.Rotation) % 4) : label.Rotation.Add(by);
                commands.Add(new UpdateLabel(SheetId, label with { Rotation = newRot }));
            }
        }

        var graphics = SelectedWireGraphics.ToHashSet();
        var selectedWires = SelectedWires.ToHashSet();
        foreach (var (gId, g) in sheet.WireGraphics)
        {
            if (selectedWires.Contains(g.WireId) && (g.Start is OffSheetAnchor || g.End is OffSheetAnchor))
            {
                graphics.Add(gId);
            }
        }

        foreach (var gId in graphics)
        {
            if (sheet.WireGraphics.TryGetValue(gId, out var g))
            {
                var newStart = g.Start is OffSheetAnchor sAnchor
                    ? sAnchor with { Direction = TurnDirection(sAnchor.Direction, by, mirror) }
                    : g.Start;
                var newEnd = g.End is OffSheetAnchor eAnchor
                    ? eAnchor with { Direction = TurnDirection(eAnchor.Direction, by, mirror) }
                    : g.End;

                if (newStart != g.Start || newEnd != g.End)
                {
                    commands.Add(new UpdateWireGraphic(SheetId, g with
                    {
                        Start = newStart,
                        End = newEnd,
                        Routing = WireRouting.Auto,
                        Vertices = [],
                    }));
                }
            }
        }

        if (commands.Count == 0)
        {
            return false;
        }

        var ok = commands.Count == 1 ? Execute(commands[0]) : Execute(new Transaction(mirror ? "Mirror" : "Rotate", commands));
        if (ok && goingAuto > 0)
        {
            ReportWentAuto(goingAuto);
        }

        return ok;
    }

    /// <summary>
    /// The point symbols turn about - one symbol as well as several: the centre of their drawing's bounding box, so a symbol turns
    /// in place and its texts stay with it. Pins must stay on the 2.5 mm grid, so the centre is taken to the nearest point a quarter
    /// turn keeps the grid on: a grid point, or the middle of a grid square (both halves at once).
    /// </summary>
    /// <remarks>One symbol's centre is a point of its own drawing (chosen there, then placed), so it is the same point of the body
    /// whichever way the symbol is turned: four quarter turns, or two mirrors, bring it back exactly. The grid is the page's, never
    /// finer than the 2.5 mm the symbols' pins are drawn on.</remarks>
    private Point2 TurnCentre(Sheet sheet, List<SymbolInstanceId> symbols)
    {
        var step = Math.Max(_gridStepMm, DefaultGridStepMm);
        var chosen = symbols.ToHashSet();
        var bodies = Scene.Items.OfType<SymbolRefRenderItem>().Where(i => chosen.Contains(new SymbolInstanceId(i.Owner.Id))).ToList();
        if (symbols.Count == 1 && bodies.Count == 1)
        {
            var symbol = sheet.Symbols[symbols[0]];
            return symbol.ToPage(TurnPivot(symbol.ToSymbol(bodies[0].Bounds.Centre), step));
        }

        var box = bodies.Select(i => i.Bounds).Aggregate((Rect2?)null, (all, one) => all is { } known ? known.Union(one) : one);
        return box is { } b ? TurnPivot(b.Centre, step) : sheet.Symbols[symbols[0]].Position;
    }

    /// <summary>The point nearest <paramref name="centre"/> that a quarter turn or a mirror maps the grid of <paramref name="step"/>
    /// onto itself: a grid point, or the middle of a grid square.</summary>
    private static Point2 TurnPivot(Point2 centre, double step)
    {
        static double Round(double v) => Math.Round(v, MidpointRounding.AwayFromZero);
        var onGrid = new Point2(Round(centre.X / step) * step, Round(centre.Y / step) * step);
        var inSquare = new Point2((Round((centre.X / step) - 0.5) + 0.5) * step, (Round((centre.Y / step) - 0.5) + 0.5) * step);
        static double Far(Point2 a, Point2 b) => ((a.X - b.X) * (a.X - b.X)) + ((a.Y - b.Y) * (a.Y - b.Y));
        return Far(inSquare, centre) < Far(onGrid, centre) - 1e-9 ? inSquare : onGrid;
    }

    private static Direction TurnDirection(Direction dir, Rotation by, bool mirror)
    {
        if (mirror)
        {
            return dir switch
            {
                Direction.Left => Direction.Right,
                Direction.Right => Direction.Left,
                _ => dir,
            };
        }

        return by switch
        {
            Rotation.R90 => dir switch
            {
                Direction.Right => Direction.Up,
                Direction.Up => Direction.Left,
                Direction.Left => Direction.Down,
                _ => Direction.Right,
            },
            Rotation.R180 => dir switch
            {
                Direction.Right => Direction.Left,
                Direction.Left => Direction.Right,
                Direction.Up => Direction.Down,
                _ => Direction.Up,
            },
            Rotation.R270 => dir switch
            {
                Direction.Right => Direction.Down,
                Direction.Down => Direction.Left,
                Direction.Left => Direction.Up,
                _ => Direction.Right,
            },
            _ => dir,
        };
    }

    /// <summary>The selected symbols. A hidden sheet's selection is pruned with its scene, so the scene is brought up to
    /// date first: a symbol deleted while the sheet was hidden is never returned.</summary>
    public IReadOnlyList<SymbolInstanceId> SelectedSymbols
    {
        get
        {
            EnsureScene();
            return State.Selected.Where(o => o.Kind == EntityKind.Symbol).Select(o => new SymbolInstanceId(o.Id)).ToList();
        }
    }

    /// <summary>The selected wires, pruned like <see cref="SelectedSymbols"/>.</summary>
    public IReadOnlyList<WireId> SelectedWires
    {
        get
        {
            EnsureScene();
            return State.Selected.Where(o => o.Kind == EntityKind.Wire).Select(o => new WireId(o.Id)).ToList();
        }
    }

    /// <summary>The selected wire drawings.</summary>
    public IReadOnlyList<WireGraphicId> SelectedWireGraphics
    {
        get
        {
            EnsureScene();
            return State.Selected.Where(o => o.Kind == EntityKind.WireGraphic).Select(o => new WireGraphicId(o.Id)).ToList();
        }
    }

    /// <summary>The selected texts.</summary>
    public IReadOnlyList<TextNoteId> SelectedTexts
    {
        get
        {
            EnsureScene();
            return State.Selected.Where(o => o.Kind == EntityKind.Text).Select(o => new TextNoteId(o.Id)).ToList();
        }
    }

    /// <summary>The selected signal labels.</summary>
    public IReadOnlyList<SignalLabelId> SelectedLabels
    {
        get
        {
            EnsureScene();
            return State.Selected.Where(o => o.Kind == EntityKind.Label).Select(o => new SignalLabelId(o.Id)).ToList();
        }
    }

    /// <summary>The selected sheet graphics.</summary>
    public IReadOnlyList<SheetGraphicId> SelectedGraphics
    {
        get
        {
            EnsureScene();
            return State.Selected.Where(o => o.Kind == EntityKind.SheetGraphic).Select(o => new SheetGraphicId(o.Id)).ToList();
        }
    }

    /// <summary>
    /// DELETE (CR-06: deleting on a page deletes for real): removes the selected symbols with the wires drawn to them, and
    /// deletes a device whose last symbol goes - with all its wires, nothing is left behind. With
    /// <paramref name="withDevices"/> the devices of the selected symbols are deleted even when they have other symbols.
    /// The selected wires, labels and texts go too; one undo step.
    /// </summary>
    public bool DeleteSelection(bool withDevices)
    {
        var symbols = SelectedSymbols;
        var wires = SelectedWires.ToHashSet();
        if (Sheet is not { } sheet)
        {
            return false;
        }

        foreach (var gId in SelectedWireGraphics)
        {
            if (sheet.WireGraphics.TryGetValue(gId, out var g))
            {
                wires.Add(g.WireId);
            }
        }

        var labels = State.Selected.Where(o => o.Kind == EntityKind.Label).Select(o => new SignalLabelId(o.Id)).Where(sheet.Labels.ContainsKey).ToList();
        var texts = State.Selected.Where(o => o.Kind == EntityKind.Text).Select(o => new TextNoteId(o.Id)).Where(sheet.Texts.ContainsKey).ToList();
        var shapes = SelectedGraphics.Where(sheet.Graphics.ContainsKey).ToList();
        if (symbols.Count == 0 && wires.Count == 0 && labels.Count == 0 && texts.Count == 0 && shapes.Count == 0)
        {
            return false;
        }

        var commands = new List<IDocumentCommand>();
        commands.AddRange(labels.Select(l => new RemoveLabel(SheetId, l)));
        commands.AddRange(texts.Select(t => new RemoveText(SheetId, t)));
        commands.AddRange(shapes.Select(g => new RemoveSheetGraphic(SheetId, g))); // CR-32: lines, rectangles, ellipses, polylines
        var devices = symbols.Select(s => sheet.Symbols[s].DeviceId).Distinct().ToList();
        var removed = symbols.ToHashSet();
        var stillDrawn = _store.Current.Sheets.Values.SelectMany(s => s.Symbols.Values).Where(v => !removed.Contains(v.Id)).Select(v => v.DeviceId).ToHashSet();
        var deleted = devices.Where(d => withDevices || !stillDrawn.Contains(d)).ToHashSet();
        commands.AddRange(deleted.Select(d => new DeleteDevice(d)));

        // The other symbols leave the page with the wires drawn to them; DeleteDevice already takes its own symbols and wires.
        var kept = symbols.Where(s => !deleted.Contains(sheet.Symbols[s].DeviceId)).ToList();
        commands.AddRange(kept.Select(s => new RemoveSymbol(SheetId, s)));
        var doomed = wires.ToHashSet();
        doomed.UnionWith(WiresDrawnTo(sheet, kept));
        var cascaded = _store.Current.Wires.Values.Where(w => deleted.Contains(w.A.Device) || deleted.Contains(w.B.Device)).Select(w => w.Id).ToHashSet();
        commands.AddRange(doomed.Where(w => !cascaded.Contains(w) && _store.Current.Wires.ContainsKey(w)).Select(w => new DeleteWire(w)));

        // CR-32: a wire whose last label goes loses its signal name - no name is kept that the drawing does not show.
        doomed.UnionWith(cascaded);
        commands.AddRange(SignalNames.AfterLabelsRemoved(_store.Current, labels, doomed));

        var ok = Execute(new Transaction(SchematicStrings.UndoDelete, commands));
        if (ok)
        {
            State.ClearSelection();
        }

        return ok;
    }

    /// <summary>The wires drawn on this page to one of <paramref name="symbols"/>: they leave with it (CR-06).</summary>
    private static HashSet<WireId> WiresDrawnTo(Sheet sheet, IReadOnlyCollection<SymbolInstanceId> symbols)
    {
        var removed = symbols.ToHashSet();
        bool OnRemoved(GraphicAnchor anchor) => anchor is PinGraphicAnchor pin && removed.Contains(pin.Symbol);
        return sheet.WireGraphics.Values.Where(g => OnRemoved(g.Start) || OnRemoved(g.End)).Select(g => g.WireId).ToHashSet();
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
            Message?.Invoke(this, new EditorMessage(SchematicStrings.Said("OFFSHEET", SchematicStrings.MsgStartWireOnPin), MessageSeverity.Warning));
            return false;
        }

        var (at, direction) = OffSheetPoint();
        var context = NewContext();
        wire.FinishOffSheet(context, otherEnd, at, direction);
        ApplyCommands(context);
        return context.Commands.Count > 0;
    }

    /// <summary>
    /// OFFSHEET without an other end (docs/07-ui-ux.md section 6, step 1): breaks the wire being drawn off-sheet at the
    /// pointer, toward the nearer sheet edge, and returns it as pending - nothing is committed until its other pin is
    /// picked on another sheet (<see cref="ContinuePendingWire"/>). Null (and a message) when no wire is being drawn.
    /// </summary>
    public PendingOffSheetWire? BreakWireOffSheet()
    {
        if (_activeTool is not WireTool { IsRouting: true } wire)
        {
            Message?.Invoke(this, new EditorMessage(SchematicStrings.Said("OFFSHEET", SchematicStrings.MsgStartWireOnPin), MessageSeverity.Warning));
            return null;
        }

        var (at, direction) = OffSheetPoint();
        return wire.BreakOffSheet(NewContext(), at, direction);
    }

    /// <summary>Step 2: this sheet's next pin click completes <paramref name="pending"/> (an earlier click on empty space places this sheet's arrow).</summary>
    public void ContinuePendingWire(PendingOffSheetWire pending)
    {
        ArgumentNullException.ThrowIfNull(pending);
        LeaveZoomWindow();
        if (_activeTool is ContinueOffSheetWireTool { IsComplete: false } current)
        {
            if (current.Pending == pending)
            {
                return; // already waiting for it (the tab was re-activated)
            }

            _activeTool = NewSelectTool(); // replaced, not cancelled: no PendingWireEnded
        }

        UseTool(
            new ContinueOffSheetWireTool(pending, (a, b) => _wireDefaults.Create(_store.Current, _store.Context.Parts, a, b), WireGraphicId.New),
            "WIRE",
            singleShot: false);
    }

    /// <summary>The pending wire ended elsewhere (completed on another sheet): stop waiting for it here, silently.</summary>
    public void DropPendingWire()
    {
        LeaveZoomWindow();
        if (_activeTool is ContinueOffSheetWireTool)
        {
            _activeTool = NewSelectTool();
            State.EmphasizeFreePins = false;
            ActiveToolName = "SELECT";
            State.ToolPreview = null;
        }
    }

    /// <summary>An off-sheet wire ended elsewhere: stop waiting for it here, silently.</summary>
    public void DropOffSheetWire()
    {
        LeaveZoomWindow();
        if (_activeTool is OffSheetWireTool)
        {
            _activeTool = NewSelectTool();
            State.EmphasizeFreePins = false;
            ActiveToolName = "SELECT";
            State.ToolPreviews = null;
            State.ToolPreview = null;
        }
    }

    /// <summary>The pin the wire being drawn starts on (WIRE routing), or null.</summary>
    public PinRef? RoutingStartPin => (_activeTool as WireTool)?.StartPin;

    public bool IsContinuingPendingWire => _activeTool is ContinueOffSheetWireTool { IsComplete: false };

    private (Point2 At, Direction Direction) OffSheetPoint()
    {
        var at = State.Snap?.WorldPoint ?? _lastPointer;
        return (at, PlotFrame is { } frame && at.X < frame.Format.WidthMm / 2 ? Direction.Left : Direction.Right);
    }

    /// <summary>Whether the item a click at <paramref name="worldPoint"/> would pick (the select tool's own hit test) is
    /// already selected - a right-click there keeps the selection (docs/ui SH-28).</summary>
    public bool IsSelectedAt(Point2 worldPoint) =>
        SelectTool.HitTest(Scene, worldPoint, State.Viewport.Zoom, State.IsSelectable) is { } hit && State.Selected.Contains(hit.Owner);

    /// <summary>The canvas now knows its size: a page that has no view yet opens fit to the page (CV-02).</summary>
    public void CanvasSized()
    {
        if (_fitOnFirstSize)
        {
            FitPage();
            _fitOnFirstSize = false;
        }
    }

    /// <summary>ZOOM P: the whole page in view; asked again with the view untouched, back to the view before (CV-02).</summary>
    public void ZoomToPage()
    {
        _fitOnFirstSize = false;
        if (_pageFit == State.Viewport && _beforePageFit is { } previous)
        {
            State.Viewport = previous;
            _pageFit = null;
            _beforePageFit = null;
            return;
        }

        _beforePageFit = State.Viewport;
        FitPage();
        _pageFit = State.Viewport;
    }

    /// <summary>ZOOM E: everything drawn in view; an empty page fits the page (CV-02).</summary>
    public void ZoomToContent()
    {
        _fitOnFirstSize = false;
        if (Scene.Items.Count == 0)
        {
            FitPage();
            return;
        }

        State.Viewport = State.Viewport.FitToRect(Scene.Items.Select(i => i.Bounds).Aggregate((a, b) => a.Union(b)), MarginFraction);
    }

    /// <summary>ZOOM 1: real size on screen, around the view's centre (CV-02).</summary>
    public void ZoomToFullSize()
    {
        _fitOnFirstSize = false;
        State.Viewport = State.Viewport with { Zoom = Viewport.FullSizeZoom };
    }

    /// <summary>ZOOM I / ZOOM O: one wheel step around the view's centre (CV-01).</summary>
    public void ZoomStep(bool closer)
    {
        _fitOnFirstSize = false;
        var zoom = State.Viewport.Zoom * (closer ? ZoomStepFactor : 1 / ZoomStepFactor);
        State.Viewport = State.Viewport with { Zoom = Math.Clamp(zoom, Viewport.MinZoom, Viewport.MaxZoom) };
    }

    /// <summary>ZOOM W: the next drag is a rectangle to zoom into; the running tool waits, and carries on after it.</summary>
    public void UseZoomWindow()
    {
        if (_activeTool is ZoomWindowTool)
        {
            return;
        }

        HideGhost();
        _beforeZoomWindow = (_activeTool, ActiveToolName, _singleShot);
        _activeTool = new ZoomWindowTool(window =>
        {
            _fitOnFirstSize = false;
            State.Viewport = State.Viewport.FitToRect(window, MarginFraction);
            EndZoomWindow();
        });
        ActiveToolName = "ZOOM W"; // the ribbon presses Zoom window only, not every Zoom item
    }

    /// <summary>Whatever ends or replaces the running tool must reach the tool waiting behind a zoom window, not the window.</summary>
    private void LeaveZoomWindow()
    {
        if (_activeTool is ZoomWindowTool)
        {
            EndZoomWindow();
        }
    }

    private void EndZoomWindow()
    {
        _activeTool.Cancel(SceneFreeContext());
        var (tool, name, singleShot) = _beforeZoomWindow ?? (NewSelectTool(), "SELECT", false);
        _beforeZoomWindow = null;
        ApplyOrtho(tool); // the mode may have changed while it waited
        _activeTool = tool;
        ActiveToolName = name;
        _singleShot = singleShot;
    }

    /// <summary>The step of this page's grid, in millimetres (SR-HOME-20, CV-04). Kept with the view until pages hold it (PG-04).</summary>
    public double GridStepMm
    {
        get => _gridStepMm;
        set
        {
            if (value is >= MinGridStepMm and <= MaxGridStepMm && SetProperty(ref _gridStepMm, value))
            {
                NewSnapEngine(_snapEngine.SnapToGrid, _snapEngine.SnapToObjects);
                OnPropertyChanged(nameof(ShownGridStepMm));
                GridStepChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    /// <summary>Whether DRC issue markers are drawn (SR-CHECK-03, SR-VIEW-11).</summary>
    public bool ShowMarkers
    {
        get => _showMarkers;
        set => SetProperty(ref _showMarkers, value);
    }

    /// <summary>Whether the grid is drawn, whatever the snapping (SR-VIEW-10, CV-04).</summary>
    public bool ShowGrid
    {
        get => _showGrid;
        set
        {
            if (SetProperty(ref _showGrid, value))
            {
                OnPropertyChanged(nameof(ShownGridStepMm));
            }
        }
    }

    /// <summary>What the canvas draws: the grid's step, or null when it is hidden.</summary>
    public double? ShownGridStepMm => ShowGrid ? GridStepMm : null;

    public event EventHandler? GridStepChanged;

    /// <summary>The cursor the running tool shows (CV-06).</summary>
    public PageCursor CursorKind => _activeTool switch
    {
        SelectTool { MoveDelta: not null } or SelectTool { IsOverHandle: true } => PageCursor.Move,
        SelectTool { IsDrawingWire: true } => PageCursor.Wire,
        SelectTool => State.Hover is { } hover && SheetMove.IsMovable(hover) ? PageCursor.Move : PageCursor.Select,
        MoveTool => PageCursor.Move,
        WireTool or ContinueOffSheetWireTool => PageCursor.Wire,
        _ => PageCursor.Place,
    };

    /// <summary>The status bar's cursor field (CV-07): the snapped position; during a move also how far a release would
    /// move it, while drawing a wire the length of the segment since the last click (both of its legs).</summary>
    public string CursorStatus(Point2 worldPoint)
    {
        var at = State.Snap?.WorldPoint ?? worldPoint;
        var position = PageDocumentKind.CursorText(at);
        if (_activeTool is MoveTool move)
        {
            return move.DeltaTo(at) is { } delta ? $"{position}  {PageDocumentKind.DeltaText(delta)}" : position;
        }

        if (_activeTool is SelectTool { MoveDelta: { } moved })
        {
            return $"{position}  {PageDocumentKind.DeltaText(moved)}";
        }

        if (State.ToolPreview is not { Count: >= 2 } preview)
        {
            return position;
        }

        Point2? from = _activeTool switch
        {
            WireTool wire => wire.SegmentStart,
            ContinueOffSheetWireTool => preview[0],
            _ => null,
        };
        if (from is not { } start)
        {
            return position;
        }

        var length = Math.Abs(preview[^1].X - start.X) + Math.Abs(preview[^1].Y - start.Y); // routed: only horizontal and vertical legs
        return string.Create(CultureInfo.InvariantCulture, $"{position}  L {length:0.0} mm");
    }

    /// <summary>The pin under the pointer, by the rule a click uses; SNAP off or Alt held does not hide it (SY-03, CV-11).</summary>
    public PinHit? PinAt(Point2 worldPoint) => PinHitTest.Nearest(NewContext(), worldPoint);

    /// <summary>What a tooltip says about the thing under the pointer (CV-11); null over empty paper.</summary>
    public string? TooltipAt(Point2 worldPoint)
    {
        var document = _store.Current;
        if (Sheet is not { } sheet)
        {
            return null;
        }

        if (PinAt(worldPoint) is { } pin)
        {
            var text = PageTooltip.OfPin(document, _store.Context, pin.DevicePin.Device, pin.Pin);
            var notDrawn = pin.Connected && Scene.ItemsOf(EntityRef.Of(pin.Symbol)).OfType<PinMarkerRenderItem>().Any(m => m.Pin == pin.Pin && !m.DrawnHere);
            return notDrawn ? $"{text}{Environment.NewLine}{SchematicStrings.PinWiredNotDrawn}" : text; // DP-G3: the grey ring
        }

        return SelectTool.HitTest(Scene, worldPoint, State.Viewport.Zoom, State.IsSelectable)?.Owner switch
        {
            { Kind: EntityKind.Symbol } symbol => PageTooltip.OfSymbol(document, _store.Context, sheet, new SymbolInstanceId(symbol.Id)),
            { Kind: EntityKind.Wire } wire => PageTooltip.OfWire(document, new WireId(wire.Id)),
            { Kind: EntityKind.WireGraphic } drawing => PageTooltip.OfWireDrawing(document, sheet, Scene, new WireGraphicId(drawing.Id)),
            _ => null,
        };
    }

    /// <summary>What the pointer snaps to, for the status bar (SC-STAT-02); null when nothing.</summary>
    public string? SnapText => State.Snap switch
    {
        { Kind: SnapKind.Pin, Owner: { } owner, Pin: { } pin } => $"⌖ {SchematicStrings.SnapPin} {PinNameOf(owner, pin)}",
        { Kind: SnapKind.Endpoint, Owner: { } owner } => $"⌖ {SchematicStrings.SnapWireEnd} {WireNumberOf(owner)}",
        { Kind: SnapKind.OnSegment, Owner: { } owner } => $"⌖ {SchematicStrings.SnapOnWire} {WireNumberOf(owner)}",
        { Kind: SnapKind.Grid } => $"⌖ {SchematicStrings.SnapGrid}",
        _ => null,
    };

    private string PinNameOf(EntityRef symbol, LocalPinRef pin)
    {
        var sheet = _store.Current.Sheets.GetValueOrDefault(SheetId);
        var device = sheet is not null && sheet.Symbols.TryGetValue(new SymbolInstanceId(symbol.Id), out var instance)
            ? _store.Current.Devices.GetValueOrDefault(instance.DeviceId)
            : null;
        return $"{device?.Tag}.{pin.Port}.{pin.Pin}";
    }

    private string WireNumberOf(EntityRef wire) =>
        _store.Current.Wires.GetValueOrDefault(new WireId(wire.Id))?.Number ?? string.Empty;

    private void NewSnapEngine(bool snapToGrid, bool snapToObjects) =>
        _snapEngine = new SnapEngine
        {
            GridSpacingMm = _gridStepMm,
            SnapToGrid = snapToGrid,
            SnapToObjects = snapToObjects,
            SnapToPins = _settings?.SnapPin ?? true,
            SnapToEndpoints = _settings?.SnapEndpoint ?? true,
            SnapToSegments = _settings?.SnapSegment ?? true,
            ToleranceScreenPx = _settings?.SnapRadiusPx ?? 8,
        };

    /// <summary>The view as text, for the next time the project opens (CV-14); null while the page still waits for its
    /// first fit: it has no view of its own yet, and remembering the default would keep it from ever being fit.</summary>
    public string? ViewState
    {
        get => _fitOnFirstSize ? null : string.Create(CultureInfo.InvariantCulture, $"{State.Viewport.Center.X} {State.Viewport.Center.Y} {State.Viewport.Zoom} {GridStepMm}");
        set
        {
            var parts = (value ?? string.Empty).Split(' ');
            if (parts.Length is 3 or 4
                && double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var x) && double.IsFinite(x)
                && double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var y) && double.IsFinite(y)
                && double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var zoom) && double.IsFinite(zoom) && zoom > 0)
            {
                _fitOnFirstSize = false;
                State.Viewport = State.Viewport with { Center = new Point2(x, y), Zoom = Math.Clamp(zoom, Viewport.MinZoom, Viewport.MaxZoom) };
                if (parts.Length == 4 && double.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var step))
                {
                    GridStepMm = step;
                }
            }
        }
    }

    private void FitPage()
    {
        if (PlotFrame is { } frame)
        {
            State.Viewport = State.Viewport.FitToRect(new Rect2(0, 0, frame.Format.WidthMm, frame.Format.HeightMm), MarginFraction / 2);
        }
    }

    /// <summary>
    /// Centres the view on what is selected here (e.g. a DRC issue's subject), zooming so it fills about half the
    /// canvas but never beyond a readable range. Returns false when nothing selected is drawn on this sheet.
    /// </summary>
    public bool ZoomToSelection()
    {
        var bounds = Scene.Items.Where(i => State.Selected.Contains(i.Owner)).Select(i => i.Bounds).ToList();
        if (bounds.Count == 0)
        {
            return false;
        }

        _fitOnFirstSize = false;
        var box = bounds.Aggregate((a, b) => a.Union(b));
        var viewport = State.Viewport;
        var zoom = Math.Min(viewport.ScreenWidth / Math.Max(box.Width, 1), viewport.ScreenHeight / Math.Max(box.Height, 1)) * 0.5;
        State.Viewport = viewport with
        {
            Center = new Point2((box.MinX + box.MaxX) / 2, (box.MinY + box.MaxY) / 2),
            Zoom = Math.Clamp(zoom, 0.5, 8),
        };
        return true;
    }

    /// <summary>Centres the viewport at the specified world coordinates, optionally adjusting zoom.</summary>
    public void CenterAt(Point2 point, double? zoom = null)
    {
        _fitOnFirstSize = false;
        var current = State.Viewport;
        State.Viewport = current with
        {
            Center = point,
            Zoom = zoom is { } z ? Math.Clamp(z, Viewport.MinZoom, Viewport.MaxZoom) : current.Zoom,
        };
    }

    /// <summary>Selects the specified entity on this sheet.</summary>
    public void Select(EntityRef entity)
    {
        State.ReplaceSelection([entity]);
    }

    /// <summary>
    /// XR-05: Returns the cross-reference render item near the given world point (either directly hit or associated with a hit off-sheet marker), or null.
    /// </summary>
    public CrossReferenceRenderItem? CrossReferenceAt(Point2 worldPoint)
    {
        var radius = Math.Max(1.0, 4.0 / State.Viewport.Zoom);
        var probe = new Rect2(worldPoint.X - radius, worldPoint.Y - radius, worldPoint.X + radius, worldPoint.Y + radius);
        foreach (var item in Scene.Index.Query(probe))
        {
            if (item is CrossReferenceRenderItem xref && xref.Bounds.Intersects(probe))
            {
                return xref;
            }

            if (item is OffSheetMarkerRenderItem marker && marker.Bounds.Intersects(probe))
            {
                var related = Scene.ItemsOf(marker.Owner).OfType<CrossReferenceRenderItem>().FirstOrDefault();
                if (related is not null)
                {
                    return related;
                }
            }
        }

        return null;
    }

    /// <summary>Runs a command produced outside a pointer gesture (e.g. a typed command); reports a rejection.</summary>
    public bool Execute(IDocumentCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        var before = _store.Current;
        var done = Report(command, _store.Execute(command));
        if (done)
        {
            ReportRemovedDrawings(before, command);
        }

        return done;
    }

    /// <summary>DP-G3: a wire end moved to another pin takes the wire's drawings at the old pin with it; those on other
    /// pages are said, never dropped silently.</summary>
    private void ReportRemovedDrawings(ProjectDocument before, IDocumentCommand command)
    {
        var reconnected = (command is Transaction transaction ? transaction.Commands : [command]).OfType<ReconnectWireEnd>().Select(r => r.WireId).ToHashSet();
        if (reconnected.Count == 0)
        {
            return;
        }

        var after = _store.Current;
        foreach (var sheet in before.Sheets.Values.Where(s => s.Id != SheetId).OrderBy(s => s.Number))
        {
            foreach (var gone in sheet.WireGraphics.Values.Where(g => reconnected.Contains(g.WireId) && after.Sheets.TryGetValue(sheet.Id, out var now) && !now.WireGraphics.ContainsKey(g.Id)))
            {
                var number = after.Wires.GetValueOrDefault(gone.WireId)?.Number ?? "?";
                Message?.Invoke(this, new EditorMessage(SchematicStrings.Format(SchematicStrings.WireDrawingRemoved, number, sheet.Number), MessageSeverity.Warning));
            }
        }
    }

    private bool Report(IDocumentCommand command, CommandResult result)
    {
        if (!result.Succeeded)
        {
            Message?.Invoke(this, new EditorMessage(SchematicStrings.Said(command.Description, string.Join("; ", result.Errors.Select(e => e.Message))), MessageSeverity.Error));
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
        _wireOptions?.Dispose();
        _store.DocumentChanged -= OnDocumentChanged;
        State.Changed -= OnStateChanged;
        if (_selection is not null)
        {
            _selection.Changed -= OnSharedSelectionChanged;
        }
    }

    /// <summary>
    /// The canvas's own selection changed (a click, a window, Esc, a prune): publish it by entity id - the picked
    /// symbols and their devices, the picked wires, and this sheet. <see cref="InteractionState.Changed"/> also
    /// fires for hover/snap/viewport, so only a different selected set is published.
    /// </summary>
    private void OnStateChanged()
    {
        if (_selection is null || Sheet is not { } sheet || State.Selected.SetEquals(_publishedSelection))
        {
            return;
        }

        State.RingedPins = []; // a highlighted net's pins lose their rings with the selection (DP-G3)

        _publishedSelection = [.. State.Selected];
        var symbols = State.Selected.Where(o => o.Kind == EntityKind.Symbol).Select(o => new SymbolInstanceId(o.Id)).ToImmutableHashSet();
        _selection.SelectEntities(
            new SelectionTarget
            {
                Symbols = symbols,
                Devices = symbols.Where(sheet.Symbols.ContainsKey).Select(s => sheet.Symbols[s].DeviceId).ToImmutableHashSet(),
                Wires = State.Selected.Where(o => o.Kind == EntityKind.Wire).Select(o => new WireId(o.Id)).ToImmutableHashSet(),
                Sheet = SheetId,
                Entities = State.Selected.Where(IsPageItem).ToImmutableHashSet(),
            },
            origin: this);
    }

    private void OnSharedSelectionChanged(object? sender, EventArgs e)
    {
        if (_selection is { } selection && !ReferenceEquals(selection.ChangeOrigin, this))
        {
            Mirror(selection);
        }
    }

    /// <summary>What only a page draws, published by reference: it has no typed set in the shared selection.</summary>
    private static bool IsPageItem(EntityRef item) => item.Kind is EntityKind.Label or EntityKind.Text or EntityKind.WireGraphic or EntityKind.SheetGraphic;

    private static bool IsOn(Sheet sheet, EntityRef item) => item.Kind switch
    {
        EntityKind.Label => sheet.Labels.ContainsKey(new SignalLabelId(item.Id)),
        EntityKind.Text => sheet.Texts.ContainsKey(new TextNoteId(item.Id)),
        EntityKind.SheetGraphic => sheet.Graphics.ContainsKey(new SheetGraphicId(item.Id)),
        _ => sheet.WireGraphics.ContainsKey(new WireGraphicId(item.Id)),
    };

    /// <summary>Highlights another view's selection here: every symbol of a selected device, and every selected wire drawn on this sheet.</summary>
    private void Mirror(IUiSelection selection)
    {
        if (Sheet is not { } sheet)
        {
            return;
        }

        var owners = sheet.Symbols.Values
            .Where(s => selection.Devices.Contains(s.DeviceId) || selection.Symbols.Contains(s.Id))
            .Select(s => EntityRef.Of(s.Id))
            .Concat(sheet.WireGraphics.Values.Where(g => selection.Wires.Contains(g.WireId)).Select(g => EntityRef.Of(g.WireId)))
            .Concat(selection.Entities.Where(e => IsPageItem(e) && IsOn(sheet, e)))
            .ToHashSet();
        _publishedSelection = owners;
        if (!State.Selected.SetEquals(owners))
        {
            State.ReplaceSelection(owners);
        }
    }

    private bool RunOnSelectedSymbols(Func<ValueList<SymbolInstanceId>, IDocumentCommand> command)
    {
        var symbols = SelectedSymbols;
        return symbols.Count > 0 && Execute(command(ValueList.From(symbols)));
    }

    private void UseTool(ITool tool, string name, bool singleShot, string? command = null)
    {
        LeaveZoomWindow();
        if (!ReferenceEquals(_activeTool, tool))
        {
            _activeTool.Cancel(NewContext());
        }

        if (_activeTool is ContinueOffSheetWireTool { IsComplete: false })
        {
            _activeTool = tool; // before raising: a handler may ask this editor about its tool
            PendingWireEnded?.Invoke(this, false);
        }

        if (_activeTool is OffSheetWireTool { IsInProgress: true } && !ReferenceEquals(_activeTool, tool))
        {
            OffSheetWireEnded?.Invoke(this, false);
        }

        ApplyOrtho(tool);
        DropPointQuestions();
        PlacementOptions = null;
        WireOptions = null;
        _symbolSession = null; // the symbol-first placing that follows sets its own after this
        _pieces = null; // so do the pieces of a part
        _activeTool = tool;
        State.EmphasizeFreePins = tool is WireTool or ContinueOffSheetWireTool or OffSheetWireTool;
        _singleShot = singleShot;
        ActiveToolName = name;
        ToolCommand = command ?? CommandOfTool(name);
        if (!ReferenceEquals(_activeTool, tool))
        {
            State.ToolPreview = null;
            State.Ghost = null;
        }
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
            case SelectTool select:
                select.Ortho = _ortho;
                break;
        }
    }

    private void Dispatch(Point2 worldPoint, ToolModifiers modifiers, Action<ITool, ToolContext> action)
    {
        if (IsRemoved)
        {
            return;
        }

        _lastPointer = worldPoint;
        // A drag snaps what it holds to the grid, not the pointer: no marker to follow.
        var dragging = SnapsWhatItHolds;
        var free = dragging || modifiers.HasFlag(ToolModifiers.Alt);
        State.Snap = free ? null : _activeTool is PlaceSymbolTool ? _snapEngine.SnapToGridOnly(worldPoint) : _snapEngine.Snap(worldPoint, State.Viewport, Scene);
        // One pick per move: the hover highlight, and the box of the text a press would drag (only while the select tool is idle).
        var hit = dragging || !HoverHighlight ? null : SelectTool.HitTest(Scene, worldPoint, State.Viewport.Zoom, State.IsSelectable);
        State.Hover = hit?.Owner;
        State.HoverText = _activeTool is SelectTool { IsInGesture: false } ? SelectTool.DraggableText(hit, worldPoint, State.Viewport.Zoom)?.Bounds : null;
        var context = NewContext(modifiers);
        State.HoverPin = dragging ? null : PinHitTest.Nearest(context, worldPoint)?.Position;
        action(_activeTool, context);
        if (_activeTool is PlaceSymbolTool)
        {
            ShowFacingPreview(); // DP-05
        }

        if (SnapsWhatItHolds)
        {
            // This event began the drag: its markers go with it.
            State.Snap = null;
            State.Hover = null;
            State.HoverPin = null;
            State.HoverText = null;
        }

        ApplyCommands(context);
    }

    private bool SnapsWhatItHolds => _activeTool is SelectTool { MoveDelta: not null } or SelectTool { IsDraggingSegment: true };

    private void ApplyCommands(ToolContext context)
    {
        if (context.Commands.Count == 0)
        {
            return;
        }

        var symbolsBefore = Sheet?.Symbols.Keys.ToHashSet() ?? [];
        var chainedFrom = _chainedFrom; // DP-07: good for the one wire that starts there
        _chainedFrom = null;
        var allSucceeded = true;
        foreach (var emitted in context.Commands)
        {
            var command = GroundPlacement.Expand(_store.Current, _store.Context.Parts, emitted);
            if (_wireDefaults.SecondWire != SecondWireMode.Allow && command is Transaction transaction && FindSecondWire(transaction) is { } pending
                && pending.Pin != chainedFrom
                && (_wireDefaults.SecondWire == SecondWireMode.Splice || SecondWireQuestion is not null))
            {
                if (_wireDefaults.SecondWire == SecondWireMode.Splice)
                {
                    allSucceeded &= SpliceIntoExistingWire(pending);
                    continue;
                }

                DropPointQuestions();
                _pendingSecondWire = pending;
                allSucceeded = false;
                SecondWireQuestion?.Invoke(this, SchematicStrings.Format(SchematicStrings.PromptSecondWire, PinLabel(pending.Pin), pending.Existing.Number));
                continue;
            }

            if (_wireDefaults.SecondWire != SecondWireMode.Allow && SecondWireQuestion is not null && command is Transaction moving
                && moving.Commands.OfType<ReconnectWireEnd>().FirstOrDefault() is { } reconnect
                && _store.Current.Wires.Values.FirstOrDefault(w => w.Id != reconnect.WireId && (w.A == reconnect.Pin || w.B == reconnect.Pin)) is { } taken)
            {
                DropSecondWireQuestion();
                _pendingReconnect = (moving, context.WiresWentAuto);
                allSucceeded = false;
                SecondWireQuestion.Invoke(this, SchematicStrings.Format(SchematicStrings.ReconnectSecondWire, PinLabel(reconnect.Pin), taken.Number));
                continue;
            }

            allSucceeded &= Execute(command);
        }

        if (allSucceeded)
        {
            ReportWentAuto(context.WiresWentAuto);
        }

        if (_activeTool is ContinueOffSheetWireTool { IsComplete: true })
        {
            // A rejected wire ends the wait too: the tool has emitted its one transaction and takes no further click.
            UseWire();
            PendingWireEnded?.Invoke(this, allSucceeded);
            return;
        }

        if (_activeTool is OffSheetWireTool { IsComplete: true })
        {
            UseSelect();
            OffSheetWireEnded?.Invoke(this, allSucceeded);
            return;
        }

        if (allSucceeded && _activeTool is WireTool && !_wireDefaults.Continuous)
        {
            UseSelect();
            return;
        }

        if (allSucceeded && _activeTool is WireTool { IsRouting: false } chained && (_settings?.WireChain ?? false)
            && context.Commands.OfType<Transaction>().SelectMany(t => t.Commands).OfType<AddWireGraphic>().LastOrDefault() is { Graphic.End: PinGraphicAnchor endPin })
        {
            ChainFrom(chained, endPin); // DP-07: the next wire starts where this one ended
        }
        else if (chainedFrom is not null && _activeTool is WireTool { IsRouting: true })
        {
            _chainedFrom = chainedFrom; // the chained wire is still being drawn
        }

        if (allSucceeded && _activeTool is PasteTool paste && paste.TakePasted() is { } pasted)
        {
            State.ReplaceSelection(pasted); // what was pasted is selected, ready to be moved or turned
        }

        if (allSucceeded && _activeTool is PlaceSymbolTool placed)
        {
            // DP-04 / DP-05: the symbol just placed goes into a wire it sits on, or wires to the pins it faces - same step.
            if (_store.Current.Sheets.TryGetValue(SheetId, out var after))
            {
                foreach (var added in after.Symbols.Keys.Where(id => !symbolsBefore.Contains(id)).ToList())
                {
                    AfterPlaced(added, context.Modifiers.HasFlag(ToolModifiers.Alt));
                    LastPlacedSymbol = added;
                }
            }

            DevicePlaced?.Invoke(this, placed.Placing is null ? placed.DeviceId : _deviceFromPart);
            AfterSymbolClick();
            AfterPieceClick(placed.Variant);
        }

        if (allSucceeded && _singleShot)
        {
            UseSelect();
        }
    }

    /// <summary>
    /// The answer to <see cref="SecondWireQuestion"/> (docs/07-ui-ux.md section 5, "Second wire on a pin"):
    /// S = insert a splice into the existing wire next to the pin and land the new wire on its third pin;
    /// C = drop the new wire; anything else (default A) = allow both wires on the pin (DRC warns, CONN002).
    /// </summary>
    public void AnswerSecondWire(string answer)
    {
        ArgumentNullException.ThrowIfNull(answer);
        if (_pendingReconnect is { } reconnect)
        {
            _pendingReconnect = null;
            if (answer.Trim().StartsWith('C') || answer.Trim().StartsWith('c'))
            {
                Message?.Invoke(this, new EditorMessage(SchematicStrings.WireCancelled, MessageSeverity.Info));
            }
            else if (Execute(reconnect.Command))
            {
                ReportWentAuto(reconnect.WentAuto);
            }

            return;
        }

        if (_pendingSplice is { } splice)
        {
            _pendingSplice = null;
            AnswerSplice(splice, answer);
            return;
        }

        if (_pendingSecondWire is not { } pending)
        {
            return;
        }

        _pendingSecondWire = null;
        var choice = answer.Trim().ToUpperInvariant();
        if (choice.StartsWith('C'))
        {
            Message?.Invoke(this, new EditorMessage(SchematicStrings.WireCancelled, MessageSeverity.Info));
        }
        else if (choice.StartsWith('S') ? SpliceIntoExistingWire(pending) : Execute(pending.Command))
        {
            // CR-55: asked once; the same answer holds until the wire tool's option says otherwise.
            _wireDefaults.SecondWire = choice.StartsWith('S') ? SecondWireMode.Splice : SecondWireMode.Allow;
            Message?.Invoke(this, new EditorMessage(
                SchematicStrings.Format(SchematicStrings.SecondWireRemembered, choice.StartsWith('S') ? SchematicStrings.ToolOptionSplice : SchematicStrings.ToolOptionAllow), MessageSeverity.Info));

            // The wire went in only now: not Continuous, the tool ends with it, as it does with no question asked.
            if (_activeTool is WireTool { IsRouting: false } && !_wireDefaults.Continuous)
            {
                UseSelect();
            }
        }
    }

    /// <summary>WR-14: a click on a drawn wire, not on a pin, with the wire tool running offers a splice there. True when it asked.</summary>
    private bool AskToSplice(Point2 worldPoint)
    {
        if (SecondWireQuestion is null || _activeTool is not WireTool || PinAt(worldPoint) is not null
            || WireHitTest.Nearest(Scene, worldPoint, State.Viewport) is not { } hit)
        {
            return false;
        }

        DropSecondWireQuestion();
        _pendingSplice = new PendingSplice(hit.Wire, hit.PointOnWire);
        SecondWireQuestion.Invoke(this, SchematicStrings.WireInsertSplice);
        return true;
    }

    /// <summary>Yes: the splice goes in, one step, and the wire being drawn runs to its free third pin, or a new one starts there. No: the click counts as a click on paper.</summary>
    private void AnswerSplice(PendingSplice pending, string answer)
    {
        if (answer.Trim().StartsWith('N') || answer.Trim().StartsWith('n'))
        {
            Dispatch(pending.At, ToolModifiers.None, (tool, context) => tool.PointerDown(context, pending.At));
            return;
        }

        var built = InsertSpliceTool.Build(_store.Current, _store.Context.Parts, SheetId, Scene, pending.Wire, pending.At, pinCount: 3);
        if (built.Commands is null)
        {
            Message?.Invoke(this, new EditorMessage(SchematicStrings.Said("WIRE", built.Error ?? string.Empty), MessageSeverity.Warning));
            return;
        }

        _keepWireThroughChange = true; // the wire being drawn runs on to this splice
        var inserted = Execute(new Transaction(SchematicStrings.Format(SchematicStrings.UndoInsertSplice, built.Tag), built.Commands));
        _keepWireThroughChange = false;
        if (!inserted)
        {
            return;
        }

        var third = Scene.Items.OfType<PinMarkerRenderItem>()
            .FirstOrDefault(m => m.Owner == EntityRef.Of(built.SymbolId) && m.Pin == new LocalPinRef("P", "3"));
        if (third is not null)
        {
            Dispatch(third.Position, ToolModifiers.None, (tool, context) => tool.PointerDown(context, third.Position));
        }
    }

    private PendingSecondWire? FindSecondWire(Transaction transaction)
    {
        // A wire drawn on this sheet only (a cross-sheet wire's drawings span two sheets: no splice option there yet).
        var addWire = transaction.Commands.OfType<AddWire>().FirstOrDefault();
        var graphics = transaction.Commands.OfType<AddWireGraphic>().ToList();
        if (addWire is null || graphics.Count != 1)
        {
            return null;
        }

        var addGraphic = graphics[0];

        foreach (var pin in new[] { addWire.Wire.A, addWire.Wire.B })
        {
            if (_store.Current.Wires.Values.FirstOrDefault(w => w.A == pin || w.B == pin) is { } existing)
            {
                return new PendingSecondWire(transaction, addWire, addGraphic, pin, existing);
            }
        }

        return null;
    }

    /// <summary>True when the new wire went in, through a splice on the existing one; false when it was reported and dropped.</summary>
    private bool SpliceIntoExistingWire(PendingSecondWire pending)
    {
        var drawn = Scene.Items.OfType<WireRenderItem>().FirstOrDefault(i => i.Owner == EntityRef.Of(pending.Existing.Id))?.Points;
        var pinPosition = PinPositionOnThisSheet(pending.Pin);
        if (drawn is not { Count: >= 2 } || pinPosition is not { } p)
        {
            Message?.Invoke(this, new EditorMessage(SchematicStrings.Said("WIRE", SchematicStrings.MsgWireNotDrawnHere, pending.Existing.Number), MessageSeverity.Warning));
            return false;
        }

        // Splice along the existing wire near the pin, but not on it: a routed wire can begin with a stub shorter than the dot.
        var atStart = Distance(drawn[0], p) <= Distance(drawn[^1], p);
        var built = InsertSpliceTool.Build(_store.Current, _store.Context.Parts, SheetId, Scene, pending.Existing.Id, AlongFrom(atStart ? [.. drawn] : [.. drawn.Reverse()]), pinCount: 3);
        if (built.Commands is null)
        {
            Message?.Invoke(this, new EditorMessage(SchematicStrings.Said("WIRE", built.Error ?? string.Empty), MessageSeverity.Warning));
            return false;
        }

        // The splice's second half takes the next free number, so the new wire takes the one after it - unless it was
        // drawn with a typed number (WIRENUMBER) the second half does not take.
        var nextFree = WireDefaults.NextFreeNumber(_store.Current);
        var drawnNumber = pending.AddWire.Wire.Number;
        var number = _wireDefaults.TypedNumberPending(_store.Current) && drawnNumber == _wireDefaults.NextNumber && drawnNumber != nextFree
            ? drawnNumber
            : (int.Parse(nextFree, System.Globalization.CultureInfo.InvariantCulture) + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
        var spliceEnd = new PinRef(built.SpliceId, "P", "3");
        var spliceAnchor = new PinGraphicAnchor(built.SymbolId, new LocalPinRef("P", "3"));
        var startsAtPin = pending.AddWire.Wire.A == pending.Pin;
        var wire = (startsAtPin ? pending.AddWire.Wire with { A = spliceEnd } : pending.AddWire.Wire with { B = spliceEnd }) with { Number = number };
        var graphic = startsAtPin ? pending.AddGraphic.Graphic with { Start = spliceAnchor } : pending.AddGraphic.Graphic with { End = spliceAnchor };
        built.Commands.Add(new AddWire(wire));
        built.Commands.Add(new AddWireGraphic(SheetId, graphic));
        return Execute(new Transaction(SchematicStrings.Format(SchematicStrings.UndoWireViaSplice, wire.Number, built.Tag), built.Commands));
    }

    private Point2? PinPositionOnThisSheet(PinRef pin)
    {
        if (Sheet is not { } sheet)
        {
            return null;
        }

        var symbols = sheet.Symbols.Values.Where(s => s.DeviceId == pin.Device).Select(s => EntityRef.Of(s.Id)).ToHashSet();
        return Scene.Items.OfType<PinMarkerRenderItem>().FirstOrDefault(m => symbols.Contains(m.Owner) && m.Pin == pin.Local)?.Position;
    }

    private string PinLabel(PinRef pin) =>
        _store.Current.Devices.TryGetValue(pin.Device, out var device) ? $"{device.Tag}.{pin.Port}.{pin.Pin}" : $"{pin.Port}.{pin.Pin}";

    /// <summary>The point <see cref="SpliceDistanceMm"/> along a path, or its middle when it is shorter than twice that.</summary>
    private static Point2 AlongFrom(List<Point2> path)
    {
        var total = Enumerable.Range(0, path.Count - 1).Sum(i => Distance(path[i], path[i + 1]));
        var left = Math.Min(SpliceDistanceMm, total / 2);
        for (var i = 0; i + 1 < path.Count; i++)
        {
            var length = Distance(path[i], path[i + 1]);
            if (left <= length && length > 0)
            {
                var t = left / length;
                return new Point2(path[i].X + ((path[i + 1].X - path[i].X) * t), path[i].Y + ((path[i + 1].Y - path[i].Y) * t));
            }

            left -= length;
        }

        return path[^1];
    }

    private SelectTool NewSelectTool() => new()
    {
        Ortho = _ortho,
        NewWireTool = NewWireTool,
    };

    private WireTool NewWireTool()
    {
        var tool = new WireTool((a, b) => _wireDefaults.Create(_store.Current, _store.Context.Parts, a, b), WireGraphicId.New)
        {
            HorizontalFirst = _wireDefaults.HorizontalFirst,
        };
        tool.HorizontalFirstChanged += (_, _) => _wireDefaults.HorizontalFirst = tool.HorizontalFirst;
        return tool;
    }

    private static double Distance(Point2 a, Point2 b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    private sealed record PendingSplice(WireId Wire, Point2 At);

    private sealed record PendingSecondWire(Transaction Command, AddWire AddWire, AddWireGraphic AddGraphic, PinRef Pin, Wire Existing);

    private ToolContext NewContext(ToolModifiers modifiers = ToolModifiers.None) => new()
    {
        Document = _store.Current,
        SheetId = SheetId,
        Scene = Scene,
        State = State,
        Modifiers = modifiers,
        SnapToGrid = point => _snapEngine.SnapToGridOnly(point)?.WorldPoint,
    };

    /// <summary>WR-04: a move that a Manual wire's shape could not survive is said on the Output line.</summary>
    private void ReportWentAuto(int wires)
    {
        if (wires > 0)
        {
            Message?.Invoke(this, new EditorMessage(SchematicStrings.Format(SchematicStrings.WiresWentAuto, wires.ToString(CultureInfo.InvariantCulture)), MessageSeverity.Info));
        }
    }

    // For cancelling, which reads no scene: NewContext would build a hidden page's on every undo.
    private ToolContext SceneFreeContext() => new() { Document = _store.Current, SheetId = SheetId, Scene = _scene, State = State };

    /// <summary>
    /// Whether the sheet's tab is on screen (<see cref="IVisibilityAware"/>: the shell says so; true for an editor
    /// without a tab). A hidden
    /// sheet does not rebuild its scene on every document change - cross-references make any change a possible change
    /// of every sheet, so filtering by the change set is not safe - it marks the scene stale and rebuilds when shown
    /// again or when a command needs its scene. With ten open sheets an edit then builds one scene, not ten.
    /// </summary>
    public bool IsShown
    {
        get => _isShown;
        set
        {
            if (_isShown == value)
            {
                return;
            }

            _isShown = value;
            if (value)
            {
                EnsureScene();
            }
            else
            {
                EndMove(); // no drag goes on behind another tab (a key can switch tabs with the button held)
            }
        }
    }

    /// <summary>The sheet's scene, always current: if a document change happened while the sheet was hidden it is
    /// rebuilt on first read, so no reader - a command, a test, a plugin - ever sees a scene older than the document.</summary>
    public Scene Scene
    {
        get
        {
            EnsureScene();
            return _scene;
        }

        private set => SetProperty(ref _scene, value);
    }

    private void OnDocumentChanged(object? sender, DocumentChangedEventArgs e)
    {
        DropPointQuestions(); // what they would do was read from the old drawing
        // A zoom window can be running in front of the place tool: its tool is the one that would come back.
        if (ToolInHand is { Placing: null } placing && !e.After.Devices.ContainsKey(placing.DeviceId))
        {
            UseSelect();
            var tag = e.Before.Devices.TryGetValue(placing.DeviceId, out var gone) ? gone.Tag : string.Empty;
            Message?.Invoke(this, new EditorMessage(SchematicStrings.Format(SchematicStrings.PlacedDeviceGone, tag), MessageSeverity.Warning));
        }

        if (e.Kind != DocumentChangeKind.Execute)
        {
            AbortGesture();
        }
        else
        {
            EndMove(); // its ghost and targets were built on the old document (a tool's own move has ended before it runs)
            if (!_keepWireThroughChange && _activeTool is WireTool { IsRouting: true } routing)
            {
                routing.Cancel(SceneFreeContext()); // its start pin may be gone or elsewhere (WR-06; its own wire has ended before it runs)
            }
        }

        PlacementOptions?.RefreshDevice();
        WireOptions?.Refresh();
        Rebuild();
    }

    /// <summary>Undo / redo: a gesture in progress may hold a pin or symbol that is gone. The tool stays for the next one
    /// (draw a wire, undo it, draw it again), except an armed one-shot tool other than the place tool, which holds nothing of
    /// the document and ends only with its device, and a wait for a pending wire, whose start may be gone. A second-wire question loses its wire; it says so, since the command line
    /// keeps showing the question until its next line.</summary>
    private void AbortGesture()
    {
        DropSecondWireQuestion();
        LeaveZoomWindow();
        if (_activeTool is PlaceSymbolTool)
        {
            return; // nothing in hand is lost: the document holds none of it (symbols-devices.md section E)
        }

        if (_singleShot || _activeTool is ContinueOffSheetWireTool)
        {
            UseSelect();
        }
        else
        {
            _activeTool.Cancel(SceneFreeContext());
        }
    }

    /// <summary>A splice or reconnect question ends with the press it came from. The command line keeps showing a reconnect's question, so that says so.</summary>
    private void DropPointQuestions()
    {
        _pendingSplice = null;
        if (_pendingReconnect is not null)
        {
            _pendingReconnect = null;
            Message?.Invoke(this, new EditorMessage(SchematicStrings.WireCancelled, MessageSeverity.Info));
        }
    }

    private void DropSecondWireQuestion()
    {
        if (_pendingSecondWire is not null)
        {
            _pendingSecondWire = null;
            Message?.Invoke(this, new EditorMessage(SchematicStrings.WireCancelled, MessageSeverity.Info));
        }
    }

    private void EnsureScene()
    {
        if (_sceneStale)
        {
            BuildScene();
        }
    }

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
        Document = document;
        PlotFrame = document.PlotFrames.GetValueOrDefault(sheet.PlotFrameId);
        Title = PageDocumentKind.TitleOf(sheet);
        if (_isShown)
        {
            BuildScene();
        }
        else
        {
            _sceneStale = true;
        }
    }

    private void BuildScene()
    {
        _sceneStale = false;
        var document = _store.Current;
        if (!document.Sheets.TryGetValue(SheetId, out var sheet))
        {
            return; // removed meanwhile: Rebuild reports it on the change that removed it
        }

        Scene = SceneBuilder.Build(sheet, document, _store.Context.Parts, crossReferences: ShowCrossReferences ? CrossReferenceCache.For(document, _store.Context.Parts) : null);

        // The ring holds a place, not an owner: it must not stay behind when its pin moves or goes without the pointer moving.
        if (State.HoverPin is { } hovered
            && !_scene.Index.Query(new Rect2(hovered.X, hovered.Y, hovered.X, hovered.Y)).Any(i => i is PinMarkerRenderItem pin && pin.Position == hovered))
        {
            State.HoverPin = null;
        }

        // So does the text's box: undo, a rename or a finished drag moves or resizes the text under a still pointer.
        if (State.HoverText is { } box && !_scene.Index.Query(box).Any(i => i is SymbolTextRenderItem text && text.Bounds == box))
        {
            State.HoverText = null;
        }

        // Dropping what no longer exists is not a new pick: the shared selection prunes itself, so this must not
        // republish (that would replace another view's selection with what is left on this sheet).
        var owners = Scene.Items.Select(i => i.Owner).ToHashSet();
        if (State.Selected.RemoveWhere(o => !owners.Contains(o)) > 0)
        {
            _publishedSelection = [.. State.Selected];
            State.NotifyChanged();
        }
    }
}

/// <summary>Which cursor a page shows for its running tool (docs/ui CV-06).</summary>
public enum PageCursor
{
    Select,
    Move,
    Wire,
    Place,
}
