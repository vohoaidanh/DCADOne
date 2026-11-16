// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.App.Settings;
using Dcad.Modules.Library;
using Dcad.Modules.Schematic;
using Dcad.Plugins.DrcBasic;
using Dcad.Plugins.Excel;
using Dcad.Sdk.Plugins;

namespace Dcad.App.Plugins;

/// <summary>
/// The composition root (D-75): the one place the App names a bundled module. Everything else in the shell finds the
/// modules through the Sdk contracts they register, like any plugin, so a module can change - or be left out - without
/// touching the shell (an architecture test keeps it so).
/// </summary>
internal static class BundledModules
{
    /// <summary>The workspace the shell starts in.</summary>
    public const string StartWorkspace = SchematicModule.WorkspaceId;

    /// <summary>The bundled modules and built-in plugins, in registration order (the given plugins come after).</summary>
    public static IEnumerable<IDcadPlugin> Create(AppSettingsStore settings, ViewModels.MainWindowViewModel shell) =>
    [
        new SchematicModule(),
        new BuiltInUiPlugin(settings, shell),
        new BasicDrcPlugin(),
        new LibraryModule(),
        new ExcelPlugin(),
    ];
}
