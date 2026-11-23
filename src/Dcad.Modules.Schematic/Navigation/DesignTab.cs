// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Navigation;

/// <summary>The Design tab of the left column (SC-NAV-02, SC-NAV-04): devices hierarchy and signals.</summary>
public sealed class DesignTab : INavigationTabContribution
{
    public const string TabId = "schematic.design";

    public string Id => TabId;

    public string Workspace => SchematicModule.WorkspaceId;

    public string Title => SchematicStrings.DesignTabTitle;

    public string Icon => "show-in-design";

    public int Order => 5;

    /// <summary>Created once per host, when the tab is first shown.</summary>
    public object CreateContent(IUiHost host) => new DesignTabView { DataContext = new DesignTabViewModel(host) };
}

