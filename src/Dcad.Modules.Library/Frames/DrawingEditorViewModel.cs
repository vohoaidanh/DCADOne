// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Canvas;
using Dcad.Canvas.Interaction;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Drawing;
using Dcad.Modules.Library.PlotFrames;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.Frames;

/// <summary>
/// ADR 0022 / CR-35: what every editor of drawn elements has - the plot frame editor, the title block editor - and what the one view
/// (<see cref="DrawingEditorView"/>) binds to: the session's history, the drawing controller over its host, the interaction the canvas
/// shows, the tools, the Properties of the one selected item, and the page the canvas draws. An editor adds its sections, the section of
/// a selected item, its title, the page and the save. Non-generic, so the view's compiled bindings can name it.
/// </summary>
public abstract partial class DrawingEditorViewModel : ObservableObject, IEditHistory, ISaveableDocument, IDocumentTitle
{
    private readonly IEditSession _session;
    private string? _elementId;

    /// <summary>The section of the one selected item, or null.</summary>
    [ObservableProperty]
    private SectionViewModel? _element;

    [ObservableProperty]
    private string? _message;

    /// <summary>Copy with a step (CR-35 step 6e): the step in mm and how many copies; the rows of a table go down 5 mm.</summary>
    [ObservableProperty]
    private string _copyStepX = "0";

    [ObservableProperty]
    private string _copyStepY = "-5";

    [ObservableProperty]
    private string _copyCount = "4";

    protected DrawingEditorViewModel(IEditSession session, IDrawingTarget drawing, IReadOnlyList<SectionViewModel> sections)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        ArgumentNullException.ThrowIfNull(drawing);
        Sections = sections ?? throw new ArgumentNullException(nameof(sections));
        Interaction = new InteractionState(new Viewport(Point2.Origin, Viewport.FullSizeZoom, 800, 600));
        Drawing = new DrawingController(drawing);
        Drawing.Changed += OnDrawingChanged;
        Drawing.TextRequested += OnTextRequested;
        _session.Changed += OnSessionChanged;
        foreach (var section in Sections)
        {
            section.Refresh();
        }
    }

    public event EventHandler? HistoryChanged;

    public event EventHandler? DirtyChanged;

    public event EventHandler? TitleChanged;

    /// <summary>What is drawn changed size: the view fits it again.</summary>
    public event EventHandler? FitRequested;

    /// <summary>The drawing of the elements: tools, selection, drag (the view's canvas is bound to it).</summary>
    public DrawingController Drawing { get; }

    /// <summary>What the canvas shows over the drawing: the rubber band, the window, the selection.</summary>
    public InteractionState Interaction { get; }

    /// <summary>The sections of the Properties column below the selected item's.</summary>
    public IReadOnlyList<SectionViewModel> Sections { get; }

    public abstract string Title { get; }

    /// <summary>Where it is saved ("My library", "This project").</summary>
    public abstract string TargetLabel { get; }

    /// <summary>What the canvas draws: the plot frame, or a page made around a title block.</summary>
    public abstract PlotFrame Page { get; }

    /// <summary>The page the frame's expressions are filled for.</summary>
    public abstract Sheet PreviewSheet { get; }

    /// <summary>The project the expressions are filled from: the open one, else a small sample.</summary>
    public abstract ProjectDocument PreviewDocument { get; }

    /// <summary>What the view keeps fitted in the window, in mm.</summary>
    public abstract Rect2 Extent { get; }

    public bool IsReadOnly => _session.IsReadOnly;

    public bool IsDirty => _session.IsDirty;

    public bool CanUndo => _session.CanUndo;

    public bool CanRedo => _session.CanRedo;

    public string? UndoDescription => _session.UndoDescription;

    public string? RedoDescription => _session.RedoDescription;

    /// <summary>The tool armed, or null while selecting.</summary>
    public string? ActiveTool => Drawing.Tool?.Id;

    public bool IsSelecting => Drawing.Tool is null;

    public bool IsLineTool => ActiveTool == DrawTools.Line;

    public bool IsPolylineTool => ActiveTool == DrawTools.Polyline;

    public bool IsRectangleTool => ActiveTool == DrawTools.Rectangle;

    public bool IsCircleTool => ActiveTool == DrawTools.Circle;

    public bool IsArcTool => ActiveTool == DrawTools.Arc;

    public bool IsTextTool => ActiveTool == DrawTools.Text;

    /// <summary>Something is selected: the modify commands (copy with a step, align, order, lock) have something to act on.</summary>
    public bool HasSelection => Drawing.Selection.Count > 0;

    /// <summary>What the next press does, or why the last change was not made.</summary>
    public string Hint => Drawing.Note is { Length: > 0 } note ? note : Drawing.Prompt;

    public void Undo() => _session.Undo();

    public void Redo() => _session.Redo();

    public abstract Task<bool> SaveAsync();

    /// <summary>The Properties section of a selected item, or null.</summary>
    protected abstract SectionViewModel? SectionOf(string id);

    /// <summary>The state changed (an edit, undo, redo, a save): what the editor shows besides the shared parts.</summary>
    protected virtual void OnStateChanged()
    {
    }

    protected void RequestFit() => FitRequested?.Invoke(this, EventArgs.Empty);

    [RelayCommand]
    private void UndoStep() => Undo();

    [RelayCommand]
    private void RedoStep() => Redo();

    [RelayCommand]
    private void Save() => _ = SaveAsync();

    /// <summary>Arms a tool by id (<see cref="DrawTools.Ids"/>), or selects with an empty id.</summary>
    [RelayCommand]
    private void UseTool(string? id) => Drawing.SetTool(string.IsNullOrEmpty(id) ? null : id);

    /// <summary>Copies of the selection, each a step further (the rows of a table), as one step.</summary>
    [RelayCommand]
    private void CopyWithStep()
    {
        const NumberStyles Number = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;
        if (!double.TryParse(CopyStepX, Number, CultureInfo.InvariantCulture, out var x)
            || !double.TryParse(CopyStepY, Number, CultureInfo.InvariantCulture, out var y)
            || !int.TryParse(CopyCount, NumberStyles.None, CultureInfo.InvariantCulture, out var count)
            || count is < 1 or > 100 || (x == 0 && y == 0) || !double.IsFinite(x) || !double.IsFinite(y))
        {
            Message = PlotFrameStrings.CopyStepInvalid;
            return;
        }

        Message = null;
        Drawing.CopyWithStep(new Point2(x, y), count);
    }

    /// <summary>The selected items put on one edge or the middle of the selection (<see cref="DrawingAlign"/> by name).</summary>
    [RelayCommand]
    private void Align(string? how)
    {
        if (Enum.TryParse<DrawingAlign>(how, out var align))
        {
            Drawing.Align(align);
        }
    }

    [RelayCommand]
    private void BringToFront() => Drawing.BringToFront();

    [RelayCommand]
    private void SendToBack() => Drawing.SendToBack();

    /// <summary>Locks ("true") or unlocks the selected items.</summary>
    [RelayCommand]
    private void Lock(string? locked) => Drawing.Lock(locked == "true");

    /// <summary>A text tool's press: a text "Text" goes there, selected, so its words are typed in the Properties column.</summary>
    private void OnTextRequested(object? sender, Point2 at)
    {
        if (Drawing.Add(new TextPrimitive(at, PlotFrameStrings.NewText, 2.5), DrawingStrings.ShapeText) is { } id)
        {
            Drawing.Select([id]);
        }
    }

    private void OnDrawingChanged(object? sender, EventArgs e)
    {
        OnPropertyChanged(nameof(ActiveTool));
        OnPropertyChanged(nameof(IsSelecting));
        OnPropertyChanged(nameof(IsLineTool));
        OnPropertyChanged(nameof(IsPolylineTool));
        OnPropertyChanged(nameof(IsRectangleTool));
        OnPropertyChanged(nameof(IsCircleTool));
        OnPropertyChanged(nameof(IsArcTool));
        OnPropertyChanged(nameof(IsTextTool));
        OnPropertyChanged(nameof(Hint));
        OnPropertyChanged(nameof(HasSelection));
        ShowElement();
    }

    /// <summary>The Properties of the one selected item; rebuilt when another item is selected, re-read when the state changes.</summary>
    private void ShowElement()
    {
        var id = Drawing.Selection.Count == 1 ? Drawing.Selection.First() : null;
        if (id == _elementId && Element is not null)
        {
            Element.Refresh();
            return;
        }

        _elementId = id;
        Element = id is null ? null : SectionOf(id);
        Element?.Refresh();
    }

    private void OnSessionChanged(object? sender, EventArgs e)
    {
        foreach (var section in Sections)
        {
            section.Refresh();
        }

        ShowElement();
        OnStateChanged();
        OnPropertyChanged(nameof(IsDirty));
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Page));
        OnPropertyChanged(nameof(CanUndo));
        OnPropertyChanged(nameof(CanRedo));
        OnPropertyChanged(nameof(UndoDescription));
        OnPropertyChanged(nameof(RedoDescription));
        HistoryChanged?.Invoke(this, EventArgs.Empty);
        DirtyChanged?.Invoke(this, EventArgs.Empty);
        TitleChanged?.Invoke(this, EventArgs.Empty);
    }
}
