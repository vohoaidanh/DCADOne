// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Model;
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
/// The plot frame editor (CR-35 step 4): the page, drawn as it prints, with the page format in the Properties column. Thin: every
/// change is an <see cref="IFrameEdit"/> of the <see cref="FrameEditSession"/>, the column is the table <see cref="FrameEditorSections"/>,
/// the save is <see cref="PlotFrameOperations.Save"/>. The elements, the tools and the title block editor join in the next steps.
/// </summary>
public sealed partial class PlotFrameEditorViewModel : ObservableObject, IEditHistory, ISaveableDocument, IDocumentTitle
{
    private readonly IUiHost _host;

    [ObservableProperty]
    private PlotFrame _frame;

    [ObservableProperty]
    private string? _message;

    public PlotFrameEditorViewModel(IUiHost host, FrameEditSession session, string language)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Session = session ?? throw new ArgumentNullException(nameof(session));
        Language = language;
        _frame = session.State;
        Sections = [.. FrameEditorSections.All.Select(s => new FrameSectionViewModel(s.Title(), [.. s.Fields.Select(f => new FrameFieldViewModel(f, this))]))];
        PreviewDocument = host.Store?.Current ?? Dcad.Canvas.Avalonia.PlotFrameThumbnail.Sample();
        PreviewSheet = new Sheet { Id = SheetId.New(), Number = 1, Title = PlotFrameStrings.SampleSheetTitle, PlotFrameId = session.State.Id };
        Session.Changed += OnSessionChanged;
        RefreshFields();
    }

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

    private void OnSessionChanged(object? sender, EventArgs e)
    {
        var before = Frame;
        Frame = Session.State;
        RefreshFields();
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
