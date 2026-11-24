// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.PlotFrames;

/// <summary>CR-34 T3: the page of templates, one tab of every workspace that takes the whole width (the Library Manager's neighbour).</summary>
internal sealed class PlotFramesDocumentKind : IDocumentKind
{
    public const string KindId = "library.plotframes";

    public string Id => KindId;

    public string Workspace => UiScopes.AllWorkspaces;

    public string Title => PlotFrameStrings.Title;

    public string Icon => "page";

    public bool IsPerItem => false;

    public bool UsesWholeWidth => true;

    public IReadOnlyList<string>? RibbonTabs => LibraryRibbonTabs.Manager;

    public object CreateContent(IUiHost host, string? key)
    {
        ArgumentNullException.ThrowIfNull(host);
        return new PlotFramesView { DataContext = new PlotFramesViewModel(host) };
    }
}
