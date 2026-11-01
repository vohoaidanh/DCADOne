// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.App.Localization;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.App.Views;
using Dcad.Sdk.Plugins;
using Dcad.Sdk.Ui;

namespace Dcad.App.Plugins;

/// <summary>
/// The app's own settings, registered through the same UI contribution interfaces a plugin uses
/// (docs/15-extensibility.md section 2, dogfooding): the General settings page and the shell's ribbon parts (View
/// groups, Help tab). (The schematic pages and the Devices and Wires tables are the Schematic module's document kinds,
/// its ribbon tabs the module's ribbon.)
/// </summary>
internal sealed class BuiltInUiPlugin(AppSettingsStore settingsStore) : IDcadPlugin
{
    public string Id => "dcad.ui";

    public void Register(IPluginRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        registry.Ribbons.Add(new Ribbon.ShellRibbon());
        registry.SettingsPages.Add(new SettingsPage(
            "dcad.general",
            Strings.SettingsGeneralTitle,
            () => new GeneralSettingsView { DataContext = new GeneralSettingsViewModel(settingsStore) },
            () => GeneralSettingsViewModel.Reset(settingsStore)));
    }

    private sealed class SettingsPage(string id, string title, Func<object> create, Action reset) : ISettingsPage
    {
        public string Id => id;

        public string Title => title;

        public bool CanReset => true;

        public object CreateContent(IUiHost host) => create();

        public void Reset(IUiHost host) => reset();
    }
}
