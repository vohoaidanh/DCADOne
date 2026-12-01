// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Modules.Library.Frames;
using Dcad.Modules.Library.PlotFrames.Editor;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.PlotFrames;

/// <summary>CR-35 step 4: the plot frame editor, one tab per frame and place, in every workspace. A tab on the project's own copy closes
/// with the project; one on a library's frame stays.</summary>
internal sealed class PlotFrameEditorDocumentKind : IDocumentKind
{
    public const string KindId = "library.plotframe";

    public string Id => KindId;

    public string Workspace => UiScopes.AllWorkspaces;

    public string Title => PlotFrameStrings.EditorTitle;

    public string Icon => "page";

    public bool IsPerItem => true;

    public bool UsesWholeWidth => true;

    public IReadOnlyList<string>? RibbonTabs => LibraryRibbonTabs.Editor;

    public bool ClosesWithProject(string? key) => PlotFrameEditorOpening.ParseKey(key)?.SourceId is null;

    public object CreateContent(IUiHost host, string? key)
    {
        ArgumentNullException.ThrowIfNull(host);
        var editor = new PlotFrameEditorViewModel(host, PlotFrameEditorOpening.Session(host, key), PlotFrameEditorOpening.Language);
        FrameEditors.Register(host, KindId, key, editor);
        return new DrawingEditorView { DataContext = editor };
    }
}
