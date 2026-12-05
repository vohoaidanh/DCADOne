// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Headless.XUnit;
using Dcad.App.Parts;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;
using Dcad.Modules.Schematic;
using Dcad.Modules.Schematic.Pages;

namespace Dcad.App.Tests;

/// <summary>CR-37 a: one Insert dialog with a Part and a Symbol tab, switched inside; P / Y / the ribbon open it; Place device and New
/// device leave the Insert tab for the Devices tab.</summary>
public sealed class InsertDialogTests
{
    private static MainWindowViewModel NewViewModel()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "settings.json");
        var library = BundledLibrary.Load(Path.Combine(FindRepoRoot(), "tests", "TestLibrary"), Path.Combine(FindRepoRoot(), "library"));
        var store = new DocumentStore(ProjectDocument.Create("t", DateTimeOffset.UnixEpoch), new CommandContext(library));
        Assert.True(store.Execute(new AddSheet(new Sheet { Id = SheetId.New(), Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId })).Succeeded);
        var vm = new MainWindowViewModel(new AppSettingsStore(path), dialogs: null);
        vm.Session.Store = store;
        return vm;
    }

    private static string FindRepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "global.json")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        return dir ?? throw new InvalidOperationException("Could not find repository root.");
    }

    [AvaloniaFact]
    public void TheDialog_HasAPartAndASymbolTab_OpensOnTheOneAsked_AndSwitchesInside_KeepingEachTabsSearch()
    {
        var pages = SchematicPages.For(NewViewModel().Host);

        var dialog = pages.InsertSelection(SchematicPages.InsertSymbolTab)!;
        Assert.True(dialog.HasTabs);
        Assert.Equal(SchematicPages.InsertSymbolTab, dialog.SelectedTab?.Key);
        Assert.Equal(SchematicStrings.SymbolDialogTitle, dialog.Title);
        Assert.Equal(SchematicStrings.InsertSymbolPurpose, dialog.Purpose);
        Assert.All(dialog.Rows, r => Assert.IsType<SymbolRef>(r.Key));
        dialog.SearchText = "lamp";

        dialog.SelectedTab = dialog.Tabs.Single(t => t.Key == SchematicPages.InsertPartTab);
        Assert.Equal(SchematicStrings.PartDialogTitle, dialog.Title);
        Assert.Equal(SchematicStrings.InsertPartPurpose, dialog.Purpose);
        Assert.Equal(string.Empty, dialog.SearchText);
        Assert.NotEmpty(dialog.Rows);
        Assert.All(dialog.Rows, r => Assert.IsType<PartId>(r.Key));

        dialog.SelectedTab = dialog.Tabs.Single(t => t.Key == SchematicPages.InsertSymbolTab);
        Assert.Equal("lamp", dialog.SearchText);
        Assert.All(dialog.Rows, r => Assert.IsType<SymbolRef>(r.Key));
    }

    [AvaloniaFact]
    public void SwitchingTabs_ThenCancelling_RemembersNothing_ForTheNextOpening()
    {
        var pages = SchematicPages.For(NewViewModel().Host);

        var dialog = pages.InsertSelection(SchematicPages.InsertPartTab)!;
        dialog.SearchText = "relay";
        dialog.SelectedTab = dialog.Tabs.Single(t => t.Key == SchematicPages.InsertSymbolTab);
        dialog.SelectedTab = dialog.Tabs.Single(t => t.Key == SchematicPages.InsertPartTab);
        Assert.Equal("relay", dialog.SearchText); // kept while the dialog is open

        Assert.Equal(string.Empty, pages.InsertSelection(SchematicPages.InsertPartTab)!.SearchText);
        Assert.Throws<ArgumentOutOfRangeException>(() => pages.InsertSelection("symbols"));
    }

    [AvaloniaFact]
    public void TheRibbon_HasOneInsertItem_AndPlaceDeviceAndNewDevice_AreOnTheDevicesTab()
    {
        var ribbon = NewViewModel().Ribbon;
        var insert = ribbon.Tabs.Single(t => t.Id == "insert").Groups.SelectMany(g => g.Items).Select(i => i.Spec.Id).ToList();
        var devices = ribbon.Tabs.Single(t => t.Id == "devices").Groups.SelectMany(g => g.Items).Select(i => i.Spec.Id).ToList();

        Assert.Equal("PLACEPART", ribbon.FindItem("SR-INS-04")!.CommandName); // the ribbon does what P does
        Assert.Null(ribbon.FindItem("SR-INS-18")); // Quick insert removed (owner, 2026-12-05)
        Assert.Contains("SR-INS-04", insert);
        Assert.Null(ribbon.FindItem("SR-INS-17"));
        Assert.DoesNotContain("SR-INS-01", insert);
        Assert.DoesNotContain("SR-INS-02", insert);
        Assert.Contains("SR-INS-01", devices);
        Assert.Contains("SR-INS-02", devices);
    }
}
