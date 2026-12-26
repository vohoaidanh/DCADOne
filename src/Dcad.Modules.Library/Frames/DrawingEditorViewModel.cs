// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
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
using Dcad.Modules.Library.PlotFrames.Editor;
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
    private bool _syncing;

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

    /// <summary>CR-36 c: the line of the Structure list that names the selection (the one selected item), or null.</summary>
    [ObservableProperty]
    private StructureNode? _selectedStructure;

    /// <summary>CR-36 e: the canvas shows the texts as they are written (<c>{Project.Name}</c>) instead of their values.</summary>
    [ObservableProperty]
    private bool _showExpressions;

    /// <summary>CR-36 f: Save also does what <see cref="AlsoSaveText"/> says.</summary>
    [ObservableProperty]
    private bool _alsoSave;

    /// <summary>What else a save can do (the plot frames a title block is in, the library's copy of a project's frame); empty for nothing.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasAlsoSave))]
    private string _alsoSaveText = string.Empty;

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

    /// <summary>The actions of <see cref="Run"/>: the ribbon and the typed <c>FRAMEEDIT &lt;action&gt;</c> name them.</summary>
    public static IReadOnlyList<string> Actions { get; } =
    [
        "select", .. DrawTools.Ids, "delete", "copystep", "front", "back", "lock", "unlock", "fit", "save", "titleblock", "expressions",
        .. Enum.GetNames<DrawingAlign>().Select(a => "align" + a.ToLowerInvariant()),
    ];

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

    /// <summary>CR-36 c: what is on the page, as a list on the left (headings, title blocks, elements); rebuilt when the state changes.</summary>
    public ObservableCollection<StructureNode> Structure { get; } = [];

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

    /// <summary>CR-36 g: why nothing can be changed here, and what to do; empty for an editor that can save.</summary>
    public string ReadOnlyNote => IsReadOnly ? PlotFrameStrings.Format(PlotFrameStrings.ReadOnlyNote, TargetLabel) : string.Empty;

    public bool HasAlsoSave => AlsoSaveText.Length > 0;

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
    public string Hint => HandPrompt ?? (Drawing.Note is { Length: > 0 } note ? note : Drawing.Prompt);

    /// <summary>CR-46: the Fields list of a title block; null where there is none.</summary>
    public virtual TitleBlocks.TitleBlockFieldsViewModel? FieldList => null;

    /// <summary>CR-36 d: the library's title blocks to put on a plot frame; null where none is placed.</summary>
    public virtual TitleBlockGalleryViewModel? BlockGallery => null;

    /// <summary>What the next press does while the editor holds something of its own (<see cref="PlaceInHand"/>); null = nothing held.</summary>
    protected virtual string? HandPrompt => null;

    /// <summary>The text tool was pressed at <paramref name="at"/>: puts what the editor holds there; false when it holds nothing.</summary>
    protected virtual bool PlaceInHand(Point2 at) => false;

    /// <summary>CR-36 d: a double click at <paramref name="at"/> opens what is there in its own editor (a placed title block); false when
    /// there is nothing to open.</summary>
    public virtual bool OpenAt(Point2 at) => false;

    /// <summary>Opens an item of the Structure list in its own editor, as <see cref="OpenAt"/>.</summary>
    public virtual bool OpenItem(string itemId) => false;

    /// <summary>CR-36 d: a library title block (by id) is dragged over the page; false when it cannot be put here.</summary>
    public virtual bool DragOver(string? blockId, Point2 at) => false;

    /// <summary>The dragged title block was dropped.</summary>
    public virtual bool Drop(string? blockId, Point2 at) => false;

    /// <summary>The drag went elsewhere.</summary>
    public virtual void DragLeft()
    {
    }

    /// <summary>The view came on screen (again): what is read from the libraries may have changed meanwhile.</summary>
    public virtual void OnShown()
    {
    }

    public void Undo() => _session.Undo();

    public void Redo() => _session.Redo();

    public abstract Task<bool> SaveAsync();

    /// <summary>
    /// CR-36 c: one action of the editor by name (<see cref="Actions"/>) - a tool, <c>select</c>, a change of the selection, <c>fit</c>,
    /// <c>save</c>; false for a name it does not know. <c>copystep</c> uses <see cref="CopyStepX"/>, <see cref="CopyStepY"/>,
    /// <see cref="CopyCount"/>.
    /// </summary>
    public bool Run(string action)
    {
        ArgumentNullException.ThrowIfNull(action);
        var name = action.Trim().ToLowerInvariant();
        if (name.StartsWith("align", StringComparison.Ordinal) && Enum.GetNames<DrawingAlign>().FirstOrDefault(a => a.Equals(name[5..], StringComparison.OrdinalIgnoreCase)) is { } how)
        {
            Align(how);
            return true;
        }

        switch (name)
        {
            case "select":
                Drawing.SetTool(null);
                return true;
            case var tool when DrawTools.Ids.Contains(tool):
                if (IsReadOnly)
                {
                    Message = PlotFrameStrings.ReadOnlyFrame;
                    return true;
                }

                Drawing.SetTool(tool);
                return true;
            case "delete":
                Drawing.Delete();
                return true;
            case "copystep":
                CopyWithStep();
                return true;
            case "front":
                BringToFront();
                return true;
            case "back":
                SendToBack();
                return true;
            case "lock":
                Lock("true");
                return true;
            case "unlock":
                Lock("false");
                return true;
            case "fit":
                RequestFit();
                return true;
            case "titleblock":
                if (BlockGallery is { } gallery)
                {
                    gallery.IsOpen = !gallery.IsOpen;
                }
                else
                {
                    Message = PlotFrameStrings.GalleryOnlyFrames;
                }

                return true;
            case "expressions":
                ShowExpressions = !ShowExpressions;
                return true;
            case "save":
                BackgroundTask.Run(SaveAsync());
                return true;
            default:
                return false;
        }
    }

    /// <summary>CR-36 c: the Structure list's lines for the state as it is now.</summary>
    protected abstract IEnumerable<StructureNode> BuildStructure();

    /// <summary>Fills the Structure list again (an editor calls it once its own fields are set, then the state's changes do).</summary>
    protected void RefreshStructure()
    {
        _syncing = true;
        try
        {
            Structure.Clear();
            foreach (var node in BuildStructure())
            {
                Structure.Add(node);
            }

            SelectedStructure = Drawing.Selection.Count == 1 ? Structure.FirstOrDefault(n => n.ItemId == Drawing.Selection.First()) : null;
        }
        finally
        {
            _syncing = false;
        }
    }

    /// <summary>The Properties section of a selected item, or null.</summary>
    protected abstract SectionViewModel? SectionOf(string id);

    /// <summary>The state changed (an edit, undo, redo, a save): what the editor shows besides the shared parts.</summary>
    protected virtual void OnStateChanged()
    {
    }

    /// <summary>The text of <see cref="AlsoSaveText"/> as the libraries are now; empty when a save does nothing more.</summary>
    protected virtual string AlsoSaveLabel() => string.Empty;

    /// <summary>Reads <see cref="AlsoSaveLabel"/> again (an editor calls it once its own fields are set, when it is shown and after a save).</summary>
    protected void RefreshAlsoSave() => AlsoSaveText = AlsoSaveLabel();

    /// <summary>Makes a copy that can be changed and opens it (the read-only line's button).</summary>
    protected abstract Task DuplicateItemAsync();

    [RelayCommand]
    private Task DuplicateAsync() => DuplicateItemAsync();

    protected void RequestFit() => FitRequested?.Invoke(this, EventArgs.Empty);

    [RelayCommand]
    private void UndoStep() => Undo();

    [RelayCommand]
    private void RedoStep() => Redo();

    [RelayCommand]
    private void Save() => BackgroundTask.Run(SaveAsync());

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

    partial void OnSelectedStructureChanged(StructureNode? value)
    {
        if (_syncing)
        {
            return;
        }

        Drawing.Select(value?.ItemId is { } id ? [id] : []);
    }

    /// <summary>A text tool's press: a text "Text" goes there, selected, so its words are typed in the Properties column.</summary>
    private void OnTextRequested(object? sender, Point2 at)
    {
        if (PlaceInHand(at))
        {
            return;
        }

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
        _syncing = true;
        try
        {
            SelectedStructure = Drawing.Selection.Count == 1 ? Structure.FirstOrDefault(n => n.ItemId == Drawing.Selection.First()) : null;
        }
        finally
        {
            _syncing = false;
        }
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
        RefreshStructure();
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
