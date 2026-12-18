// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using Avalonia.Threading;
using Dcad.App.Parts;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Navigation;
using Dcad.Modules.Schematic.Pages;

namespace Dcad.App.Tests;

/// <summary>CR-39: the Insert dialog's tree, table cells, filter and turn, and how it looks.</summary>
public sealed class InsertDialogTests
{
    private static MainWindowViewModel NewShell(Dcad.App.Services.IDialogService? dialogs = null)
    {
        var library = BundledLibrary.Load(Path.Combine(RepoRoot(), "tests", "TestLibrary"), Path.Combine(RepoRoot(), "library"));
        var store = new DocumentStore(ProjectDocument.Create("Demo", DateTimeOffset.UnixEpoch), new CommandContext(library));
        Assert.True(store.Execute(new AddSheet(new Sheet { Id = SheetId.New(), Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId })).Succeeded);
        var shell = new MainWindowViewModel(new AppSettingsStore(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "settings.json")), dialogs: dialogs);
        shell.Session.Store = store;
        return shell;
    }

    private static CatalogSelectionViewModel Open(string tab) => SchematicPages.For(NewShell().Host).InsertSelection(tab)!;

    private static string RepoRoot()
    {
        var dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "global.json")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        return dir ?? throw new InvalidOperationException("Could not find repository root.");
    }

    private static CatalogRow Row(CatalogSelectionViewModel dialog, string id) => dialog.Rows.Single(r => r.Key.ToString() == id);

    [AvaloniaFact]
    public void TheSymbolTree_IsTheLibrariesGroups_InTheirOrder_AndCountsEachSymbolOnce()
    {
        var dialog = Open(SchematicPages.InsertSymbolTab);

        var root = Assert.Single(dialog.Tree);
        Assert.True(root.IsExpanded);
        Assert.Equal(dialog.Rows.Select(r => r.Key).Distinct().Count(), root.Count);
        Assert.Equal(root.Count, root.Children.Sum(c => c.Count));
        Assert.Equal(["dcad/supply", "dcad/protection", "dcad/relays"], root.Children.Take(3).Select(c => c.Value));
        Assert.DoesNotContain(root.Children, c => c.Value == "dcad/connection"); // commands place those: nothing to offer, no group

        var io = root.Children.Single(c => c.Value == "dcad/io");
        Assert.False(io.IsExpanded);
        Assert.NotNull(io.Picture);
        Assert.Equal(["dcad/io-in", "dcad/io-out", "dcad/io-supply", "dcad/io-network", "dcad/io-blocks"], io.Children.Select(c => c.Value));
        Assert.Equal(io.Count, io.Children.Sum(c => c.Count));

        dialog.SelectedCategory = io.Children[0];
        Assert.Equal(["dcad.iec/io-in-ai", "dcad.iec/io-in-di"], dialog.Rows.Select(r => r.Key.ToString()!).Order(StringComparer.Ordinal));
        dialog.SelectedCategory = io;
        Assert.Equal(io.Count, dialog.Rows.Count);
    }

    [AvaloniaFact]
    public void ACompanysArrangement_ChangesTheDialogOnly_NeverTheProject()
    {
        var shell = NewShell();
        var store = shell.Session.Store!;
        var bundled = store.Context.Parts;
        var box = SymbolGroupId.Parse("acme/box");
        var company = new SymbolGroupLayer
        {
            Groups = [new SymbolGroup { Id = box }],
            Functions = ValueDictionary<FunctionTypeId, SymbolGroupId>.Empty.SetItem(FunctionTypeId.Parse("dcad/fuse"), box),
            Hidden = [SymbolRef.Parse("dcad.iec/lamp")],
        };
        var page = SchematicPages.For(shell.Host).Active!;
        Assert.True(page.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/fuse")));
        page.PointerDown(new Point2(50, 50));
        page.PointerUp(new Point2(50, 50));
        page.UseSelect();
        var before = Dcad.IO.Project.ProjectFormat.Serialize(store.Current);

        var arranged = new InMemoryPartCatalog(bundled.Parts, bundled.Symbols, bundled.AttributeDefs, bundled.FunctionTypes, bundled.ProductGroups, [company, .. bundled.SymbolGroupLayers]);
        var rows = CatalogRows.Symbols(store.Current, arranged);

        Assert.Equal("acme/box", rows.Single(r => r.Key.ToString() == "dcad.iec/fuse").Category);
        Assert.DoesNotContain(rows, r => r.Key.ToString() == "dcad.iec/lamp");
        var after = Dcad.IO.Project.ProjectFormat.Serialize(store.Current);
        Assert.Equal(before.Keys.Order(), after.Keys.Order());
        Assert.All(before, f => Assert.Equal(f.Value, after[f.Key]));
        Assert.DoesNotContain(before.Values, f => System.Text.Encoding.UTF8.GetString(f).Contains("dcad/protection", StringComparison.Ordinal));
    }

    [AvaloniaFact]
    public void TheStandardFilter_IsTheSymbolTabsOnly()
    {
        var symbols = Open(SchematicPages.InsertSymbolTab);
        Assert.Equal(["IEC 60617"], symbols.Standards.Skip(1));
        symbols.SelectedStandard = symbols.Standards[1];
        Assert.True(symbols.IsFiltered);
        Assert.All(symbols.Rows, r => Assert.Equal("IEC 60617", r.Standard));

        symbols.SelectedTab = symbols.Tabs.Single(t => t.IsParts);
        Assert.False(symbols.HasStandards);
        Assert.False(symbols.IsFiltered);
    }

    [AvaloniaFact]
    public void ThePartTree_FollowsTheProductGroups_AndAGroupHoldsThoseUnderIt()
    {
        var dialog = Open(SchematicPages.InsertPartTab);

        var loads = Assert.Single(dialog.Tree).Children.Single(c => c.Value == "electrical/loads");
        Assert.NotEmpty(loads.Children);
        dialog.SelectedCategory = loads;

        Assert.Equal(loads.Count, dialog.Rows.Count);
        Assert.Contains(dialog.Rows, r => r.Category == ProductGroupId.Lamp.Value);
    }

    [AvaloniaFact]
    public void ASymbolRow_SaysItsPinsStandardVariantAndTags_AndItsFacts()
    {
        var dialog = Open(SchematicPages.InsertSymbolTab);

        var block = Row(dialog, "dcad.iec/io-block-8-di");
        Assert.Equal(("9 pins", "IEC 60617", "A"), (block.Cells.First, block.Cells.Second, block.Cells.Third));
        Assert.Contains("plc", block.Cells.Fourth, StringComparison.Ordinal);
        Assert.Equal("40 × 15 mm", block.Facts.Single(f => f.Label == Dcad.Modules.Schematic.SchematicStrings.FactDimensions).Value);

        // The symbols of one block are its variants, by id.
        Assert.Equal("A", Row(dialog, "dcad.iec/hall-sensor").Cells.Third);
        Assert.Equal("B", Row(dialog, "dcad.iec/sensor-3wire").Cells.Third);
        Assert.Equal("C", Row(dialog, "dcad.iec/sensor-pressure").Cells.Third);
    }

    [AvaloniaFact]
    public void TheFilter_KeepsRowsByPins_ShowsItIsOn_AndClears()
    {
        var dialog = Open(SchematicPages.InsertSymbolTab);
        var all = dialog.Rows.Count;
        Assert.False(dialog.IsFiltered);

        dialog.SelectedPins = dialog.PinRanges.Single(p => p.Label == "3");
        Assert.NotEmpty(dialog.Rows);
        Assert.All(dialog.Rows, r => Assert.Equal(3, r.PinCount));
        Assert.True(dialog.IsFiltered);

        dialog.ClearFilterCommand.Execute(null);
        Assert.Equal(all, dialog.Rows.Count);
        Assert.False(dialog.IsFiltered);
    }

    [AvaloniaFact]
    public void TheFilter_KeepsTheProjectsOwn()
    {
        var shell = NewShell();
        var page = SchematicPages.For(shell.Host).Active!;
        Assert.True(page.UsePlaceSymbol(SymbolRef.Parse("dcad.iec/fuse")));
        page.PointerDown(new Point2(50, 50));
        page.PointerUp(new Point2(50, 50));
        page.UseSelect();
        var dialog = SchematicPages.For(shell.Host).InsertSelection(SchematicPages.InsertSymbolTab)!;

        dialog.SelectedSource = Dcad.Modules.Schematic.SchematicStrings.SourceProject;

        Assert.Equal("dcad.iec/fuse", Assert.Single(dialog.Rows).Key.ToString());
        dialog.Reload();
        Assert.Single(dialog.Rows); // the filter stays when the libraries change
    }

    [AvaloniaTheory]
    [InlineData("PLACESYM", "dcad.iec/fuse")]
    [InlineData("PLACEPART", "generic/lamp-h7-12v-55w")]
    public void WhatIsChosen_IsInHandWithTheTurnThePreviewShowed(string command, string id)
    {
        var shell = NewShell(new Answering(dialog =>
        {
            Assert.True(dialog.CanTurn);
            dialog.SelectedRow = Row(dialog, id);
            dialog.RotationIndex = 1;
            dialog.AcceptCommand.Execute(null);
        }));
        var page = SchematicPages.For(shell.Host).Active!;

        shell.CommandLine.Invoke(command);
        Dispatcher.UIThread.RunJobs();
        page.PointerDown(new Point2(50, 50));
        page.PointerUp(new Point2(50, 50));

        var placed = Assert.Single(shell.Session.Store!.Current.Sheets.Values.Single().Symbols.Values);
        Assert.Equal(Rotation.R90, placed.Rotation);
    }

    private sealed class Answering(Action<CatalogSelectionViewModel> answer) : Dcad.App.Services.IDialogService
    {
        public Task ShowAsync(object dialog)
        {
            answer(Assert.IsType<CatalogSelectionViewModel>(Assert.IsType<CatalogSelectionDialog>(dialog).DataContext));
            return Task.CompletedTask;
        }
    }

    [AvaloniaTheory]
    [InlineData("symbol", "dcad.iec/io-block-8-di", "dcad/io", false)]
    [InlineData("symbol", "dcad.iec/io-block-8-di", "dcad/io", true)]
    [InlineData("symbol", "dcad.iec/switch-ignition", null, false)]
    [InlineData("part", "generic/relay-2co", null, false)]
    public void TheDialog_IsCaptured(string tab, string id, string? group, bool dark)
    {
        var output = Environment.GetEnvironmentVariable("DCAD_UI_SCREENSHOTS") == "1"
            ? Path.Combine(RepoRoot(), "docs", "ui", "shots", "CR39")
            : Path.Combine(Path.GetTempPath(), "dcad-screenshots-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(output);
        var application = Avalonia.Application.Current!;
        application.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        var model = Open(tab);
        var dialog = new CatalogSelectionDialog { DataContext = model };
        try
        {
            dialog.Show();
            Dispatcher.UIThread.RunJobs();
            if (group is not null)
            {
                model.SelectedCategory = model.Categories.Single(c => c.Value == group);
                model.SelectedCategory.IsExpanded = true;
            }

            model.SelectedRow = Row(model, id);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(group, model.SelectedCategory?.Value); // the tree shows the choice, it does not drop it
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            using var frame = dialog.CaptureRenderedFrame();
            Assert.NotNull(frame);
            frame.Save(Path.Combine(output, $"insert-{tab}-{id.Split('/')[1]}{(dark ? "-dark" : "")}.png"), new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
        }
        finally
        {
            dialog.Close();
            application.RequestedThemeVariant = ThemeVariant.Default;
        }
    }
}
