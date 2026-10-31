// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Dcad.App.Plugins;
using Dcad.App.Selection;
using Dcad.App.ViewModels;
using Dcad.Modules.Schematic.Devices;
using Dcad.Sdk.Ui;
using Dock.Model.Core;

namespace Dcad.App.Tests;

/// <summary>Reaching module document tabs from a shell, and a host for module view models tested on their own.</summary>
internal static class ShellTestExtensions
{
    /// <summary>The view model of the Devices tab (open on start; a module document since U2.5).</summary>
    public static DeviceGridViewModel DeviceGrid(this MainWindowViewModel shell)
    {
        var tab = Dockables(shell.Layout).Single(d => d.Id == "View:" + DevicesDocumentKind.KindId);
        var content = Assert.IsType<Func<IServiceProvider, object>>(((Dock.Model.Avalonia.Controls.Document)tab).Content)(null!);
        var grid = Assert.IsType<DeviceGridViewModel>(((StyledElement)content).DataContext);
        if (Avalonia.Controls.TopLevel.GetTopLevel((Visual)content) is null)
        {
            // A shell without a window: the shell marked the never-attached tab hidden, so the grid would stop
            // following edits after this first read. Treat it as on screen, like the tab a test drives.
            grid.IsShown = true;
        }

        return grid;
    }

    /// <summary>The host a module sees, over a session and a shared selection, without a shell.</summary>
    public static IUiHost Host(ProjectSessionViewModel session, SelectionModel? selection = null) =>
        new UiHost(session, selection ?? new SelectionModel(), new CommandLineViewModel(session), new NoShell());

    /// <summary>No window: tabs open nowhere and nothing is drawn.</summary>
    private sealed class NoShell : IShellViews
    {
        public void OpenView(string viewId, string? key)
        {
        }

        public void CloseView(string viewId, string? key)
        {
        }

        public bool RevealSelection() => false;

        public Task ShowDialogAsync(object dialog) => Task.CompletedTask;
    }

    private static IEnumerable<IDockable> Dockables(IDockable dockable)
    {
        yield return dockable;
        if (dockable is IDock { VisibleDockables: { } children })
        {
            foreach (var child in children.SelectMany(Dockables))
            {
                yield return child;
            }
        }
    }
}
