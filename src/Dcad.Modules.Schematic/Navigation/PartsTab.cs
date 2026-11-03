// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Modules.Schematic.Pages;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Navigation;

/// <summary>The Parts tab of the left column (SC-NAV-03): the library, to place from.</summary>
public sealed class PartsTab : INavigationTabContribution
{
    public const string TabId = "schematic.parts";

    public string Id => TabId;

    public string Workspace => SchematicModule.WorkspaceId;

    public string Title => SchematicStrings.PartsTabTitle;

    public string Icon => "local_library";

    public int Order => 10;

    /// <summary>Created once per host, when the tab is first shown.</summary>
    public object CreateContent(IUiHost host) => new PartsTabView(SchematicPages.For(host)) { DataContext = new PartsTabViewModel(host) };
}
