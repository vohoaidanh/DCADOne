// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Dcad.App.Plugins;
using Dcad.App.Selection;
using Dcad.App.ViewModels;
using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Modules.Schematic.Devices;
using Dcad.Modules.Schematic.Navigation;
using Dcad.Modules.Schematic.Pages;
using Dcad.Sdk.Ui;
using Dock.Model.Core;

namespace Dcad.App.Tests;

/// <summary>Reaching module document tabs from a shell, and a host for module view models tested on their own.</summary>
internal static class ShellTestExtensions
{
    /// <summary>The Schematic module's pages of a shell (U2.5 b3d2), read the way the shell's sheet API read before.</summary>
    extension(MainWindowViewModel shell)
    {
        public SchematicPages Pages => SchematicPages.For(shell.Host);

        public SheetEditorViewModel? ActiveSheet => SchematicPages.For(shell.Host).Active;

        public IReadOnlyCollection<SheetEditorViewModel> OpenSheets => SchematicPages.For(shell.Host).OpenEditors;

        public PendingOffSheetWire? PendingWire => SchematicPages.For(shell.Host).PendingWire;

        public WireDefaults WireDefaults => SchematicPages.For(shell.Host).WireDefaults;

        public SheetEditorViewModel? OpenSheet(SheetId sheetId) => SchematicPages.For(shell.Host).Open(sheetId);

        /// <summary>Makes <paramref name="selection"/> the shared one and shows it on a page; the page shown, or null.</summary>
        public SheetEditorViewModel? RevealSelection(SelectionSet selection)
        {
            shell.Selection.Select(selection, origin: null);
            return shell.Host.RevealSelection() ? SchematicPages.For(shell.Host).Active : null;
        }

        /// <summary>The Schematic module's Project tab of the left column (U2.5 slice d), created on first read.</summary>
        public ProjectTabViewModel ProjectTab =>
            Assert.IsType<ProjectTabViewModel>(Assert.IsAssignableFrom<StyledElement>(
                shell.NavTabs.Single(t => t.Id == Dcad.Modules.Schematic.Navigation.ProjectTab.TabId).Content).DataContext);

        public IReadOnlyList<PageMenuEntry> CanvasMenuEntries() => PageContextMenu.Entries(shell.Host, SchematicPages.For(shell.Host).Active);
    }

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

        public void ShowToolOptions(Func<object>? content)
        {
        }

        public void ShowNavigationTab(string tabId)
        {
        }

        public void NewDevice(PartId? part)
        {
        }

        public void CloseView(string viewId, string? key)
        {
        }

        public bool RevealSelection() => false;

        public Task ShowDialogAsync(object dialog) => Task.CompletedTask;

        public void ShowCursorStatus(string? text)
        {
        }

        public void ShowSnapStatus(string? text)
        {
        }

        public void ShowGridStatus(double stepMm)
        {
        }

        public void ShowZoomStatus(string? text)
        {
        }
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
