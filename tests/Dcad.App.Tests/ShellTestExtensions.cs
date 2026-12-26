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

    /// <summary>Lets a window lay itself out until the tab in front shows its content: Dock makes it a moment after the tab.</summary>
    public static void Settle(this Avalonia.Controls.Window window)
    {
        for (var i = 0; i < 40; i++)
        {
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            Thread.Sleep(5);
        }

        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
    }

    /// <summary>The view model of the Devices tab, opened when it is not (CR-55: a project opens on its page alone).</summary>
    public static DeviceGridViewModel DeviceGrid(this MainWindowViewModel shell)
    {
        if (!Dockables(shell.Layout).Any(d => d.Id == "View:" + DevicesDocumentKind.KindId))
        {
            var front = shell.Host.ActiveDocument;
            shell.OpenView(DevicesDocumentKind.KindId);
            if (front is { } was)
            {
                shell.OpenView(was.Kind, was.Key);
            }
        }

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

    /// <summary>The Properties column over <paramref name="host"/> with the Schematic module's sections (D-72).</summary>
    public static PropertiesViewModel Properties(ProjectSessionViewModel session, SelectionModel selection, IUiHost host) =>
        new(session, selection, host, [new Dcad.Modules.Schematic.Properties.SchematicPropertySections()]);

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

/// <summary>
/// Stands in for the windows (D-74): records the New device dialog's view model each time the Schematic module shows it,
/// lets <paramref name="answer"/> fill it in like a user, and lets <paramref name="other"/> answer any other dialog.
/// </summary>
internal sealed class NewDeviceDialogs(Action<Dcad.Modules.Schematic.Devices.NewDeviceViewModel>? answer = null, Action<object>? other = null)
    : Dcad.App.Services.IDialogService
{
    public List<Dcad.Modules.Schematic.Devices.NewDeviceViewModel> Shown { get; } = [];

    public Dcad.Modules.Schematic.Devices.NewDeviceViewModel? Last => Shown.Count == 0 ? null : Shown[^1];

    public Task ShowAsync(object dialog)
    {
        if (dialog is Dcad.Modules.Schematic.Devices.NewDeviceDialog { DataContext: Dcad.Modules.Schematic.Devices.NewDeviceViewModel viewModel })
        {
            Shown.Add(viewModel);
            answer?.Invoke(viewModel);
        }
        else
        {
            other?.Invoke(dialog);
        }

        return Task.CompletedTask;
    }
}
