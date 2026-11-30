// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Model;

namespace Dcad.Canvas.Interaction;

/// <summary>
/// Viewport, selection, hover, snap result and tool preview geometry. A plain observable object with
/// no drawing code (the Renderer reads it; tools write to it). See docs/03-architecture.md section 4.
/// </summary>
public sealed class InteractionState
{
    public event Action? Changed;

    private Viewport _viewport;

    public InteractionState(Viewport viewport) => _viewport = viewport;

    public Viewport Viewport
    {
        get => _viewport;
        set
        {
            _viewport = value;
            Changed?.Invoke();
        }
    }

    private HashSet<EntityRef>? _selectionCopy;

    private IReadOnlySet<string> _unselectableKinds = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>The entity kinds the selection filter leaves out (SR-HOME-08): a click, a window and Select all do not
    /// take them, and hover does not light them. Empty = everything can be selected.</summary>
    public IReadOnlySet<string> UnselectableKinds
    {
        get => _unselectableKinds;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            _unselectableKinds = value;
            Selected.RemoveWhere(o => !IsSelectable(o));
            if (_hover is { } hover && !IsSelectable(hover))
            {
                _hover = null;
            }

            Changed?.Invoke();
        }
    }

    /// <summary>Whether the selection filter lets <paramref name="owner"/> be selected (a wire drawing goes with wires).</summary>
    public bool IsSelectable(EntityRef owner) =>
        _unselectableKinds.Count == 0 || !_unselectableKinds.Contains(owner.Kind == EntityKind.WireGraphic ? EntityKind.Wire : owner.Kind);

    public HashSet<EntityRef> Selected { get; } = [];

    private EntityRef? _hover;

    public EntityRef? Hover
    {
        get => _hover;
        set
        {
            if (_hover != value)
            {
                _hover = value;
                Changed?.Invoke();
            }
        }
    }

    private Point2? _hoverPin;

    private IReadOnlyList<Point2> _ringedPins = [];

    /// <summary>DP-G3: the pins of a highlighted net, each with the hover ring until the selection changes.</summary>
    public IReadOnlyList<Point2> RingedPins
    {
        get => _ringedPins;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (_ringedPins.Count != 0 || value.Count != 0)
            {
                _ringedPins = value;
                Changed?.Invoke();
            }
        }
    }

    /// <summary>Where the pin under the pointer is; it gets a ring whatever the tool (SY-03).</summary>
    public Point2? HoverPin
    {
        get => _hoverPin;
        set
        {
            if (_hoverPin != value)
            {
                _hoverPin = value;
                Changed?.Invoke();
            }
        }
    }

    private TextPick? _pickedText;

    /// <summary>CR-22: the one text of a selected symbol that a click picked - R turns it, a double click formats it - drawn in
    /// the selection colour; null when the selection changes. Only meant while its symbol is selected.</summary>
    public TextPick? PickedText
    {
        get => _pickedText is { } pick && Selected.Contains(pick.Owner) ? pick : null;
        set
        {
            if (_pickedText != value)
            {
                _pickedText = value;
                Changed?.Invoke();
            }
        }
    }

    private Rect2? _hoverText;

    /// <summary>The box of the symbol text under the pointer that a press would drag; drawn dashed, before any press.</summary>
    public Rect2? HoverText
    {
        get => _hoverText;
        set
        {
            if (_hoverText != value)
            {
                _hoverText = value;
                Changed?.Invoke();
            }
        }
    }

    private bool _emphasizeFreePins;

    /// <summary>The wire tool is running, so the page's free pins stand out (SY-03).</summary>
    public bool EmphasizeFreePins
    {
        get => _emphasizeFreePins;
        set
        {
            if (_emphasizeFreePins != value)
            {
                _emphasizeFreePins = value;
                Changed?.Invoke();
            }
        }
    }

    private GhostSymbol? _ghost;

    public GhostSymbol? Ghost
    {
        get => _ghost;
        set
        {
            if (_ghost != value)
            {
                _ghost = value;
                Changed?.Invoke();
            }
        }
    }

    private MoveGhost? _moving;

    /// <summary>The selection being dragged, in the state only until it is released (SE-03).</summary>
    public MoveGhost? Moving
    {
        get => _moving;
        set
        {
            if (_moving != value)
            {
                _moving = value;
                Changed?.Invoke();
            }
        }
    }

    private GhostText? _ghostText;

    /// <summary>What the text or label placement tool holds under the pointer.</summary>
    public GhostText? GhostText
    {
        get => _ghostText;
        set
        {
            if (_ghostText != value)
            {
                _ghostText = value;
                Changed?.Invoke();
            }
        }
    }

    private SnapResult? _snap;

    public SnapResult? Snap
    {
        get => _snap;
        set
        {
            if (_snap != value)
            {
                _snap = value;
                Changed?.Invoke();
            }
        }
    }

    private IReadOnlyList<Point2>? _toolPreview;

    /// <summary>World-space points of the active tool's preview geometry (selection rectangle, wire-in-progress, drag ghost), or null.</summary>
    public IReadOnlyList<Point2>? ToolPreview
    {
        get => _toolPreview;
        set
        {
            _toolPreview = value;
            ToolPreviewIsBox = false;
            Changed?.Invoke();
        }
    }

    private IReadOnlyList<IReadOnlyList<Point2>>? _toolPreviews;

    /// <summary>Multiple world-space polylines of the active tool's preview geometry, or null.</summary>
    public IReadOnlyList<IReadOnlyList<Point2>>? ToolPreviews
    {
        get => _toolPreviews;
        set
        {
            _toolPreviews = value;
            Changed?.Invoke();
        }
    }

    /// <summary>The preview is a selection rectangle between its two points, not a path through them.</summary>
    public bool ToolPreviewIsBox { get; private set; }

    private bool _toolPreviewRefused;

    /// <summary>ADR 0022: the host would refuse what the preview shows (a move out of the paper): it is drawn in the error colour.</summary>
    public bool ToolPreviewRefused
    {
        get => _toolPreviewRefused;
        set
        {
            if (_toolPreviewRefused != value)
            {
                _toolPreviewRefused = value;
                Changed?.Invoke();
            }
        }
    }

    private IReadOnlyList<Point2>? _grips;

    /// <summary>ADR 0022: the grips of the selected shapes of a drawing whose items are not scene entities, drawn as small squares.</summary>
    public IReadOnlyList<Point2>? Grips
    {
        get => _grips;
        set
        {
            _grips = value;
            Changed?.Invoke();
        }
    }

    private IReadOnlyList<IReadOnlyList<Point2>>? _outlines;

    /// <summary>ADR 0022: outlines of what is selected in a drawing whose items are not scene entities (a plot frame's elements), in the selection colour.</summary>
    public IReadOnlyList<IReadOnlyList<Point2>>? Outlines
    {
        get => _outlines;
        set
        {
            _outlines = value;
            Changed?.Invoke();
        }
    }

    /// <summary>Shows a selection rectangle dragged from <paramref name="start"/> to <paramref name="end"/>.</summary>
    public void ShowSelectionBox(Point2 start, Point2 end)
    {
        _toolPreview = [start, end];
        ToolPreviewIsBox = true;
        Changed?.Invoke();
    }

    public void ReplaceSelection(IEnumerable<EntityRef> owners)
    {
        Selected.Clear();
        Selected.UnionWith(owners);
        _pickedText = null; // a new selection picks no text; a click on one picks it after (SelectTool)
        Changed?.Invoke();
    }

    public void ClearSelection()
    {
        if (Selected.Count == 0)
        {
            return;
        }

        Selected.Clear();
        _pickedText = null;
        Changed?.Invoke();
    }

    public void NotifyChanged() => Changed?.Invoke();

    /// <summary>
    /// An immutable copy for the render thread (<see cref="InteractionFrame"/>). The selection copy is reused while it
    /// equals <see cref="Selected"/>, so an unchanged selection keeps its identity across frames (callers may mutate
    /// <see cref="Selected"/> directly, so this compares contents rather than relying on change notifications).
    /// </summary>
    public InteractionFrame Snapshot()
    {
        if (_selectionCopy is null || !_selectionCopy.SetEquals(Selected))
        {
            _selectionCopy = [.. Selected]; // a private copy nobody mutates; cheaper to build than a FrozenSet while dragging a selection box
        }

        return new InteractionFrame(
            _selectionCopy,
            Snap,
            ToolPreview is { } preview ? [.. preview] : null,
            ToolPreviewIsBox,
            Hover,
            HoverPin,
            EmphasizeFreePins,
            Ghost,
            Moving,
            GhostText,
            ToolPreviews is { } previews ? [.. previews] : null,
            RingedPins.Count > 0 ? RingedPins : null,
            HoverText,
            PickedText,
            Outlines is { Count: > 0 } outlines ? [.. outlines] : null,
            ToolPreviewRefused,
            Grips is { Count: > 0 } grips ? [.. grips] : null);
    }
}
