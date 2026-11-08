// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Modules.Schematic.Pages;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Navigation;

/// <summary>The Symbols tab of the left column (CR-07, Step S2): standard IEC and project symbols to place from.</summary>
public sealed class SymbolsTab : INavigationTabContribution
{
    public const string TabId = "schematic.symbols";

    public string Id => TabId;

    public string Workspace => SchematicModule.WorkspaceId;

    public string Title => SchematicStrings.SymbolsTabTitle;

    public string Icon => "developer_board";

    public int Order => 7;

    /// <summary>Created once per host, when the tab is first shown.</summary>
    public object CreateContent(IUiHost host) => new SymbolsTabView(SchematicPages.For(host)) { DataContext = new SymbolsTabViewModel(host) };
}

