// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Model;
using Dcad.Drawing;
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
    private readonly FrameDrawing _drawing;
    private PlotFrame _shown;

    public PlotFrameEditorViewModel(IUiHost host, FrameEditSession session, string language)
        : this(host, session, language, new FrameDrawing(session))
    {
    }

    private PlotFrameEditorViewModel(IUiHost host, FrameEditSession session, string language, FrameDrawing drawing)
        : base(session, drawing, [.. FrameEditorSections.For(() => host.Library.TitleBlocks).Select(s => SectionViewModel.For(s, session))])
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Session = session;
        Language = language;
        _drawing = drawing;
        _drawing.BlockPlaced += (_, placement) => PlaceBlock(placement);
        BlockGallery = new TitleBlockGalleryViewModel(host, TakeBlock);
        Drawing.FollowObjectSnaps(() => host.DrawingModes.Snap); // SNAP (F3) on the status bar
        _shown = session.State;
        PreviewDocument = host.Store?.Current ?? Dcad.Canvas.Avalonia.PlotFrameThumbnail.Sample();
        PreviewSheet = new Sheet { Id = SheetId.New(), Number = 1, Title = PlotFrameStrings.SampleSheetTitle, PlotFrameId = session.State.Id };
        RefreshAlsoSave();
        RefreshStructure();
    }

    public FrameEditSession Session { get; }

    public string Language { get; }

    /// <summary>CR-36 d: the libraries' title blocks; one is clicked and put on the page, or dragged there.</summary>
    public override TitleBlockGalleryViewModel BlockGallery { get; }

    /// <summary>The block goes to the next press on the page.</summary>
    public void TakeBlock(TitleBlock block)
    {
        ArgumentNullException.ThrowIfNull(block);
        if (Session.IsReadOnly)
        {
            Message = PlotFrameStrings.ReadOnlyFrame;
            return;
        }

        Message = null;
        _drawing.InHand = block;
        Drawing.SetTool(TitleBlockTool.ToolId);
    }

    /// <summary>A card of the gallery is dragged over the page: the block shows where it would go. False when there is nothing to put.</summary>
    public override bool DragOver(string? blockId, Point2 at)
    {
        if (Session.IsReadOnly || blockId is null || _host.Library.TitleBlocks.FirstOrDefault(b => b.Id == blockId) is not { } block)
        {
            return false;
        }

        if (Drawing.Tool?.Id != TitleBlockTool.ToolId || _drawing.InHand?.Id != block.Id)
        {
            TakeBlock(block);
        }

        Drawing.Move(at, ToolModifiers.None);
        return TitleBlockPlacing.Fits(Frame, block);
    }

    /// <summary>The card was dropped at <paramref name="at"/>.</summary>
    public override bool Drop(string? blockId, Point2 at)
    {
        if (!DragOver(blockId, at))
        {
            DragLeft();
            return false;
        }

        Drawing.Press(at, ToolModifiers.None, 1);
        return true;
    }

    /// <summary>The drag went elsewhere: nothing is in hand.</summary>
    public override void DragLeft()
    {
        if (Drawing.Tool?.Id == TitleBlockTool.ToolId)
        {
            Drawing.SetTool(null);
        }
    }

    public override bool OpenAt(Point2 at)
    {
        for (var i = Frame.TitleBlocks.Count - 1; i >= 0; i--) // the one on top first
        {
            if (Frame.BoundsOf(Frame.TitleBlocks[i]).Contains(at))
            {
                return OpenItem(FrameDrawing.PlacementId(Frame, i));
            }
        }

        return false;
    }

    /// <summary>CR-36 d: a placed title block opens in its editor; its Save comes back to this frame.</summary>
    public override bool OpenItem(string itemId)
    {
        if (FrameDrawing.PlacementIndex(Frame, itemId) is not (>= 0 and var index))
        {
            return false;
        }

        TitleBlocks.TitleBlockEditorOpening.OpenPlaced(_host, Session, Frame.TitleBlocks[index].Block);
        return true;
    }

    /// <summary>CR-36 g: the three steps of a new frame, starting from this one.</summary>
    protected override Task DuplicateItemAsync() => Creation.NewPlotFrameViewModel.ShowAsync(_host, Session.State);

    public override void OnShown()
    {
        BlockGallery.Refresh();
        foreach (var section in Sections)
        {
            section.Refresh(); // Update all from library
        }

        RefreshAlsoSave();
        RefreshStructure();
    }

    private void PlaceBlock(TitleBlockPlacement placement)
    {
        _drawing.InHand = null;
        Session.Apply(FrameEdits.AddTitleBlock(placement));
        Drawing.SetTool(null);
        Drawing.Select([FrameDrawing.PlacementId(Frame, Frame.TitleBlocks.Count - 1)]);
    }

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

        var also = HasAlsoSave && AlsoSave ? LibraryHolder() : null;
        Session.MarkSaved();
        var told = Session.Target.IsProject
            ? PlotFrameStrings.Format(PlotFrameStrings.SavedProject, frame.Id)
            : PlotFrameStrings.Format(PlotFrameStrings.Saved, frame.Id, Session.Target.Label);
        _host.Report(told, MessageSeverity.Success);
        if (also is not null)
        {
            SaveToLibrary(frame, also);
        }

        RefreshAlsoSave();
        return Task.FromResult(true);
    }

    /// <summary>CR-36 f: a project's copy of a library frame can go back to that library in the same save - said, never done unasked.</summary>
    protected override string AlsoSaveLabel()
    {
        if (LibraryHolder() is not { } holder)
        {
            return string.Empty;
        }

        var held = _host.Library.PlotFrames.FirstOrDefault(f => f.Id == Session.State.Id && f.SourceLibrary == holder.SourceId);
        var differs = held is not null && held with { SourceLibrary = null } != Session.Baseline with { SourceLibrary = null };
        return PlotFrameStrings.Format(differs ? PlotFrameStrings.AlsoSaveReplaces : PlotFrameStrings.AlsoSaveToLibrary, holder.Label);
    }

    /// <summary>The writable library that holds this frame of the project; null for none, or when a library's frame is edited.</summary>
    private PlotFrameTarget? LibraryHolder() =>
        !Session.Target.IsProject ? null
            : PlotFrameOperations.Targets(_host).FirstOrDefault(t => !t.IsProject && _host.Library.SourcesHavingPlotFrame(Session.State.Id).Contains(t.SourceId!));

    private void SaveToLibrary(PlotFrame frame, PlotFrameTarget library)
    {
        var failed = FrameEditors.Find(_host, PlotFrameEditorDocumentKind.KindId, PlotFrameEditorOpening.Key(library, frame.Id)) is { IsDirty: true }
            ? PlotFrameStrings.Format(PlotFrameStrings.LibraryFrameOpen, library.Label)
            : FrameValidator.Validate(frame, forLibrary: true) is [var problem, ..] ? problem.Message
            : PlotFrameOperations.Save(_host, frame, library);
        Message = failed;
        _host.Report(failed ?? PlotFrameStrings.Format(PlotFrameStrings.Saved, frame.Id, library.Label), failed is null ? MessageSeverity.Success : MessageSeverity.Error);
        if (failed is null && FrameEditors.Find(_host, PlotFrameEditorDocumentKind.KindId, PlotFrameEditorOpening.Key(library, frame.Id)) is PlotFrameEditorViewModel open)
        {
            open.Session.Apply(new FrameEdit(PlotFrameStrings.Format(PlotFrameStrings.AlsoSaveToLibrary, library.Label), _ => frame));
            open.Session.MarkSaved();
        }
    }

    /// <summary>A title block placement shows its place and library actions; an element its fields.</summary>
    protected override SectionViewModel? SectionOf(string id)
    {
        var section = FrameDrawing.IsPlacement(id)
            ? TitleBlockFields.Placement(Session.State, id, () => _host.Library.TitleBlocks, placed => OpenItem(placed))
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
