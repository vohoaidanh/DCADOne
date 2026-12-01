// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Model;
using Dcad.Modules.Library.Frames;
using Dcad.Modules.Library.PlotFrames.Editing;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.PlotFrames.Editor;

/// <summary>
/// The plot frame editor (CR-35 step 4, ADR 0022 D2b): the page, drawn as it prints, with the page format in the Properties column and
/// the frame's elements drawn and edited on the page through the shared drawing kit (<see cref="DrawingEditorViewModel"/> over
/// <see cref="FrameDrawing"/>). Thin: every change is an edit of the <see cref="FrameEditSession"/>, the column is the tables
/// <see cref="FrameEditorSections"/> and <see cref="ElementFields"/>, the save is <see cref="PlotFrameOperations.Save"/>.
/// </summary>
public sealed class PlotFrameEditorViewModel : DrawingEditorViewModel
{
    private readonly IUiHost _host;
    private PlotFrame _shown;

    public PlotFrameEditorViewModel(IUiHost host, FrameEditSession session, string language)
        : base(session, new FrameDrawing(session), [.. FrameEditorSections.For(() => host.Library.TitleBlocks).Select(s => SectionViewModel.For(s, session))])
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Session = session;
        Language = language;
        Drawing.FollowObjectSnaps(() => host.DrawingModes.Snap); // SNAP (F3) on the status bar
        _shown = session.State;
        PreviewDocument = host.Store?.Current ?? Dcad.Canvas.Avalonia.PlotFrameThumbnail.Sample();
        PreviewSheet = new Sheet { Id = SheetId.New(), Number = 1, Title = PlotFrameStrings.SampleSheetTitle, PlotFrameId = session.State.Id };
        RefreshStructure();
    }

    public FrameEditSession Session { get; }

    public string Language { get; }

    /// <summary>The frame as it is now.</summary>
    public PlotFrame Frame => Session.State;

    public override PlotFrame Page => Session.State;

    public override ProjectDocument PreviewDocument { get; }

    public override Sheet PreviewSheet { get; }

    public override Rect2 Extent => new(0, 0, Frame.Format.WidthMm, Frame.Format.HeightMm);

    public override string Title => Session.State.NameFor(Language);

    public override string TargetLabel => Session.Target.Label;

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

    /// <summary>A title block placement shows its place and library actions; an element its fields.</summary>
    protected override SectionViewModel? SectionOf(string id)
    {
        var section = FrameDrawing.IsPlacement(id)
            ? TitleBlockFields.Placement(Session.State, id, () => _host.Library.TitleBlocks)
            : ElementFields.For(FrameEdits.Elements, Session.State, id);
        return section is null ? null : SectionViewModel.For(section, Session);
    }

    /// <summary>CR-36 c: page format, the title blocks with their state against the library, then the elements.</summary>
    protected override IEnumerable<StructureNode> BuildStructure()
    {
        var frame = Session.State;
        var f = frame.Format;
        yield return new StructureNode(null, PlotFrameStrings.SectionPageFormat,
            string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{f.Paper} · {f.WidthMm:0.#} × {f.HeightMm:0.#} mm · {f.Grid.Columns} × {f.Grid.Rows}"));
        yield return new StructureNode(null, PlotFrameStrings.SectionTitleBlocks, frame.TitleBlocks.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
        var library = _host.Library.TitleBlocks;
        var outdated = FrameEdits.Outdated(frame, library).ToHashSet();
        for (var i = 0; i < frame.TitleBlocks.Count; i++)
        {
            var block = frame.TitleBlocks[i].Block;
            var state = outdated.Contains(i) ? PlotFrameStrings.StructureNewerInLibrary
                : library.Any(b => b.Id == block.Id) ? PlotFrameStrings.StructureAsInLibrary
                : PlotFrameStrings.StructureOwnCopy;
            yield return new StructureNode(FrameDrawing.PlacementId(frame, i), string.IsNullOrWhiteSpace(block.Description) ? block.Id : block.Description, state);
        }

        foreach (var node in StructureNode.Elements(frame.Elements))
        {
            yield return node;
        }
    }

    protected override void OnStateChanged()
    {
        var before = _shown;
        _shown = Session.State;
        if (before.Format.WidthMm != _shown.Format.WidthMm || before.Format.HeightMm != _shown.Format.HeightMm)
        {
            RequestFit();
        }
    }
}
