// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Canvas;
using Dcad.Canvas.Interaction;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Drawing;
using Dcad.Modules.Library.PlotFrames;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.Frames;

/// <summary>
/// ADR 0022: what every editor of drawn elements has - the plot frame editor and the title block editor: the session and its history,
/// the drawing controller over an <see cref="ElementDrawing{T}"/>, the interaction the canvas shows, the tools, and the Properties of the
/// one selected item. An editor adds its own sections, title and save.
/// </summary>
public abstract partial class DrawingEditorViewModel<T> : ObservableObject, IEditHistory, ISaveableDocument, IDocumentTitle
    where T : class
{
    private string? _elementId;

    /// <summary>The section of the one selected item, or null.</summary>
    [ObservableProperty]
    private SectionViewModel? _element;

    [ObservableProperty]
    private string? _message;

    protected DrawingEditorViewModel(EditSession<T> session, ElementDrawing<T> drawing, IEnumerable<EditorSection<T>> sections)
    {
        Session = session ?? throw new ArgumentNullException(nameof(session));
        Host = drawing ?? throw new ArgumentNullException(nameof(drawing));
        Sections = [.. sections.Select(s => SectionViewModel.For(s, session))];
        Interaction = new InteractionState(new Viewport(Point2.Origin, Viewport.FullSizeZoom, 800, 600));
        Drawing = new DrawingController(drawing);
        Drawing.Changed += OnDrawingChanged;
        Drawing.TextRequested += OnTextRequested;
        Session.Changed += OnSessionChanged;
        foreach (var section in Sections)
        {
            section.Refresh();
        }
    }

    public event EventHandler? HistoryChanged;

    public event EventHandler? DirtyChanged;

    public event EventHandler? TitleChanged;

    public EditSession<T> Session { get; }

    /// <summary>The drawing host (its items and rules).</summary>
    public ElementDrawing<T> Host { get; }

    /// <summary>The drawing of the elements: tools, selection, drag (the view's canvas is bound to it).</summary>
    public DrawingController Drawing { get; }

    /// <summary>What the canvas shows over the drawing: the rubber band, the window, the selection.</summary>
    public InteractionState Interaction { get; }

    /// <summary>The sections of the Properties column below the selected item's.</summary>
    public IReadOnlyList<SectionViewModel> Sections { get; }

    public abstract string Title { get; }

    public bool IsReadOnly => Session.IsReadOnly;

    public bool IsDirty => Session.IsDirty;

    public bool CanUndo => Session.CanUndo;

    public bool CanRedo => Session.CanRedo;

    public string? UndoDescription => Session.UndoDescription;

    public string? RedoDescription => Session.RedoDescription;

    /// <summary>The tool armed, or null while selecting.</summary>
    public string? ActiveTool => Drawing.Tool?.Id;

    public bool IsSelecting => Drawing.Tool is null;

    public bool IsLineTool => ActiveTool == DrawTools.Line;

    public bool IsRectangleTool => ActiveTool == DrawTools.Rectangle;

    public bool IsTextTool => ActiveTool == DrawTools.Text;

    /// <summary>What the next press does, or why the last change was not made.</summary>
    public string Hint => Drawing.Note is { Length: > 0 } note ? note : Drawing.Prompt;

    public void Undo() => Session.Undo();

    public void Redo() => Session.Redo();

    public abstract Task<bool> SaveAsync();

    /// <summary>The section of a selected item; the elements' own by default (a host with items of its own adds theirs).</summary>
    protected virtual EditorSection<T>? SectionOf(string id) => ElementFields.For(Host.Elements, Session.State, id);

    /// <summary>The state changed (an edit, undo, redo, a save): what the editor shows besides the shared parts.</summary>
    protected virtual void OnStateChanged()
    {
    }

    [RelayCommand]
    private void UndoStep() => Undo();

    [RelayCommand]
    private void RedoStep() => Redo();

    [RelayCommand]
    private void Save() => _ = SaveAsync();

    /// <summary>Arms a tool by id (<c>line</c>, <c>rect</c>, <c>text</c>), or selects with an empty id.</summary>
    [RelayCommand]
    private void UseTool(string? id) => Drawing.SetTool(string.IsNullOrEmpty(id) ? null : id);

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
        OnPropertyChanged(nameof(IsRectangleTool));
        OnPropertyChanged(nameof(IsTextTool));
        OnPropertyChanged(nameof(Hint));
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
        Element = id is not null && SectionOf(id) is { } section ? SectionViewModel.For(section, Session) : null;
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
        OnPropertyChanged(nameof(CanUndo));
        OnPropertyChanged(nameof(CanRedo));
        OnPropertyChanged(nameof(UndoDescription));
        OnPropertyChanged(nameof(RedoDescription));
        HistoryChanged?.Invoke(this, EventArgs.Empty);
        DirtyChanged?.Invoke(this, EventArgs.Empty);
        TitleChanged?.Invoke(this, EventArgs.Empty);
    }
}
