// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Ribbon;
using Dcad.Sdk.Ui;

namespace Dcad.App.Tests;

/// <summary>docs/ui plan steps U2.A and U2.5: the ribbon is built from the contributions (the Schematic module's tabs,
/// the shell's View groups and Help tab), passes the start-up checks (every label in en and vi, every command typeable
/// in its tab's workspace, every state known), the items that already work run the M5 commands, and every other item
/// is disabled and names its plan step.</summary>
public sealed class RibbonTests
{
    private static MainWindowViewModel NewViewModel() =>
        new(new AppSettingsStore(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "settings.json")));

    // A project with one page, its tab open.
    private static MainWindowViewModel NewViewModelWithProject()
    {
        var store = new DocumentStore(ProjectDocument.Create("Test", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        Assert.True(store.Execute(new AddSheet(new Sheet { Id = SheetId.New(), Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId })).Succeeded);
        var vm = NewViewModel();
        vm.Session.Store = store;
        return vm;
    }

    [AvaloniaFact]
    public void BuiltInRibbon_PassesTheStartupChecks()
    {
        var vm = NewViewModel();

        var errors = RibbonValidation.Validate(
            vm.Plugins.Ribbons,
            (command, workspace) => vm.CommandLine.Registry.CanType(command, workspace),
            state => state is "grid" or "snap" or "ortho" or "showgrid" or "showmarkers",
            [CultureInfo.InvariantCulture, new CultureInfo("vi")]);

        Assert.Empty(errors);
        Assert.Equal(4, vm.Plugins.Ribbons.Count); // the Schematic module's, the Library module's two (the component editor, CR-36 the frame editors) and the shell's
    }

    [Fact]
    public void SchematicRibbon_BindsOnlyItemsOfItsLayout()
    {
        var ids = new SchematicRibbon().Tabs.SelectMany(t => t.Groups).SelectMany(g => g.Items).Select(i => i.Id).ToHashSet();

        Assert.All(SchematicRibbon.Commands.Keys.Concat(SchematicRibbon.States.Keys), id => Assert.Contains(id, ids));
    }

    [AvaloniaFact]
    public void EveryRibbonAndShellIcon_Exists_AndItsPathParses()
    {
        // The chrome's own (Material, one ink layer) and the views', document kinds' and tabs' dcad icons (CR-27).
        var shellIcons = new[] { "cable", "save", "undo", "redo", "expand_more", "expand_less", "search", "close", "properties",
            "keep", "left_panel_close", "check_circle", "error", "unfold_less", "open", "project-new", "welcome", "user-guide",
            "page", "devices-table", "wires-table", "bom", "library", "part", "symbol", "show-in-design", "wire", "run-drc",
            "command-reference", "recent", "export-pdf", "export-tables", "image" };
        var vm = NewViewModel();
        var ribbon = vm.Ribbon.Tabs.Concat(vm.Ribbon.ContextTabs).SelectMany(t => t.Groups).SelectMany(g => g.Items).Select(i => i.Icon);
        var names = ribbon.Concat(vm.Backstage.Items.Select(i => i.Icon)).Concat(shellIcons).Where(n => !string.IsNullOrEmpty(n)).Distinct();

        foreach (var name in names)
        {
            Assert.True(Dcad.App.Controls.IconData.Paths.TryGetValue(name, out var icon), $"missing icon {name}");
            Assert.All(icon.Layers, layer => Assert.NotNull(Avalonia.Media.StreamGeometry.Parse(layer.PathData)));
        }
    }

    /// <summary>CR-27 (D-112): every layer of every icon parses, and is painted by a role the themes define.</summary>
    [AvaloniaFact]
    public void EveryIconLayer_Parses_AndItsColourRoles_AreInBothThemes()
    {
        var app = Avalonia.Application.Current!;
        foreach (var (name, icon) in Dcad.App.Controls.IconData.Paths)
        {
            foreach (var layer in icon.Layers)
            {
                Assert.NotNull(Avalonia.Media.StreamGeometry.Parse(layer.PathData));
                Assert.True(layer.Fill is not null || layer.Stroke is not null, name);
                foreach (var role in new[] { layer.Fill, layer.Stroke }.OfType<Dcad.App.Controls.IconRole>().Where(r => r != Dcad.App.Controls.IconRole.Ink))
                {
                    foreach (var theme in new[] { Avalonia.Styling.ThemeVariant.Light, Avalonia.Styling.ThemeVariant.Dark })
                    {
                        Assert.True(app.Resources.TryGetResource($"ShIcon{role}Brush", theme, out _), $"{name}: ShIcon{role}Brush ({theme})");
                    }
                }
            }
        }
    }

    [AvaloniaFact]
    public void Ribbon_ShowsTheSchematicTabsThenHelp_AndTheShellsGroupsEndTheViewTab()
    {
        var ribbon = NewViewModel().Ribbon;

        Assert.Equal(["home", "wiring", "page", "devices", "check", "library", "output", "view", "help"], ribbon.Tabs.Select(t => t.Id));
        var view = ribbon.Tabs.Single(t => t.Id == "view");
        Assert.Contains(view.Groups[^1].Items, i => i.Id.StartsWith("SH-VIEW-", StringComparison.Ordinal));
        Assert.DoesNotContain(view.Groups[0].Items, i => i.Id.StartsWith("SH-VIEW-", StringComparison.Ordinal));
    }

    [AvaloniaFact]
    public void Ribbon_UnboundItems_AreDisabledAndNameTheirPlanStep()
    {
        var ribbon = NewViewModel().Ribbon;
        var items = ribbon.Tabs.SelectMany(t => t.Groups).SelectMany(g => g.Items).ToList();

        Assert.Contains(items, i => i.IsAvailable);
        foreach (var item in items.Where(i => !i.IsAvailable))
        {
            Assert.False(item.Command.CanExecute(null));
            Assert.Contains(item.Spec.AvailableIn!, item.ToolTip, StringComparison.Ordinal);
        }
    }

    [AvaloniaFact]
    public void Ribbon_BoundItems_AreOnlyItemsOfTheStepsBuiltSoFar()
    {
        // Up to U3.11, S2b … S9 (S9: the CR-31 tables): no item of a later step may be bound before that step delivers it.
        var ribbon = NewViewModel().Ribbon;
        var bound = ribbon.Tabs.Concat(ribbon.ContextTabs).SelectMany(t => t.Groups).SelectMany(g => g.Items).Where(i => i.IsAvailable);

        Assert.All(bound, i => Assert.True(i.Spec.AvailableIn!.StartsWith("U2.", StringComparison.Ordinal) || i.Spec.AvailableIn is "U3.1" or "U3.2" or "U3.3" or "U3.4" or "U3.5" or "U3.6" or "U3.7" or "U3.8" or "U3.9" or "U3.10" or "U3.11" or "S2" or "S2b" or "S3" or "S4" or "S5" or "S6" or "S7" or "S8" or "S9" or "CR-36" or "P9", i.Spec.Id));
    }

    [AvaloniaFact]
    public void Ribbon_OutputTab_RunsTheExportCommands()
    {
        // RP-09: Output ▸ Export PDF, Print, Export tables (the shell's), BOM and Renumber wires (the module's).
        var ribbon = NewViewModel().Ribbon;
        string[] output = ["SR-OUT-01", "SR-OUT-02", "SR-OUT-03", "SR-OUT-04", "SR-OUT-05", "SR-OUT-06"];
        string[] bound = ["SR-CHECK-07", "SR-CHECK-08", "SR-CHECK-09", "SR-CHECK-10", "SR-WIRE-17", "SR-WIRE-18"];
        Assert.Equal(["EXPORTPDF", "PRINT", "EXPORTTABLES", "BOM", "RENUMBER", "RELEASE"], output.Select(id => ribbon.FindItem(id)!.CommandName));
        Assert.All(bound, id => Assert.True(ribbon.FindItem(id)!.IsAvailable, id));
    }

    [AvaloniaFact]
    public void Ribbon_PageButtons_ChangeThePage_AndLeaveAWaitingCommandWaiting()
    {
        var vm = NewViewModelWithProject();
        vm.NewSheetCommand.Execute(null); // page 2, now active
        vm.CommandLine.Invoke("GOTOPAGE"); // waits for a page number
        Assert.Equal("GOTOPAGE", vm.CommandLine.ActiveCommandName);
        var changes = 0;
        vm.Host.ActiveCommandChanged += (_, _) => changes++;

        vm.Ribbon.FindItem("SR-PAGE-06")!.Command.Execute(null);

        Assert.Equal(0, changes); // the waiting command stayed the active one throughout
        Assert.Equal(1, vm.ActiveSheet!.Sheet!.Number); // wrapped round to page 1
        Assert.Equal("GOTOPAGE", vm.CommandLine.ActiveCommandName);
        Assert.NotNull(vm.CommandLine.ActivePrompt);
    }

    [AvaloniaFact]
    public void ZoomWindow_PressesItsOwnButtonOnly_NotEveryItemOfTheZoomGroup()
    {
        var vm = NewViewModelWithProject();
        var zoom = new[] { "SR-VIEW-01", "SR-VIEW-02", "SR-VIEW-03", "SR-VIEW-04", "SR-VIEW-05" };

        vm.Ribbon.FindItem("SR-VIEW-04")!.Command.Execute(null); // Zoom window waits for its rectangle

        Assert.Equal(["SR-VIEW-04"], zoom.Where(id => vm.Ribbon.FindItem(id)!.IsActive));
        Assert.False(vm.Ribbon.FindItem("SR-HOME-05")!.IsActive);

        vm.ActiveSheet!.Cancel(); // Esc ends it: Select is in hand again
        Assert.All(zoom, id => Assert.False(vm.Ribbon.FindItem(id)!.IsActive));
        Assert.True(vm.Ribbon.FindItem("SR-HOME-05")!.IsActive);
    }

    [AvaloniaFact]
    public void CR20_TheToolInHand_IsPressedOnTheRibbon_AfterItsCommandHasEnded()
    {
        var vm = NewViewModelWithProject();
        Assert.True(vm.Ribbon.FindItem("SR-HOME-05")!.IsActive); // Select by default

        vm.Ribbon.FindItem("SR-INS-05")!.Command.Execute(null); // Wire
        Assert.Null(vm.CommandLine.ActiveCommandName); // WIRE has ended: the tool is in hand
        Assert.True(vm.Ribbon.FindItem("SR-INS-05")!.IsActive);
        Assert.True(vm.Ribbon.FindItem("SR-WIRE-01")!.IsActive);
        Assert.False(vm.Ribbon.FindItem("SR-HOME-05")!.IsActive);

        vm.Ribbon.FindItem("SR-INS-12")!.Command.Execute(null); // Rectangle: its tool is RECT, its command RECTANGLE
        Assert.True(vm.Ribbon.FindItem("SR-INS-12")!.IsActive);
        Assert.False(vm.Ribbon.FindItem("SR-INS-05")!.IsActive);

        vm.ActiveSheet!.UseSelect();
        Assert.True(vm.Ribbon.FindItem("SR-HOME-05")!.IsActive);
        Assert.False(vm.Ribbon.FindItem("SR-INS-12")!.IsActive);
    }

    [AvaloniaFact]
    public void Ribbon_TablesButtons_OpenTheDevicesAndWiresTables()
    {
        var vm = NewViewModelWithProject();

        vm.Ribbon.FindItem("SR-DEV-09")!.Command.Execute(null);

        Assert.Equal(Dcad.Modules.Schematic.Wires.WiresDocumentKind.KindId, vm.Host.ActiveDocument?.Kind);
    }

    [AvaloniaFact]
    public void Ribbon_GridToggle_FollowsAndChangesTheShellState()
    {
        var vm = NewViewModel();
        var grid = vm.Ribbon.FindItem("SR-HOME-17")!;

        vm.IsGridEnabled = false;
        Assert.False(grid.IsChecked);

        grid.IsChecked = true;
        Assert.True(vm.IsGridEnabled);

        grid.Command.Execute(null);
        Assert.False(vm.IsGridEnabled);
    }

    [AvaloniaFact]
    public void Ribbon_WireItem_RunsTheTypedWireCommand()
    {
        var vm = NewViewModel();

        vm.Ribbon.FindItem("SR-INS-05")!.Command.Execute(null);

        Assert.Contains("WIRE", vm.CommandLine.History);
    }

    [AvaloniaFact]
    public void Ribbon_PressesTheRunningTool_AndSelectWhenNothingRuns()
    {
        var vm = NewViewModel();
        Assert.True(vm.Ribbon.FindItem("SR-HOME-05")!.IsActive); // Select is the default mode

        vm.Ribbon.SetActiveCommand("WIRE");

        Assert.True(vm.Ribbon.FindItem("SR-INS-05")!.IsActive);
        Assert.True(vm.Ribbon.FindItem("SR-WIRE-01")!.IsActive);
        Assert.False(vm.Ribbon.FindItem("SR-HOME-05")!.IsActive);
    }

    [AvaloniaFact]
    public void ContextualTab_AppearsWithItsSelection_AndTheRibbonReturnsToTheLastNormalTab()
    {
        var ribbon = NewViewModel().Ribbon;
        var wiring = ribbon.Tabs.Single(t => t.Id == "wiring");
        ribbon.SelectTabCommand.Execute(wiring);

        ribbon.SetContext(new HashSet<string> { "wire" });

        var wireTools = Assert.Single(ribbon.VisibleContextTabs);
        Assert.Equal("wiretools", wireTools.Id);
        Assert.Same(wiring, ribbon.SelectedTab); // CR-55: picking a wire does not take the tools away
        Assert.NotNull(ribbon.ContextCaption);
        ribbon.SelectTabCommand.Execute(wireTools);

        ribbon.SetContext(new HashSet<string>());

        Assert.Empty(ribbon.VisibleContextTabs);
        Assert.Same(wiring, ribbon.SelectedTab);
        Assert.Null(ribbon.ContextCaption);
    }

    [AvaloniaFact]
    public void KeepTabs_ShowsOnlyTheNamedTabs_AndAHiddenSelectedTabGivesWay()
    {
        var ribbon = NewViewModel().Ribbon;
        Assert.Equal("home", ribbon.SelectedTab?.Id);

        ribbon.KeepTabs(["view", "help"]); // D-91

        Assert.Equal(["view", "help"], ribbon.VisibleTabs.Select(t => t.Id));
        Assert.Equal("view", ribbon.SelectedTab?.Id);

        ribbon.KeepTabs(null);

        Assert.Equal(ribbon.Tabs, ribbon.VisibleTabs);
        Assert.Equal("home", ribbon.SelectedTab?.Id); // CR-55: as it was left
    }

    [AvaloniaFact]
    public void ContextualTab_DoesNotTakeOverWhenTheUserIsOnAnotherContextualTab()
    {
        var ribbon = NewViewModel().Ribbon;
        ribbon.SetContext(new HashSet<string> { "wire" });
        var wireTools = Assert.Single(ribbon.VisibleContextTabs);
        ribbon.SelectTabCommand.Execute(wireTools);

        ribbon.SetContext(new HashSet<string> { "wire", "symbol" });

        Assert.Equal(2, ribbon.VisibleContextTabs.Count);
        Assert.Same(wireTools, ribbon.SelectedTab);
    }

    [AvaloniaFact]
    public void KeyTips_AreUniquePerTab_AndNoTabUsesF()
    {
        var ribbon = NewViewModel().Ribbon;
        var tabs = ribbon.Tabs.Concat(ribbon.ContextTabs).ToList();

        Assert.Equal(tabs.Count, tabs.Select(t => t.KeyTip).Distinct().Count());
        Assert.DoesNotContain(tabs, t => t.KeyTip is "F" or "");
        foreach (var tab in tabs)
        {
            var tips = tab.Groups.SelectMany(g => g.Items).Select(i => i.KeyTip).ToList();
            Assert.Equal(tips.Count, tips.Distinct().Count());
        }
    }

    [AvaloniaFact]
    public void AltHW_RunsWire_AndEscStepsBack()
    {
        var vm = NewViewModel();
        var ribbon = vm.Ribbon;
        Assert.Equal("H", ribbon.Tabs.Single(t => t.Id == "home").KeyTip);

        ribbon.ToggleKeyTips();
        Assert.True(ribbon.ShowTabKeyTips);
        Assert.True(ribbon.TypeKeyTip("h"));
        Assert.Equal("home", ribbon.SelectedTab!.Id);
        Assert.True(ribbon.ShowItemKeyTips);

        ribbon.BackKeyTips();
        Assert.True(ribbon.ShowTabKeyTips);
        ribbon.TypeKeyTip("H");

        Assert.Equal("W", ribbon.FindItem("SR-INS-05")!.KeyTip);
        Assert.True(ribbon.TypeKeyTip("W"));

        Assert.Equal(RibbonKeyTipLevel.None, ribbon.KeyTipLevel);
        Assert.Contains("WIRE", vm.CommandLine.History);
    }

    [AvaloniaFact]
    public void AltF_OpensTheBackstage()
    {
        var vm = NewViewModel();
        var window = new Views.MainWindow { DataContext = vm };
        try
        {
            window.Show();
            vm.Ribbon.ToggleKeyTips();

            vm.Ribbon.TypeKeyTip("F");

            Assert.True(vm.Backstage.IsOpen);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void PressingAltAlone_ThenF_OnTheWindow_OpensTheBackstage()
    {
        var vm = NewViewModel();
        var window = new Views.MainWindow { DataContext = vm };
        try
        {
            window.Show();

            window.KeyPressQwerty(Avalonia.Input.PhysicalKey.AltLeft, Avalonia.Input.RawInputModifiers.Alt);
            window.KeyReleaseQwerty(Avalonia.Input.PhysicalKey.AltLeft, Avalonia.Input.RawInputModifiers.None);
            Assert.True(vm.Ribbon.ShowTabKeyTips);

            window.KeyPressQwerty(Avalonia.Input.PhysicalKey.F, Avalonia.Input.RawInputModifiers.None);

            Assert.True(vm.Backstage.IsOpen);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ThemeCombo_ShowsTheCurrentTheme_AndItsOptionsChangeIt()
    {
        var vm = NewViewModel();
        var theme = vm.Ribbon.FindItem("SH-VIEW-08")!;
        Assert.True(theme.IsAvailable);
        Assert.Equal(3, theme.Choices.Count);

        theme.Choices.Single(c => c.Label == Localization.Strings.MenuViewThemeDark).Run.Execute(null);

        Assert.Equal(Settings.AppTheme.Dark, vm.Theme);
        Assert.Equal(Localization.Strings.MenuViewThemeDark, theme.Value);
    }

    [AvaloniaFact]
    public void Ribbon_SelectTab_SelectsExactlyOneTab()
    {
        var ribbon = NewViewModel().Ribbon;
        var wiring = ribbon.Tabs.Single(t => t.Id == "wiring");

        ribbon.SelectTabCommand.Execute(wiring);

        Assert.Same(wiring, ribbon.SelectedTab);
        Assert.Single(ribbon.Tabs, t => t.IsSelected);
    }

    [AvaloniaFact]
    public void CR29_EveryBoundSchematicItem_SaysHowToUseIt_InBothLanguages()
    {
        var vm = NewViewModel();
        var ribbon = new SchematicRibbon();
        var missing = vm.Ribbon.Tabs.SelectMany(t => t.Groups).SelectMany(g => g.Items)
            .Where(i => i.IsAvailable && i.Spec.Id.StartsWith("SR-", StringComparison.Ordinal))
            .Where(i => ribbon.Label(i.Spec.LabelKey + "_Help", CultureInfo.InvariantCulture) is not { Length: > 0 }
                || ribbon.Label(i.Spec.LabelKey + "_Help", new CultureInfo("vi")) is not { Length: > 0 })
            .Select(i => i.Spec.Id).Distinct().ToList();
        Assert.Empty(missing);

        var ground = vm.Ribbon.FindItem("SR-INS-07")!;
        Assert.Equal("GND", ground.Tip.Shortcut);
        Assert.True(ground.Tip.HasHelp);
    }
}
