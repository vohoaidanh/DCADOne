// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Canvas;
using Dcad.Canvas.Interaction;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Drawing;
using Dcad.Modules.Library.PlotFrames.Editing;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.PlotFrames.Editor;

/// <summary>One field of the Properties column, shown: its value, whether it can be edited, what is wrong with what was typed.</summary>
public sealed partial class FrameFieldViewModel : ObservableObject
{
    private readonly FrameField _field;
    private readonly PlotFrameEditorViewModel _editor;
    private bool _refreshing;

    [ObservableProperty]
    private string _value = string.Empty;

    [ObservableProperty]
    private string? _error;

    [ObservableProperty]
    private bool _isEnabled = true;

    public FrameFieldViewModel(FrameField field, PlotFrameEditorViewModel editor)
    {
        _field = field;
        _editor = editor;
    }

    public string Key => _field.Key;

    public string Label => _field.Label();

    public string? Unit => _field.Unit;

    public bool IsText => _field.Kind is FrameFieldKind.Text or FrameFieldKind.Number;

    public bool IsChoice => _field.Kind == FrameFieldKind.Choice;

    public bool IsReadOnly => _field.Kind == FrameFieldKind.ReadOnly;

    public IReadOnlyList<string> Choices => _field.Choices?.Invoke() ?? [];

    public bool HasError => Error is not null;

    /// <summary>Takes what was typed: an edit of the session, or the reason it is not one (the field then keeps its text).</summary>
    public void Commit()
    {
        if (_refreshing || _field.Kind == FrameFieldKind.ReadOnly || !IsEnabled)
        {
            return;
        }

        var write = _field.Write(_editor.Session.State, Value);
        Error = write.Error;
        if (write.Edit is { } edit)
        {
            _editor.Session.Apply(edit);
        }

        if (write.Error is null)
        {
            Refresh(); // what the session made of it, in the form it is shown
        }
    }

    /// <summary>Reads the field from the frame.</summary>
    public void Refresh()
    {
        _refreshing = true;
        try
        {
            Value = _field.Read(_editor.Session.State);
            IsEnabled = !_editor.Session.IsReadOnly && (_field.IsEnabled?.Invoke(_editor.Session.State) ?? true);
        }
        finally
        {
            _refreshing = false;
        }
    }

    partial void OnErrorChanged(string? value) => OnPropertyChanged(nameof(HasError));

    partial void OnValueChanged(string value)
    {
        if (IsChoice && !_refreshing)
        {
            Commit();
        }
    }
}

/// <summary>A titled group of fields in the Properties column.</summary>
public sealed class FrameSectionViewModel(string title, IReadOnlyList<FrameFieldViewModel> fields)
{
    public string Title { get; } = title;

    public IReadOnlyList<FrameFieldViewModel> Fields { get; } = fields;
}

/// <summary>
/// The plot frame editor (CR-35 step 4, ADR 0022 D2b): the page, drawn as it prints, with the page format in the Properties column and
/// the frame's elements drawn and edited on the page through the shared drawing kit (<see cref="Drawing"/> over <see cref="FrameDrawing"/>).
/// Thin: every change is an <see cref="IFrameEdit"/> of the <see cref="FrameEditSession"/>, the column is the tables
/// <see cref="FrameEditorSections"/> and <see cref="ElementFields"/>, the save is <see cref="PlotFrameOperations.Save"/>.
/// </summary>
public sealed partial class PlotFrameEditorViewModel : ObservableObject, IEditHistory, ISaveableDocument, IDocumentTitle
{
    private readonly IUiHost _host;

    [ObservableProperty]
    private PlotFrame _frame;

    [ObservableProperty]
    private string? _message;

    /// <summary>The section of the one selected item (an element's fields), or null.</summary>
    [ObservableProperty]
    private FrameSectionViewModel? _element;

    private string? _elementId;

    public PlotFrameEditorViewModel(IUiHost host, FrameEditSession session, string language)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Session = session ?? throw new ArgumentNullException(nameof(session));
        Language = language;
        _frame = session.State;
        Sections = [.. FrameEditorSections.All.Select(s => new FrameSectionViewModel(s.Title(), [.. s.Fields.Select(f => new FrameFieldViewModel(f, this))]))];
        PreviewDocument = host.Store?.Current ?? Dcad.Canvas.Avalonia.PlotFrameThumbnail.Sample();
        PreviewSheet = new Sheet { Id = SheetId.New(), Number = 1, Title = PlotFrameStrings.SampleSheetTitle, PlotFrameId = session.State.Id };
        Interaction = new InteractionState(new Viewport(Point2.Origin, Viewport.FullSizeZoom, 800, 600));
        Drawing = new DrawingController(new FrameDrawing(session));
        Drawing.Changed += OnDrawingChanged;
        Drawing.TextRequested += OnTextRequested;
        Session.Changed += OnSessionChanged;
        RefreshFields();
    }

    /// <summary>The drawing of the frame's elements: tools, selection, drag (the view's canvas is bound to it).</summary>
    public DrawingController Drawing { get; }

    /// <summary>What the canvas shows over the page: the rubber band, the window, the selection.</summary>
    public InteractionState Interaction { get; }

    /// <summary>The tool armed, or null while selecting.</summary>
    public string? ActiveTool => Drawing.Tool?.Id;

    public bool IsSelecting => Drawing.Tool is null;

    public bool IsLineTool => ActiveTool == DrawTools.Line;

    public bool IsRectangleTool => ActiveTool == DrawTools.Rectangle;

    public bool IsTextTool => ActiveTool == DrawTools.Text;

    /// <summary>What the next press does, or why the last change was not made.</summary>
    public string Hint => Drawing.Note is { Length: > 0 } note ? note : Drawing.Prompt;
    public FrameEditSession Session { get; }

    public string Language { get; }

    public IReadOnlyList<FrameSectionViewModel> Sections { get; }

    /// <summary>The project the page is drawn with: the open one, else a small sample.</summary>
    public ProjectDocument PreviewDocument { get; }

    public Sheet PreviewSheet { get; }

    public string Title => Session.State.NameFor(Language);

    public string TargetLabel => Session.Target.Label;

    public bool IsReadOnly => Session.IsReadOnly;

    public bool IsDirty => Session.IsDirty;

    public bool CanUndo => Session.CanUndo;

    public bool CanRedo => Session.CanRedo;

    public string? UndoDescription => Session.UndoDescription;

    public string? RedoDescription => Session.RedoDescription;

    public event EventHandler? HistoryChanged;

    public event EventHandler? DirtyChanged;

    public event EventHandler? TitleChanged;

    /// <summary>The paper changed size: the view fits the page again.</summary>
    public event EventHandler? FitRequested;

    public void Undo() => Session.Undo();

    public void Redo() => Session.Redo();

    [RelayCommand]
    private void UndoStep() => Undo();

    [RelayCommand]
    private void RedoStep() => Redo();

    [RelayCommand]
    private void Save() => _ = SaveAsync();

    /// <summary>Arms a tool by id (<c>line</c>, <c>rect</c>, <c>text</c>), or selects with an empty id.</summary>
    [RelayCommand]
    private void UseTool(string? id) => Drawing.SetTool(string.IsNullOrEmpty(id) ? null : id);

    /// <summary>Checks the frame and writes it where it came from; false (with the reason in <see cref="Message"/>) when it could not.</summary>
    public Task<bool> SaveAsync()
    {
        Message = null;
        var frame = Session.State;
        if (FrameValidator.Validate(frame, forLibrary: !Session.Target.IsProject) is [var problem, ..])
        {
            Message = problem.Message;
            _host.Report(problem.Message, MessageSeverity.Error);
            return Task.FromResult(false);
        }

        if (PlotFrameOperations.Save(_host, frame, Session.Target) is { } failed)
        {
            Message = failed;
            _host.Report(failed, MessageSeverity.Error);
            return Task.FromResult(false);
        }

        Session.MarkSaved();
        var told = Session.Target.IsProject
            ? PlotFrameStrings.Format(PlotFrameStrings.SavedProject, frame.Id)
            : PlotFrameStrings.Format(PlotFrameStrings.Saved, frame.Id, Session.Target.Label);
        _host.Report(told, MessageSeverity.Success);
        return Task.FromResult(true);
    }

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

    /// <summary>The Properties of the one selected item; rebuilt when another item is selected, re-read when the frame changes.</summary>
    private void ShowElement()
    {
        var id = Drawing.Selection.Count == 1 ? Drawing.Selection.First() : null;
        if (id == _elementId && Element is not null)
        {
            foreach (var field in Element.Fields)
            {
                field.Refresh();
            }

            return;
        }

        _elementId = id;
        Element = id is not null && ElementFields.For(Session.State, id) is { } section
            ? new FrameSectionViewModel(section.Title(), [.. section.Fields.Select(f => new FrameFieldViewModel(f, this))])
            : null;
        foreach (var field in Element?.Fields ?? [])
        {
            field.Refresh();
        }
    }

    private void OnSessionChanged(object? sender, EventArgs e)
    {
        var before = Frame;
        Frame = Session.State;
        RefreshFields();
        ShowElement();
        OnPropertyChanged(nameof(IsDirty));
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(CanUndo));
        OnPropertyChanged(nameof(CanRedo));
        OnPropertyChanged(nameof(UndoDescription));
        OnPropertyChanged(nameof(RedoDescription));
        HistoryChanged?.Invoke(this, EventArgs.Empty);
        DirtyChanged?.Invoke(this, EventArgs.Empty);
        TitleChanged?.Invoke(this, EventArgs.Empty);
        if (before.Format.WidthMm != Frame.Format.WidthMm || before.Format.HeightMm != Frame.Format.HeightMm)
        {
            FitRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    private void RefreshFields()
    {
        foreach (var field in Sections.SelectMany(s => s.Fields))
        {
            field.Refresh();
        }
    }
}
