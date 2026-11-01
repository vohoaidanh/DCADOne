// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Navigation;

/// <summary>The Project tab of the left column (SC-NAV-01, REP-14): the project's pages and devices.</summary>
public sealed class ProjectTab : INavigationTabContribution
{
    public const string TabId = "schematic.project";

    public string Id => TabId;

    public string Workspace => SchematicModule.WorkspaceId;

    public string Title => SchematicStrings.ProjectTabTitle;

    public string Icon => "folder_open";

    public int Order => 0;

    /// <summary>Created once per host, when the tab is first shown.</summary>
    public object CreateContent(IUiHost host) => new ProjectTabView { DataContext = new ProjectTabViewModel(host) };
}
