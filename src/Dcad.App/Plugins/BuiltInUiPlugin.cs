// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.App.Localization;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.App.Views;
using Dcad.Core;
using Dcad.Modules.Schematic.Pages;
using Dcad.Sdk.Plugins;
using Dcad.Sdk.Ui;

namespace Dcad.App.Plugins;

/// <summary>
/// The app's own views and settings, registered through the same UI contribution interfaces a plugin uses
/// (docs/15-extensibility.md section 2, dogfooding): the sheet view (one tab per sheet) and the General
/// settings page. (The Devices and Wires tables are the Schematic module's document kinds.)
/// </summary>
internal sealed class BuiltInUiPlugin(
    Func<SheetId, SheetEditorViewModel?> sheetEditor,
    AppSettingsStore settingsStore) : IDcadPlugin
{
    public const string SheetViewId = "dcad.sheet";

    public string Id => "dcad.ui";

    public void Register(IPluginRegistry registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        registry.Views.Add(new View(SheetViewId, Strings.ViewSheetTitle, isPerItem: true, openOnStart: false, (host, key) =>
            key is not null && Guid.TryParse(key, out var id) && sheetEditor(new SheetId(id)) is { } editor
                ? new SheetView { Host = host, DataContext = editor }
                : throw new ArgumentException($"No open sheet '{key}'.", nameof(key))));
        registry.SettingsPages.Add(new SettingsPage("dcad.general", Strings.SettingsGeneralTitle, () => new GeneralSettingsView { DataContext = new GeneralSettingsViewModel(settingsStore) }));
    }

    private sealed class View(string id, string title, bool isPerItem, bool openOnStart, Func<IUiHost, string?, object> create) : IViewContribution
    {
        public string Id => id;

        public string Title => title;

        public bool IsPerItem => isPerItem;

        public bool OpenOnStart => openOnStart;

        public object CreateContent(IUiHost host, string? key) => create(host, key);
    }

    private sealed class SettingsPage(string id, string title, Func<object> create) : ISettingsPage
    {
        public string Id => id;

        public string Title => title;

        public object CreateContent(IUiHost host) => create();
    }
}
