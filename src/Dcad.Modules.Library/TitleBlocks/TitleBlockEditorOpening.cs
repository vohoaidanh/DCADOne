// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;
using Dcad.Modules.Library.Frames;
using Dcad.Modules.Library.PlotFrames;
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
        var holders = host.Library.SourcesHavingTitleBlock(id);
        var writable = PlotFrameOperations.Targets(host).Where(t => !t.IsProject).Select(t => t.SourceId!).ToHashSet(StringComparer.Ordinal);
        var source = holders.FirstOrDefault(writable.Contains) ?? (holders.Count > 0 ? holders[0] : null);
        if (source is null)
        {
            host.Report(PlotFrameStrings.Format(PlotFrameStrings.NoSuchTitleBlock, id), MessageSeverity.Warning);
            return;
        }

        host.OpenView(TitleBlockEditorDocumentKind.KindId, Key(source, id));
    }

    /// <summary>The command <c>NEWTITLEBLOCK &lt;namespace/name&gt;</c>: a new block in the first writable library, opened in the editor.</summary>
    public static void New(IUiHost host, string? blockId)
    {
        ArgumentNullException.ThrowIfNull(host);
        var id = blockId?.Trim() ?? string.Empty;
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

    /// <summary>
    /// The session a tab starts with: the block as its library holds it (read-only when that library cannot be written to), or a new
    /// one - the standard block's size, nothing drawn - when it is not there yet (it is then dirty, so it can be saved).
    /// </summary>
    public static TitleBlockEditSession Session(IUiHost host, string? key)
    {
        ArgumentNullException.ThrowIfNull(host);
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

    public bool ClosesWithProject(string? key) => false;

    public object CreateContent(IUiHost host, string? key)
    {
        ArgumentNullException.ThrowIfNull(host);
        var editor = new TitleBlockEditorViewModel(host, TitleBlockEditorOpening.Session(host, key));
        FrameEditors.Register(host, KindId, key, editor);
        return new DrawingEditorView { DataContext = editor };
    }
}
