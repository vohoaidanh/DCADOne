// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Navigation;

/// <summary>The Insert tab of the left column (CR-55): the symbols in sight beside the page, a click takes one in hand.</summary>
public sealed class PaletteTab : INavigationTabContribution
{
    public const string TabId = "schematic.palette";

    public string Id => TabId;

    public string Workspace => SchematicModule.WorkspaceId;

    public string Title => SchematicStrings.PaletteTabTitle;

    public string Icon => "symbol";

    public int Order => -10;

    /// <summary>Created once per host, when the tab is first shown.</summary>
    public object CreateContent(IUiHost host)
    {
        Avalonia.Threading.Dispatcher.UIThread.VerifyAccess(); // said before a control is half made
        return new PaletteTabView { DataContext = new PaletteViewModel(host) };
    }
}
