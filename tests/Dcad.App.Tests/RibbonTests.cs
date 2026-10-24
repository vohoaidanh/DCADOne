// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Resources;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Dcad.App.Localization;
using Dcad.App.Ribbon;
using Dcad.App.Settings;
using Dcad.App.ViewModels;

namespace Dcad.App.Tests;

/// <summary>docs/ui plan step U2.A: the ribbon is the spec catalogue, every label exists in en and vi, the items
/// that already work run the M5 commands, and every other item is disabled and names its plan step.</summary>
public sealed class RibbonTests
{
    private static MainWindowViewModel NewViewModel() =>
        new(new AppSettingsStore(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "settings.json")));

    private static IEnumerable<RibbonTabDefinition> AllTabs => RibbonCatalog.Schematic.Concat(RibbonCatalog.SchematicContextual);

    private static IEnumerable<string> AllLabelKeys() =>
        AllTabs.SelectMany(t =>
            new[] { t.LabelKey, t.CaptionKey ?? t.LabelKey }
                .Concat(t.Groups.Select(g => g.LabelKey))
                .Concat(t.Groups.SelectMany(g => g.Items).Select(i => RibbonStrings.ItemKey(i.Id))));

    [Fact]
    public void Catalog_EveryLabel_ExistsInEnglishAndVietnamese()
    {
        var resources = new ResourceManager("Dcad.App.Resources.Ribbon", typeof(RibbonStrings).Assembly);
        var english = resources.GetResourceSet(CultureInfo.InvariantCulture, createIfNotExists: true, tryParents: false)!;
        var vietnamese = resources.GetResourceSet(new CultureInfo("vi"), createIfNotExists: true, tryParents: false)!;

        var missing = AllLabelKeys()
            .Where(k => string.IsNullOrWhiteSpace(english.GetString(k)) || string.IsNullOrWhiteSpace(vietnamese.GetString(k)))
            .ToList();

        Assert.Empty(missing);
    }

    [AvaloniaFact]
    public void EveryRibbonAndShellIcon_Exists_AndItsPathParses()
    {
        var shellIcons = new[] { "cable", "save", "undo", "redo", "expand_more", "expand_less", "search", "close", "tune",
            "left_panel_close", "filter_alt", "check_circle", "error", "unfold_less", "folder_open", "account_tree",
            "local_library", "arrow_selector_tool", "timeline", "memory", "title", "zoom_out_map" };
        var names = AllTabs.SelectMany(t => t.Groups).SelectMany(g => g.Items).Select(i => i.Icon).Concat(shellIcons).Distinct();

        foreach (var name in names)
        {
            Assert.True(Dcad.App.Controls.IconData.Paths.TryGetValue(name, out var icon), $"missing icon {name}");
            Assert.NotNull(Avalonia.Media.StreamGeometry.Parse(icon.PathData));
        }
    }

    [Fact]
    public void Catalog_ItemIds_AreUnique()
    {
        var ids = AllTabs.SelectMany(t => t.Groups).SelectMany(g => g.Items).Select(i => i.Id).ToList();

        Assert.Equal(ids.Count, ids.Distinct(StringComparer.Ordinal).Count());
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
            Assert.Contains(item.Definition.Step, item.ToolTip, StringComparison.Ordinal);
        }
    }

    [AvaloniaFact]
    public void Ribbon_BoundItems_AreOnlyItemsOfTheShellSteps()
    {
        // Only shell steps (U2.x) are built so far: no item of a later step may be bound before that step delivers it.
        var ribbon = NewViewModel().Ribbon;
        var bound = ribbon.Tabs.SelectMany(t => t.Groups).SelectMany(g => g.Items).Where(i => i.IsAvailable);

        Assert.All(bound, i => Assert.StartsWith("U2.", i.Definition.Step, StringComparison.Ordinal));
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
        var insert = ribbon.Tabs.Single(t => t.Id == "insert");
        ribbon.SelectTabCommand.Execute(insert);

        ribbon.SetContext(new HashSet<string> { "wire" });

        var wireTools = Assert.Single(ribbon.VisibleContextTabs);
        Assert.Equal("wiretools", wireTools.Id);
        Assert.Same(wireTools, ribbon.SelectedTab);
        Assert.NotNull(ribbon.ContextCaption);

        ribbon.SetContext(new HashSet<string>());

        Assert.Empty(ribbon.VisibleContextTabs);
        Assert.Same(insert, ribbon.SelectedTab);
        Assert.Null(ribbon.ContextCaption);
    }

    [AvaloniaFact]
    public void ContextualTab_DoesNotTakeOverWhenTheUserIsOnAnotherContextualTab()
    {
        var ribbon = NewViewModel().Ribbon;
        ribbon.SetContext(new HashSet<string> { "wire" });
        var wireTools = ribbon.SelectedTab;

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
    public void AltIW_RunsInsertWire_AndEscStepsBack()
    {
        var vm = NewViewModel();
        var ribbon = vm.Ribbon;
        Assert.Equal("I", ribbon.Tabs.Single(t => t.Id == "insert").KeyTip);

        ribbon.ToggleKeyTips();
        Assert.True(ribbon.ShowTabKeyTips);
        Assert.True(ribbon.TypeKeyTip("i"));
        Assert.Equal("insert", ribbon.SelectedTab!.Id);
        Assert.True(ribbon.ShowItemKeyTips);

        ribbon.BackKeyTips();
        Assert.True(ribbon.ShowTabKeyTips);
        ribbon.TypeKeyTip("I");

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
}
