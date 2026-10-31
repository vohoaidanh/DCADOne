// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Headless.XUnit;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Devices;
using Dcad.Modules.Schematic.Wires;
using Dcad.Sdk.Ui;
using Dock.Model.Core;

namespace Dcad.App.Tests;

/// <summary>U2.5 b3b: the document the user works in, closing and titling tabs, and the drawing modes, as the host
/// tells modules - and the shell's own active sheet following the same signal.</summary>
public sealed class ActiveDocumentTests
{
    private const string SheetView = "dcad.sheet"; // the App's per-sheet view id

    private sealed record Setup(MainWindowViewModel Shell, DocumentStore Store, SheetId Sheet1, SheetId Sheet2);

    private static Setup NewSetup()
    {
        var sheet1 = SheetId.New();
        var sheet2 = SheetId.New();
        var store = new DocumentStore(ProjectDocument.Create("Test", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        Assert.True(store.Execute(new AddSheet(new Sheet { Id = sheet1, Number = 1, TemplateId = SheetTemplateDefaults.A3LandscapeId })).Succeeded);
        Assert.True(store.Execute(new AddSheet(new Sheet { Id = sheet2, Number = 2, TemplateId = SheetTemplateDefaults.A3LandscapeId })).Succeeded);
        var shell = new MainWindowViewModel(new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")));
        shell.Session.Store = store;
        return new Setup(shell, store, sheet1, sheet2);
    }

    private static IDockable Tab(MainWindowViewModel shell, string id) =>
        Assert.Single(Dockables(shell.Layout!), d => d.Id == id);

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

    private static void Activate(IDockable tab) => ((IDock)tab.Owner!).Factory!.SetActiveDockable(tab);

    [AvaloniaFact]
    public void ATableTab_IsTheActiveDocument_AndLeavesNoActiveSheetBehindIt()
    {
        var s = NewSetup();
        var page = new DocumentRef(SheetView, s.Sheet1.ToString());
        Assert.Equal(page, s.Shell.Host.ActiveDocument);
        Assert.Equal(s.Sheet1, s.Shell.ActiveSheet?.SheetId);
        var changes = 0;
        s.Shell.Host.ActiveDocumentChanged += (_, _) => changes++;

        s.Shell.OpenView(WiresDocumentKind.KindId);
        Assert.Equal(new DocumentRef(WiresDocumentKind.KindId, null), s.Shell.Host.ActiveDocument);
        Assert.Null(s.Shell.ActiveSheet); // ROTATE, DELETE... no longer act on the page hidden behind the table

        Activate(Tab(s.Shell, "Sheet:" + s.Sheet1)); // the user clicks the page's tab
        Assert.Equal(page, s.Shell.Host.ActiveDocument);
        Assert.Equal(s.Sheet1, s.Shell.ActiveSheet?.SheetId);

        Activate(Tab(s.Shell, "View:" + DevicesDocumentKind.KindId));
        Assert.Equal(new DocumentRef(DevicesDocumentKind.KindId, null), s.Shell.Host.ActiveDocument);
        Assert.Null(s.Shell.ActiveSheet);
        Assert.Equal(3, changes);
    }

    [AvaloniaFact]
    public void CloseView_ClosesThatTab_AndTheActiveDocumentMovesOn()
    {
        var s = NewSetup();
        s.Shell.OpenView(WiresDocumentKind.KindId);

        s.Shell.Host.CloseView(WiresDocumentKind.KindId);

        Assert.DoesNotContain(Dockables(s.Shell.Layout!), d => d.Id == "View:" + WiresDocumentKind.KindId);
        Assert.NotEqual(new DocumentRef(WiresDocumentKind.KindId, null), s.Shell.Host.ActiveDocument);
        Assert.NotNull(s.Shell.Host.ActiveDocument); // the tab Dock shows next, not "no document"

        s.Shell.Host.CloseView(SheetView, s.Sheet1.ToString());
        Assert.DoesNotContain(Dockables(s.Shell.Layout!), d => d.Id == "Sheet:" + s.Sheet1);
        Assert.DoesNotContain(s.Shell.OpenSheets, e => e.SheetId == s.Sheet1);
    }

    [AvaloniaFact]
    public void ASheetTab_IsRenamedWithItsSheet_EvenInTheBackground()
    {
        var s = NewSetup();
        s.Shell.OpenSheet(s.Sheet2);
        s.Shell.OpenSheet(s.Sheet1); // sheet 2's tab is behind, its content never created

        Assert.True(s.Store.Execute(new RenameSheet(s.Sheet2, "Lamps")).Succeeded);

        Assert.Equal("2 Lamps", Tab(s.Shell, "Sheet:" + s.Sheet2).Title);
    }

    [AvaloniaFact]
    public void TheDrawingModes_AreTheStatusBarToggles_AndModulesHearWhenTheyChange()
    {
        var s = NewSetup();
        var before = s.Shell.Host.DrawingModes;
        Assert.Equal(new DrawingModes(s.Shell.IsGridEnabled, s.Shell.IsSnapEnabled, s.Shell.IsOrthoEnabled), before);
        var changes = 0;
        s.Shell.Host.DrawingModesChanged += (_, _) => changes++;

        s.Shell.ToggleOrthoCommand.Execute(null);

        Assert.Equal(before with { Ortho = !before.Ortho }, s.Shell.Host.DrawingModes);
        Assert.Equal(1, changes);
    }

    [AvaloniaFact]
    public void TheToolStripAndDrawingAids_FollowTheActiveDocumentsKind()
    {
        var s = NewSetup();
        Assert.Equal(["SELECT", "WIRE", "PLACEDEVICE", "TEXT", null, "ZOOM E"], s.Shell.ToolStrip.Select(t => t.CommandName));
        Assert.All(s.Shell.ToolStrip.Where(t => !t.IsSeparator), t => Assert.NotEqual("terminal", t.Icon)); // icons from the ribbon
        Assert.True(s.Shell.HasToolStrip);
        Assert.True(s.Shell.ShowsGridField && s.Shell.ShowsSnapField && s.Shell.ShowsOrthoField);
        var pageStrip = s.Shell.ToolStrip;

        s.Shell.OpenView(WiresDocumentKind.KindId); // a table: no drawing tools, no drawing aids (SH-11, SH-13)
        Assert.Empty(s.Shell.ToolStrip);
        Assert.False(s.Shell.HasToolStrip);
        Assert.False(s.Shell.ShowsGridField || s.Shell.ShowsSnapField || s.Shell.ShowsOrthoField);

        s.Shell.OpenSheet(s.Sheet2);
        Assert.Same(pageStrip, s.Shell.ToolStrip); // built once per kind
    }

    [AvaloniaFact]
    public void AHostEventHandlerThatThrows_IsReported_AndTheOtherHandlersStillRun()
    {
        var shell = new MainWindowViewModel(new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")));
        var heard = false;
        shell.Host.StoreChanged += (_, _) => throw new InvalidOperationException("plugin bug");
        shell.Host.StoreChanged += (_, _) => heard = true;

        shell.Session.Store = new DocumentStore(ProjectDocument.Create("Test", DateTimeOffset.UtcNow), CommandContext.Default);

        Assert.True(heard);
        Assert.Contains(shell.CommandLine.History, line => line.Contains("StoreChanged", StringComparison.Ordinal) && line.Contains("plugin bug", StringComparison.Ordinal));
    }
}
