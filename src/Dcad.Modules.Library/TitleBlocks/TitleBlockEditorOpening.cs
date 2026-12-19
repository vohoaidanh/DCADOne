// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;
using Dcad.Modules.Library.Frames;
using Dcad.Modules.Library.PlotFrames;
using Dcad.Modules.Library.PlotFrames.Editing;
using Dcad.Modules.Library.PlotFrames.Editor;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.TitleBlocks;

/// <summary>
/// CR-35 step 7: how a title block editor tab is named and opened. A tab is one block in one library, so its key is
/// <c>&lt;library id&gt;|&lt;block id&gt;</c>, as a plot frame's is.
/// </summary>
public static class TitleBlockEditorOpening
{
    public static string Key(string sourceId, string blockId) => sourceId + "|" + blockId;

    /// <summary>The library and the id a key names; null for a key that is neither.</summary>
    public static (string SourceId, string BlockId)? ParseKey(string? key)
    {
        if (key is null || key.IndexOf('|', StringComparison.Ordinal) is not (> 0 and var cut) || cut == key.Length - 1)
        {
            return null;
        }

        return (key[..cut], key[(cut + 1)..]);
    }

    /// <summary>The command <c>EDITTITLEBLOCK &lt;id&gt;</c>: the first writable library holding it, else the library it is read from (read-only).</summary>
    public static void OpenById(IUiHost host, string? blockId)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (string.IsNullOrWhiteSpace(blockId))
        {
            host.Report(PlotFrameStrings.NeedATitleBlockId, MessageSeverity.Warning);
            return;
        }

        var id = blockId.Trim();
        var source = WritableHolder(host, id) ?? (host.Library.SourcesHavingTitleBlock(id) is [var first, ..] ? first : null);
        if (source is null)
        {
            host.Report(PlotFrameStrings.Format(PlotFrameStrings.NoSuchTitleBlock, id), MessageSeverity.Warning);
            return;
        }

        host.OpenView(TitleBlockEditorDocumentKind.KindId, Key(source, id));
    }

    /// <summary>
    /// CR-36 d: a title block placed on the plot frame of <paramref name="frame"/>. One a library of the user's holds opens there (its
    /// Save updates the frames that use it); any other - drawn for this frame, or shipped with dcad - is edited as the frame's own copy,
    /// under an id of its own, so an update from the library never overwrites it.
    /// </summary>
    public static void OpenPlaced(IUiHost host, FrameEditSession frame, TitleBlock block)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(block);
        if (frame.IsReadOnly || WritableHolder(host, block.Id) is not null)
        {
            OpenById(host, block.Id);
            return;
        }

        var key = HomePrefix + PlotFrameEditorOpening.Key(frame.Target, frame.State.Id) + "|" + OwnId(host, frame.State, block);
        host.OpenView(TitleBlockEditorDocumentKind.KindId, key);
    }

    /// <summary>The tab's plot frame is the project's, so the tab goes with the project.</summary>
    public static bool IsOfProject(string? key) => key is not null && key.StartsWith(HomePrefix + "|", StringComparison.Ordinal);

    /// <summary>The id a frame's own copy of a block has: the block's when no library holds it, else one made from the frame's id
    /// (<c>acme/a3</c> and <c>dcad/iso7200</c> give <c>acme/a3-iso7200</c>).</summary>
    public static string OwnId(IUiHost host, PlotFrame frame, TitleBlock block)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(block);
        if (host.Library.TitleBlocks.All(b => b.Id != block.Id))
        {
            return block.Id;
        }

        var own = (frame.Id + "-" + block.Id[(block.Id.LastIndexOf('/') + 1)..]).ToLowerInvariant();
        return own.Contains('/', StringComparison.Ordinal) ? own : "mine/" + own;
    }

    private const string HomePrefix = "@";

    private static string? WritableHolder(IUiHost host, string blockId)
    {
        var writable = PlotFrameOperations.Targets(host).Where(t => !t.IsProject).Select(t => t.SourceId!).ToHashSet(StringComparer.Ordinal);
        return host.Library.SourcesHavingTitleBlock(blockId).FirstOrDefault(writable.Contains);
    }

    /// <summary>The session on a plot frame's own copy; the frame's tab must be open.</summary>
    private static TitleBlockEditSession PlacedSession(IUiHost host, string key)
    {
        var cut = key.LastIndexOf('|');
        var (frameKey, ownId) = (key[HomePrefix.Length..cut], key[(cut + 1)..]);
        var frame = FrameEditors.Find(host, PlotFrameEditorDocumentKind.KindId, frameKey) as PlotFrameEditorViewModel;
        var placed = frame?.Frame.TitleBlocks.Select(p => p.Block).FirstOrDefault(b => b.Id == ownId || OwnId(host, frame.Frame, b) == ownId);
        var label = PlotFrameStrings.Format(PlotFrameStrings.InPlotFrame, frame?.Title ?? PlotFrameEditorOpening.ParseKey(frameKey)?.FrameId ?? frameKey);
        var standard = StandardTitleBlock.Create();
        var block = (placed ?? new TitleBlock { Id = ownId, WidthMm = standard.WidthMm, HeightMm = standard.HeightMm }) with { Id = ownId, SourceLibrary = null };
        return new TitleBlockEditSession(block, new PlotFrameTarget(null, label), readOnly: placed is null || frame!.IsReadOnly)
        {
            Home = new TitleBlockHome(frameKey, placed?.Id ?? ownId),
        };
    }

    /// <summary>The command <c>NEWTITLEBLOCK &lt;namespace/name&gt;</c>: a new block in the first writable library, opened in the editor.</summary>
    public static void New(IUiHost host, string? blockId)
    {
        ArgumentNullException.ThrowIfNull(host);
        var id = blockId?.Trim() ?? string.Empty;
        if (!id.Contains('/', StringComparison.Ordinal))
        {
            // A plain name: the id is made from it and the library's namespace, as a new plot frame's is (CR-36 b).
            id = PlotFrames.Creation.NewPlotFrameViewModel.SuggestId(id, PlotFrameOperations.Targets(host).FirstOrDefault(t => !t.IsProject), id);
        }

        if (!FrameValidator.IsLibraryId(id))
        {
            host.Report(PlotFrameStrings.NeedANewTitleBlockId, MessageSeverity.Warning);
            return;
        }

        if (host.Library.SourcesHavingTitleBlock(id).Count > 0)
        {
            host.Report(PlotFrameStrings.Format(PlotFrameStrings.TitleBlockExists, id), MessageSeverity.Warning);
            return;
        }

        if (PlotFrameOperations.Targets(host).FirstOrDefault(t => !t.IsProject) is not { SourceId: { } source })
        {
            host.Report(PlotFrameStrings.NoWritableLibrary, MessageSeverity.Warning);
            return;
        }

        host.OpenView(TitleBlockEditorDocumentKind.KindId, Key(source, id));
    }

    /// <summary>A copy of <paramref name="block"/>, <c>&lt;id&gt;-copy</c>, saved in the first library that can be written to and opened;
    /// null when done, else why not.</summary>
    public static string? Duplicate(IUiHost host, TitleBlock block)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(block);
        if (PlotFrameOperations.Targets(host).FirstOrDefault(t => !t.IsProject) is not { SourceId: { } source } target)
        {
            return PlotFrameStrings.NoWritableLibrary;
        }

        var wanted = block.Id + "-copy";
        var id = wanted;
        for (var n = 2; host.Library.SourcesHavingTitleBlock(id).Count > 0; n++)
        {
            id = wanted + "-" + n.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        var saved = host.Library.SaveTitleBlock(source, block with { Id = id, SourceLibrary = null });
        if (!saved.Succeeded)
        {
            return saved.Error ?? PlotFrameStrings.NoWritableLibrary;
        }

        host.Report(PlotFrameStrings.Format(PlotFrameStrings.DuplicatedTitleBlock, id, target.Label), MessageSeverity.Success);
        host.OpenView(TitleBlockEditorDocumentKind.KindId, Key(source, id));
        return null;
    }

    /// <summary>
    /// The session a tab starts with: the block as its library holds it (read-only when that library cannot be written to), or a new
    /// one - the standard block's size, nothing drawn - when it is not there yet (it is then dirty, so it can be saved).
    /// </summary>
    public static TitleBlockEditSession Session(IUiHost host, string? key)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (key is not null && key.StartsWith(HomePrefix, StringComparison.Ordinal))
        {
            return PlacedSession(host, key);
        }

        var (sourceId, id) = ParseKey(key) ?? (string.Empty, "new/title-block");
        var writable = PlotFrameOperations.Targets(host).FirstOrDefault(t => t.SourceId == sourceId);
        var label = host.Library.Sources.FirstOrDefault(s => s.Id == sourceId)?.Name ?? sourceId;
        var held = host.Library.TitleBlocks.FirstOrDefault(b => b.Id == id && b.SourceLibrary == sourceId);
        var standard = StandardTitleBlock.Create();
        var block = held ?? new TitleBlock { Id = id, WidthMm = standard.WidthMm, HeightMm = standard.HeightMm };
        return new TitleBlockEditSession(block with { SourceLibrary = null }, writable ?? new PlotFrameTarget(sourceId, label), readOnly: writable is null, isNew: held is null);
    }
}

/// <summary>CR-35 step 7: the title block editor, one tab per block and library, in every workspace; it stays open with no project.</summary>
internal sealed class TitleBlockEditorDocumentKind : IDocumentKind
{
    public const string KindId = "library.titleblock";

    public string Id => KindId;

    public string Workspace => UiScopes.AllWorkspaces;

    public string Title => PlotFrameStrings.TitleBlockEditorTitle;

    public string Icon => "page";

    public bool IsPerItem => true;

    public bool UsesWholeWidth => true;

    public IReadOnlyList<string>? RibbonTabs => LibraryRibbonTabs.Editor;

    public bool ClosesWithProject(string? key) => TitleBlockEditorOpening.IsOfProject(key);

    public object CreateContent(IUiHost host, string? key)
    {
        ArgumentNullException.ThrowIfNull(host);
        var editor = new TitleBlockEditorViewModel(host, TitleBlockEditorOpening.Session(host, key));
        FrameEditors.Register(host, KindId, key, editor);
        return new DrawingEditorView { DataContext = editor };
    }
}
