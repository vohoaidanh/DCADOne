// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.Parts;

/// <summary>P9: the Parts page (<c>PARTS</c>), one tab of every workspace that takes the whole width.</summary>
internal sealed class PartsDocumentKind : IDocumentKind
{
    public const string KindId = "library.parts";

    public string Id => KindId;

    public string Workspace => UiScopes.AllWorkspaces;

    public string Title => LibraryStrings.PartsTitle;

    public string Icon => "library";

    public bool IsPerItem => false;

    public bool UsesWholeWidth => true;

    public IReadOnlyList<string>? RibbonTabs => LibraryRibbonTabs.Manager;

    public object CreateContent(IUiHost host, string? key)
    {
        ArgumentNullException.ThrowIfNull(host);
        return new PartsPageView { DataContext = new PartsPageViewModel(host) };
    }
}
