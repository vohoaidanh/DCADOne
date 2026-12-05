// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Headless.XUnit;
using Dcad.App.Localization;
using Dcad.App.Settings;
using Dcad.App.ViewModels;

namespace Dcad.App.Tests;

/// <summary>docs/ui SH-17 (Help sheets, global keys) and SH-28 (canvas context menu).</summary>
public sealed class HelpAndContextMenuTests
{
    private static MainWindowViewModel NewViewModel() =>
        new(new AppSettingsStore(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "settings.json")));

    [AvaloniaFact]
    public void HelpKeyboardShortcuts_ListsTheGlobalKeys_AndFilters()
    {
        var vm = NewViewModel();
        vm.Ribbon.FindItem("SH-HELP-02")!.Command.Execute(null);

        Assert.True(vm.Help.IsOpen);
        Assert.Equal(Strings.HelpShortcutsTitle, vm.Help.Title);
        Assert.Contains(vm.Help.Rows, r => r.Keys == "Ctrl+Shift+P");
        Assert.Contains(vm.Help.Rows, r => r.Keys == "F9");
        Assert.Equal(vm.Help.Rows.Count, vm.Help.Rows.Select(r => r.Label).Distinct().Count()); // each action once

        vm.Help.Query = "f9";

        var row = Assert.Single(vm.Help.Rows);
        Assert.Equal("F9", row.Keys);
    }

    [AvaloniaFact]
    public void HelpCommandReference_ListsTheVisibleCommands_WithAliasesAndRibbonLabels()
    {
        var vm = NewViewModel();
        vm.Ribbon.FindItem("SH-HELP-03")!.Command.Execute(null);

        var wire = Assert.Single(vm.Help.Rows, r => r.Keys.StartsWith("WIRE ", StringComparison.Ordinal)); // not WIRES
        Assert.Contains("W", wire.Keys, StringComparison.Ordinal);
        Assert.Equal("Wire", wire.Label);
        Assert.Contains(vm.Help.Rows, r => r.Keys.StartsWith("UNDO", StringComparison.Ordinal) && r.Group == Strings.HelpScopeGlobal);
    }

    [AvaloniaFact]
    public void HelpAbout_ShowsTheVersion()
    {
        var vm = NewViewModel();
        vm.Ribbon.FindItem("SH-HELP-04")!.Command.Execute(null);

        Assert.True(vm.Help.IsAbout);
        Assert.StartsWith("dcad ", vm.Help.Version, StringComparison.Ordinal);
        vm.Help.CloseCommand.Execute(null);
        Assert.False(vm.Help.IsOpen);
    }

    [AvaloniaFact]
    public void F9_RunsDrc_AndCtrlE_ShowsTheProperties()
    {
        var vm = NewViewModel();
        vm.IsPropertiesPaneVisible = false;

        vm.RunDrcCommand.Execute(null);
        vm.ShowPropertiesCommand.Execute(null);

        Assert.Contains("DRC", vm.CommandLine.History);
        Assert.True(vm.IsPropertiesPaneVisible); // the right column (CR-10)
    }

    [AvaloniaFact]
    public void ContextMenu_OnEmptyPaper_OffersRepeatOfTheLastCommand_ThenFit()
    {
        var vm = NewViewModel();
        vm.CommandInput.Open("ZOOM E");
        vm.CommandInput.Submit();

        var entries = vm.CanvasMenuEntries();

        Assert.Equal(Dcad.Modules.Schematic.SchematicStrings.ContextRepeat.Replace("{0}", "ZOOM E", StringComparison.Ordinal), entries[0].Label);
        // SC-CTX-01: Repeat, Place device, New device, Text, Fit content; then the page and its frame (CR-36 a).
        Assert.Equal(["PLACEDEVICE", "NEWDEVICE", "TEXT", "ZOOM E"], entries.Skip(1).Take(4).Select(e => e.CommandLine));
        Assert.Equal(["PAGEPROPERTIES", "PLOTFRAME"], entries.Skip(5).Take(2).Select(e => e.CommandLine));
    }

    [AvaloniaFact]
    public void ContextMenu_WithoutAnyCommandYet_HidesRepeat()
    {
        var entries = NewViewModel().CanvasMenuEntries();

        Assert.DoesNotContain(entries, e => e.Label.StartsWith(Dcad.Modules.Schematic.SchematicStrings.ContextRepeat.Split(' ')[0], StringComparison.Ordinal));
        Assert.Equal("Ctrl+8", entries.Single(e => e.CommandLine == "ZOOM E").Keys);
    }
}
