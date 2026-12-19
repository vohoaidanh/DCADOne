// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Model;
using Dcad.Drawing;
using Dcad.Modules.Library.Frames;
using Dcad.Modules.Library.PlotFrames;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.TitleBlocks;

/// <summary>
/// The title block editor (CR-35 step 7, ADR 0022 D3): the block on a page its own size, its elements drawn and edited with the shared
/// drawing kit - the second host after the plot frame editor, on the same <see cref="ElementDrawing{T}"/>, fields and view. Its size and
/// description are in the Properties column (<see cref="TitleBlockEditorSections"/>); the save writes the library file.
/// </summary>
public sealed class TitleBlockEditorViewModel : DrawingEditorViewModel
{
    private readonly IUiHost _host;
    private TitleBlock? _pageOf;
    private PlotFrame? _page;
    private Rect2 _extent;

    public TitleBlockEditorViewModel(IUiHost host, TitleBlockEditSession session)
        : base(session, MakeHost(session), [.. TitleBlockEditorSections.All.Select(s => SectionViewModel.For(s, session))])
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Session = session;
        Drawing.FollowObjectSnaps(() => host.DrawingModes.Snap); // SNAP (F3) on the status bar
        _extent = TitleBlockPage.Extent(session.State);
        PreviewDocument = host.Store?.Current ?? Dcad.Canvas.Avalonia.PlotFrameThumbnail.Sample();
        PreviewSheet = new Sheet { Id = SheetId.New(), Number = 1, Title = PlotFrameStrings.SampleSheetTitle, PlotFrameId = session.State.Id };
        FieldList = new TitleBlockFieldsViewModel(session, TakeField, text => Message = text);
        Drawing.Changed += (_, _) =>
        {
            if (Drawing.Tool?.Id != DrawTools.Text)
            {
                FieldList.InHand = null; // Esc, or another tool
            }
        };
        RefreshStructure();
    }

    /// <summary>CR-46: the fields the block can print, ticked when it does.</summary>
    public override TitleBlockFieldsViewModel FieldList { get; }

    protected override string? HandPrompt =>
        FieldList?.InHand is { } held ? PlotFrameStrings.Format(PlotFrameStrings.FieldPlacePrompt, Dcad.Sdk.Library.FrameFieldNames.Of(held)) : null;

    protected override bool PlaceInHand(Point2 at)
    {
        if (FieldList.InHand is not { } field)
        {
            return false;
        }

        FieldList.InHand = null;
        Session.Apply(TitleBlockFieldEdits.Place(field, at));
        Drawing.SetTool(null);
        return true;
    }

    /// <summary>A field in hand goes to the next click, which is the text tool's; null lets go.</summary>
    private void TakeField(FrameField? field)
    {
        Drawing.SetTool(null);
        if (field is not null)
        {
            Drawing.SetTool(DrawTools.Text);
        }

        FieldList.InHand = field;
        OnPropertyChanged(nameof(Hint));
    }

    public TitleBlockEditSession Session { get; }

    /// <summary>The block as it is now.</summary>
    public TitleBlock Block => Session.State;

    public override PlotFrame Page
    {
        get
        {
            if (!ReferenceEquals(_pageOf, Session.State))
            {
                _pageOf = Session.State;
                _page = TitleBlockPage.For(Session.State);
            }

            return _page!;
        }
    }

    public override ProjectDocument PreviewDocument { get; }

    public override Sheet PreviewSheet { get; }

    public override Rect2 Extent => _extent;

    public override string Title => Session.State.Id;

    public override string TargetLabel => Session.Target.Label;

    /// <summary>Checks the block and writes it to its library; false (with the reason in <c>Message</c>) when it could not.</summary>
    public override Task<bool> SaveAsync()
    {
        Message = null;
        var block = Session.State with { SourceLibrary = null };
        if (FrameValidator.Validate(block, forLibrary: true) is [var problem, ..])
        {
            return Refused(problem.Message);
        }

        if (Session.Target.SourceId is not { } source)
        {
            return Refused(PlotFrameStrings.NoWritableLibrary);
        }

        var saved = _host.Library.SaveTitleBlock(source, block);
        if (!saved.Succeeded)
        {
            return Refused(saved.Error ?? PlotFrameStrings.NoWritableLibrary);
        }

        Session.MarkSaved();
        _host.Report(PlotFrameStrings.Format(PlotFrameStrings.SavedTitleBlock, block.Id, Session.Target.Label), MessageSeverity.Success);
        return Task.FromResult(true);
    }

    protected override SectionViewModel? SectionOf(string id) =>
        ElementFields.For(TitleBlockEdits.Elements, Session.State, id) is { } section ? SectionViewModel.For(section, Session) : null;

    /// <summary>CR-36 c: the block and its size, then its elements.</summary>
    protected override IEnumerable<StructureNode> BuildStructure()
    {
        var block = Session.State;
        yield return new StructureNode(null, PlotFrameStrings.StructureBlock,
            string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{block.WidthMm:0.#} × {block.HeightMm:0.#} mm"));
        foreach (var node in StructureNode.Elements(block.Elements))
        {
            yield return node;
        }
    }

    protected override void OnStateChanged()
    {
        FieldList.Refresh();
        var extent = TitleBlockPage.Extent(Session.State);
        if (extent != _extent)
        {
            _extent = extent;
            RequestFit();
        }
    }

    private static ElementDrawing<TitleBlock> MakeHost(TitleBlockEditSession session) =>
        new(session, TitleBlockEdits.Elements, TitleBlockPage.Extent);

    private Task<bool> Refused(string message)
    {
        Message = message;
        _host.Report(message, MessageSeverity.Error);
        return Task.FromResult(false);
    }
}
