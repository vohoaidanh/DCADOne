// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.Core;
using Dcad.Core.Model;
using Dcad.Modules.Library.Frames;
using Dcad.Modules.Library.PlotFrames.Editing;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.PlotFrames.Editor;

/// <summary>
/// The plot frame editor (CR-35 step 4, ADR 0022 D2b): the page, drawn as it prints, with the page format in the Properties column and
/// the frame's elements drawn and edited on the page through the shared drawing kit (<see cref="DrawingEditorViewModel{T}"/> over
/// <see cref="FrameDrawing"/>). Thin: every change is an edit of the <see cref="FrameEditSession"/>, the column is the tables
/// <see cref="FrameEditorSections"/> and <see cref="ElementFields"/>, the save is <see cref="PlotFrameOperations.Save"/>.
/// </summary>
public sealed partial class PlotFrameEditorViewModel : DrawingEditorViewModel<PlotFrame>
{
    private readonly IUiHost _host;

    [ObservableProperty]
    private PlotFrame _frame;

    public PlotFrameEditorViewModel(IUiHost host, FrameEditSession session, string language)
        : base(session, new FrameDrawing(session), FrameEditorSections.All)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Language = language;
        _frame = session.State;
        PreviewDocument = host.Store?.Current ?? Dcad.Canvas.Avalonia.PlotFrameThumbnail.Sample();
        PreviewSheet = new Sheet { Id = SheetId.New(), Number = 1, Title = PlotFrameStrings.SampleSheetTitle, PlotFrameId = session.State.Id };
    }

    /// <summary>The paper changed size: the view fits the page again.</summary>
    public event EventHandler? FitRequested;

    public new FrameEditSession Session => (FrameEditSession)base.Session;

    public string Language { get; }

    /// <summary>The project the page is drawn with: the open one, else a small sample.</summary>
    public ProjectDocument PreviewDocument { get; }

    public Sheet PreviewSheet { get; }

    public override string Title => Session.State.NameFor(Language);

    public string TargetLabel => Session.Target.Label;

    /// <summary>Checks the frame and writes it where it came from; false (with the reason in <c>Message</c>) when it could not.</summary>
    public override Task<bool> SaveAsync()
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

    /// <summary>A title block placement shows a note; an element its fields.</summary>
    protected override EditorSection<PlotFrame>? SectionOf(string id) => FrameDrawing.IsPlacement(id)
        ? new EditorSection<PlotFrame>("titleBlock", () => PlotFrameStrings.SectionTitleBlock,
            [EditorFields.ReadOnly<PlotFrame>("hint", () => PlotFrameStrings.SectionTitleBlock, _ => PlotFrameStrings.TitleBlockHint)])
        : base.SectionOf(id);

    protected override void OnStateChanged()
    {
        var before = Frame;
        Frame = Session.State;
        if (before.Format.WidthMm != Frame.Format.WidthMm || before.Format.HeightMm != Frame.Format.HeightMm)
        {
            FitRequested?.Invoke(this, EventArgs.Empty);
        }
    }
}
