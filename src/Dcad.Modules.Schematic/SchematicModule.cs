// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Modules.Schematic.Bom;
using Dcad.Modules.Schematic.Devices;
using Dcad.Modules.Schematic.Navigation;
using Dcad.Modules.Schematic.Pages;
using Dcad.Modules.Schematic.Ribbon;
using Dcad.Modules.Schematic.Wires;
using Dcad.Sdk.Plugins;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic;

/// <summary>
/// The built-in Schematic workspace (ADR 0016, D-36), registered through the Sdk module contracts like any plugin.
/// U2.5 moves the M5 Schematic features here slice by slice: the workspace (whose id is also the scope of the
/// schematic's typed commands, docs/ui SH-25), the schematic pages with their commands, and the Devices, Wires and
/// bill of materials tables.
/// </summary>
public sealed class SchematicModule : IDcadPlugin
{
    /// <summary>The workspace id, also the command scope of the schematic commands.</summary>
    public const string WorkspaceId = "schematic";

    public string Id => "dcad.modules.schematic";

    public void Register(IPluginRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        registry.Workspaces.Add(new SchematicWorkspace());
        registry.DocumentKinds.Add(new PageDocumentKind());
        registry.DocumentKinds.Add(new DevicesDocumentKind());
        registry.DocumentKinds.Add(new WiresDocumentKind());
        registry.DocumentKinds.Add(new BomDocumentKind());
        registry.DocumentKinds.Add(new Electrical.IoListDocumentKind()); // CR-31
        registry.DocumentKinds.Add(new Electrical.PinoutDocumentKind());
        registry.DocumentKinds.Add(new Electrical.NetworksDocumentKind());
        registry.Ribbons.Add(new SchematicRibbon());
        registry.NavigationTabs.Add(new PaletteTab());
        registry.NavigationTabs.Add(new ProjectTab());
        registry.NavigationTabs.Add(new DesignTab());
        registry.PropertySections.Add(new Properties.SchematicPropertySections());
        registry.Panels.Add(new Pages.FindResultsPanel()); // DP-G3: an Output tab
        foreach (var page in Settings.SchematicSettingsPages.All)
        {
            registry.SettingsPages.Add(page); // DP-G2: ST-03 to ST-07
        }

        foreach (var command in PageCommands.All())
        {
            registry.Commands.Add(command);
        }
    }

    private sealed class SchematicWorkspace : IWorkspaceContribution
    {
        public string Id => WorkspaceId;

        public string Title => SchematicStrings.WorkspaceTitle;

        public string Icon => "wire";

        public int Order => 0;

        public IReadOnlyList<string> DocumentKinds =>
            [PageDocumentKind.KindId, DevicesDocumentKind.KindId, WiresDocumentKind.KindId, BomDocumentKind.KindId, Electrical.IoListDocumentKind.KindId,
                Electrical.PinoutDocumentKind.KindId, Electrical.NetworksDocumentKind.KindId];

        /// <summary>The left column (CR-10, D-63, CR-55): what is placed, the pages, the device tree.</summary>
        public IReadOnlyList<string> NavigationTabs => [PaletteTab.TabId, ProjectTab.TabId, DesignTab.TabId];
    }
}
