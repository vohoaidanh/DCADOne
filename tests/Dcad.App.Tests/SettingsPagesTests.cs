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
using Dcad.Modules.Schematic;
using Dcad.Modules.Schematic.Pages;
using Dcad.Modules.Schematic.Settings;

namespace Dcad.App.Tests;

/// <summary>S7 DP-G2: the settings pages ST-01 to ST-07 - each value is kept after a restart, *Reset this page* gives the
/// defaults back, and what reads a setting follows it at once.</summary>
public sealed class SettingsPagesTests
{
    private static readonly SheetId Page = SheetId.New();

    private static string NewSettingsFile() => Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json");

    private static MainWindowViewModel Shell(string file, bool withProject = false)
    {
        var shell = new MainWindowViewModel(new AppSettingsStore(file));
        if (withProject)
        {
            var store = new DocumentStore(ProjectDocument.Create("Settings", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
            Assert.True(store.Execute(new AddSheet(new Sheet { Id = Page, Number = 1, TemplateId = SheetTemplateDefaults.A3LandscapeId })).Succeeded);
            shell.Session.Store = store;
        }

        return shell;
    }

    [AvaloniaFact]
    public void EveryPage_IsListed_TheShellsFirst()
    {
        var shell = Shell(NewSettingsFile());
        var ids = shell.Plugins.SettingsPages.Select(p => p.Id).ToList();
        string[] expected = ["dcad.general", AppearanceSettingsViewModel.PageId, SchematicSettingsPages.CanvasId, SchematicSettingsPages.GridId,
            SchematicSettingsPages.DrawingId, SchematicSettingsPages.WireToolId, SchematicSettingsPages.PlacementId];
        Assert.All(expected, id => Assert.Contains(id, ids));

        using var dialog = new SettingsDialogViewModel(shell.Plugins.SettingsPages, shell.Host, (_, create) => create(), _ => { });
        Assert.Equal(["dcad.general", AppearanceSettingsViewModel.PageId], dialog.Pages.Take(2).Select(p => p.Id));
    }

    [AvaloniaFact]
    public void ModulePages_KeepTheirValuesAfterARestart_AndResetGivesTheDefaults()
    {
        var file = NewSettingsFile();
        var first = Shell(file);
        SchematicSettingsPages.FormOf(SchematicSettingsPages.CanvasId, first.Host).Row<CheckRow>(SchematicStrings.SettingCrosshair).Value = true;
        SchematicSettingsPages.FormOf(SchematicSettingsPages.GridId, first.Host).Row<NumberRow>(SchematicStrings.SettingSnapRadius).Value = 14;
        SchematicSettingsPages.FormOf(SchematicSettingsPages.WireToolId, first.Host).Row<ChoiceRow>(SchematicStrings.SettingSecondWire).SelectedIndex = 2;
        SchematicSettingsPages.FormOf(SchematicSettingsPages.PlacementId, first.Host).Row<CheckRow>(SchematicStrings.SettingRepeatPlacement).Value = false;

        var again = Shell(file); // a restart: a new shell over the same settings file
        var settings = SchematicPages.For(again.Host).Settings;
        Assert.True(settings.Crosshair);
        Assert.Equal(14, settings.SnapRadiusPx);
        Assert.Equal(SecondWireMode.Splice, settings.SecondWire);
        Assert.Equal(SecondWireMode.Splice, SchematicPages.For(again.Host).WireDefaults.SecondWire); // the Tool tab starts from it
        Assert.False(settings.RepeatPlacement);

        foreach (var page in again.Plugins.SettingsPages.Where(p => p.Id.StartsWith("schematic.", StringComparison.Ordinal)))
        {
            page.Reset(again.Host);
        }

        Assert.Equal((false, 8, SecondWireMode.Ask, true), (settings.Crosshair, settings.SnapRadiusPx, settings.SecondWire, settings.RepeatPlacement));
    }

    [AvaloniaFact]
    public void ThePage_FollowsTheSettingsAtOnce()
    {
        var shell = Shell(NewSettingsFile(), withProject: true);
        var pages = SchematicPages.For(shell.Host);
        var editor = pages.Open(Page)!;
        var settings = pages.Settings;

        settings.SnapRadiusPx = 12;
        settings.SnapPin = false;
        Assert.Equal(12, editor.Snapping.ToleranceScreenPx);
        Assert.False(editor.Snapping.SnapToPins);

        settings.GridLines = true;
        settings.SmoothZoom = false;
        settings.Crosshair = true;
        Assert.True(editor.GridLines && editor.ShowCrosshair && !editor.SmoothZoom);

        settings.HoverHighlight = false;
        editor.PointerMove(new Point2(10, 10));
        Assert.Null(editor.State.Hover);

        settings.ShowCrossReferences = false;
        Assert.False(editor.ShowCrossReferences);

        settings.WireContinuous = false;
        Assert.False(pages.WireDefaults.Continuous);
        pages.WireDefaults.SecondWire = SecondWireMode.Allow; // the Tool tab writes the setting back
        Assert.Equal(SecondWireMode.Allow, settings.SecondWire);

        settings.PlaceRemainingSymbols = false;
        Assert.False(pages.SymbolDefaults.PlaceRemaining);
    }

    [AvaloniaFact]
    public void DrawingDefaults_EditTheOpenProject_OneStep_AndAreDisabledWithoutOne()
    {
        var none = Shell(NewSettingsFile());
        Assert.False(SchematicSettingsPages.FormOf(SchematicSettingsPages.DrawingId, none.Host).Row<CheckRow>(SchematicStrings.SettingPinNumbers).IsEnabled);

        var shell = Shell(NewSettingsFile(), withProject: true);
        var pins = SchematicSettingsPages.FormOf(SchematicSettingsPages.DrawingId, shell.Host).Row<CheckRow>(SchematicStrings.SettingPinNumbers);
        Assert.True(pins.IsEnabled && pins.Value);
        pins.Value = false;
        Assert.False(shell.Session.Store!.Current.Settings.Drawing.ShowPinNumbers);
        shell.Session.Store.Undo();
        Assert.True(shell.Session.Store.Current.Settings.Drawing.ShowPinNumbers);
    }

    [AvaloniaFact]
    public void TheGroundSymbol_OfTheProject_IsChosenOnTheDrawingPage_OneStep()
    {
        var shell = Shell(NewSettingsFile(), withProject: true);
        var ground = SchematicSettingsPages.FormOf(SchematicSettingsPages.DrawingId, shell.Host).Row<ChoiceRow>(SchematicStrings.SettingGroundSymbol);
        Assert.Equal(0, ground.SelectedIndex); // chassis

        ground.SelectedIndex = 2;

        Assert.Equal(Dcad.Core.Model.GroundStyle.Signal, shell.Session.Store!.Current.Settings.Drawing.GroundSymbol);
        shell.Session.Store.Undo();
        Assert.Equal(Dcad.Core.Model.GroundStyle.Chassis, shell.Session.Store.Current.Settings.Drawing.GroundSymbol);
    }

    [AvaloniaFact]
    public void CR21_TheProjectsTextHeights_AreChosenOnTheDrawingPage_PerKind()
    {
        var shell = Shell(NewSettingsFile(), withProject: true);
        var pinNumbers = SchematicSettingsPages.FormOf(SchematicSettingsPages.DrawingId, shell.Host).Row<ChoiceRow>(SchematicStrings.SettingPinNumberHeight);
        Assert.Equal(0, pinNumbers.SelectedIndex); // built in

        pinNumbers.SelectedIndex = 1; // 1.8 mm

        Assert.Equal(1.8, shell.Session.Store!.Current.Settings.Drawing.TextStyles[Dcad.Core.Model.TextField.KindPinNumber].HeightMm);
        pinNumbers.SelectedIndex = 0;
        Assert.Empty(shell.Session.Store.Current.Settings.Drawing.TextStyles);
    }

    [AvaloniaFact]
    public void Appearance_AndLanguage_AreTheShells_KeptAfterARestart()
    {
        var file = NewSettingsFile();
        var shell = Shell(file);
        _ = new AppearanceSettingsViewModel(shell) { ScaleIndex = 2, PromptNearCursor = false, ShowGrid = false, ThemeIndex = 2 };
        Assert.Equal(1.1, shell.UiScaleFactor, 3);
        Assert.False(shell.CommandInput.ShowsPrompt);
        _ = new GeneralSettingsViewModel(new AppSettingsStore(file), shell) { LanguageIndex = 1 };

        var saved = new AppSettingsStore(file).Load();
        Assert.Equal((110, false, false, AppTheme.Dark, "vi"), (saved.UiScale, saved.PromptNearCursor, saved.ShowGrid, saved.Theme, saved.Language));

        AppearanceSettingsViewModel.Reset(shell);
        Assert.Equal((100, true, true, AppTheme.System), (shell.UiScale, shell.PromptNearCursor, shell.IsGridVisible, shell.Theme));
    }
}
