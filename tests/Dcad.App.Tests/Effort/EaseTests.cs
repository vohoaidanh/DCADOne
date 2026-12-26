// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using Dcad.App.Views;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Library.PartEditor.Editor;
using Dcad.Modules.Schematic.Navigation;
using Dcad.Modules.Schematic.Pages;
using Dcad.Sdk.Ui;

namespace Dcad.App.Tests.Effort;

/// <summary>CR-55: what makes the drawing short - the palette, pieces that follow each other, a component changed on the page it was made on.</summary>
[Collection(nameof(AppLanguage))]
public sealed class EaseTests
{
    private static WholeAppRun Open(string language, string name, double width = 1600)
    {
        var app = new WholeAppRun(language, name);
        app.Window.Width = width;
        WholeAppRun.Wait(app.Library.ReloadAsync());
        app.NewProjectFolder = Path.Combine(app.Folder, "Ease.dcad");
        WholeAppRun.Wait(app.Shell.Session.NewProjectCommand.ExecuteAsync(null));
        app.Window.Settle();
        return app;
    }

    private static void Click(SheetEditorViewModel page, double x, double y)
    {
        page.PointerMove(new Point2(x, y));
        page.PointerDown(new Point2(x, y));
        page.PointerUp(new Point2(x, y));
        WholeAppRun.Settle();
    }

    private static PaletteViewModel Palette(WholeAppRun app) =>
        Assert.IsType<PaletteViewModel>(app.Window.GetVisualDescendants().OfType<PaletteTabView>().Single().DataContext);

    [AvaloniaFact]
    public void ThePalette_FindsTheNameFirst_AndRealPartsBesideIt_AndMarksWhatIsInHand()
    {
        using var app = Open("en", "palette");
        var palette = Palette(app);
        Assert.Equal("Most used", palette.Groups[0].Title);
        Assert.Equal(["Battery", "Chassis ground", "Fuse", "Toggle switch"], palette.Groups[0].Items.Take(4).Select(i => i.Title));

        palette.SearchText = "lamp";
        Assert.Equal("Lamp", palette.Found[0].Title); // not the dual lamp, which the catalogue lists before it
        Assert.NotEmpty(palette.FoundParts);
        app.Look("palette found");

        palette.TakeFirstCommand.Execute(null);
        WholeAppRun.Settle();
        Assert.True(palette.Found[0].IsInHand);
        SchematicPages.For(app.Shell.Host).Active!.UseSelect();
        Assert.False(palette.Found[0].IsInHand);

        // A real part starred is in Most used from then on.
        var part = palette.FoundParts[0];
        palette.ToggleCommonCommand.Execute(part);
        Assert.Contains(palette.Groups[0].Items, i => i.Title == part.Title);
    }

    [AvaloniaTheory]
    [InlineData("en", 1366)]
    [InlineData("vi", 1366)]
    public void WhatWasOnlyTyped_IsOnTheViewTab_AndInTheMenuOfThePage(string language, double width)
    {
        using var app = Open(language, "places-" + language, width);
        var page = SchematicPages.For(app.Shell.Host).Active!;
        app.Shell.Ribbon.SelectedTab = app.Shell.Ribbon.Tabs.Single(t => t.Id == "view");
        app.Window.Settle();
        app.Look("view tab");
        foreach (var id in new[] { "SR-VIEW-13", "SR-VIEW-14", "SR-VIEW-15" })
        {
            Assert.True(app.Shell.Ribbon.FindItem(id)!.IsAvailable);
        }

        // Nothing copied: nothing to paste many times.
        Assert.DoesNotContain(PageContextMenu.Entries(app.Shell.Host, page), e => e.CommandLine.StartsWith("PASTEMULTIPLE", StringComparison.Ordinal));
        Assert.True(app.Shell.Session.Store!.Execute(new Core.Commands.Sheets.AddText(page.SheetId, new TextNote { Id = TextNoteId.New(), Text = "note", Position = new Point2(60, 60) })).Succeeded);
        app.Run("SELECTALL");
        app.Run("COPY");
        page.State.ReplaceSelection([]);

        var entry = PageContextMenu.Entries(app.Shell.Host, page).Single(e => e.CommandLine.StartsWith("PASTEMULTIPLE", StringComparison.Ordinal));
        app.Answer<PasteMultipleViewModel>(d =>
        {
            d.Count = 3;
            d.PasteCommand.Execute(null);
        });
        app.Run(entry.CommandLine);
        WholeAppRun.Settle();
        Assert.Contains(nameof(PasteMultipleDialog), app.Dialogs);
        Assert.Equal(4, app.Shell.Session.Store!.Current.Sheets[page.SheetId].Texts.Count);
    }

    [AvaloniaFact]
    public void APickedGround_IsAPlaceOfTheProjectsGroundPoint_InItsOwnStyle()
    {
        using var app = Open("en", "ground");
        var store = app.Shell.Session.Store!;
        var page = SchematicPages.For(app.Shell.Host).Active!;
        app.Run("PLACESYM dcad.iec/ground-chassis");
        Click(page, 60, 100);
        page.UseSelect();
        app.Run("PLACESYM dcad.iec/ground-signal");
        Click(page, 120, 100);

        Assert.Single(store.Current.Devices);
        Assert.Equal([GroundStyle.Chassis, GroundStyle.Signal],
            store.Current.Sheets[page.SheetId].Symbols.Values.OrderBy(s => s.Position.X).Select(s => GroundStyle.Of(store.Current, s)));
    }

    [AvaloniaFact]
    public void ARelayPart_IsPlacedCoilThenContact_AndEscLeavesTheContactForLater()
    {
        using var app = Open("en", "pieces");
        var store = app.Shell.Session.Store!;
        var page = SchematicPages.For(app.Shell.Host).Active!;
        app.Run("PLACEPART hella/4rd-933-332-091");
        Click(page, 60, 100);
        Click(page, 60, 140);
        Assert.Single(store.Current.Devices);
        Click(page, 120, 100); // the next relay
        page.Cancel();
        Assert.Equal(2, store.Current.Devices.Count);
        Assert.Equal(3, store.Current.Sheets[page.SheetId].Symbols.Count);
        Assert.IsType<Dcad.Canvas.Tools.SelectTool>(page.ActiveTool);
    }

    [AvaloniaFact]
    public void AComponent_IsChangedOnTheSamePage_InTheProjectAndInItsLibrary_AndItsWiresFollow()
    {
        using var app = Open("en", "edit");
        var store = app.Shell.Session.Store!;
        var page = SchematicPages.For(app.Shell.Host).Active!;
        app.Answer<NewPartViewModel>(d =>
        {
            d.ChooseKindCommand.Execute(d.Kinds.Single(k => k.Start.Id == "fuse"));
            (d.Maker, d.PartNumber) = ("Acme", "F-1");
            d.SaveAndPlaceCommand.Execute(null);
            Assert.True(d.IsSaved, d.Error);
        });
        app.Run("NEWPART");
        WholeAppRun.Wait(app.Shown);
        Click(page, 60, 100);
        Click(page, 120, 100);
        page.UseSelect();
        var id = PartId.Parse("acme/f-1");
        var (f1, f2) = (store.Current.Devices.Values.Single(d => d.Tag == "F1"), store.Current.Devices.Values.Single(d => d.Tag == "F2"));
        Assert.True(store.Execute(new AddWire(new Wire { Id = WireId.New(), Number = "1", A = new PinRef(f1.Id, "P", "2"), B = new PinRef(f2.Id, "P", "1"), CsaMm2 = 1, Color = "RD" })).Succeeded);

        app.Shell.Host.Selection.SelectEntities(new SelectionTarget { Devices = System.Collections.Immutable.ImmutableHashSet.Create(f1.Id) });
        app.Answer<NewPartViewModel>(d =>
        {
            Assert.True(d.IsEditing);
            Assert.False(d.PlacesByDefault);
            Assert.Null(d.ToDo);
            Assert.NotNull(d.AlsoLibraryText);
            app.Look(app.Dialog!, "edit component");
            d.Pieces[0].Points[1].Pin = "OUT";
            d.SaveCommand.Execute(null);
            Assert.True(d.IsSaved, d.Error);
        });
        app.Run("EDITCOMPONENT");
        WholeAppRun.Wait(app.Shown);
        WholeAppRun.Wait(app.Library.ReloadAsync());

        Assert.Equal(["1", "OUT"], store.Current.LocalParts[id].ConnectionPoints.Single().Pins.Select(p => p.Id));
        Assert.Equal("OUT", Assert.Single(store.Current.Wires.Values).A.Pin);
        Assert.True(app.Library.Catalog.TryGetPart(id, out var kept));
        Assert.Equal(["1", "OUT"], kept.ConnectionPoints.Single().Pins.Select(p => p.Id));

        // dcad's own component cannot be written: the same page keeps it in the user's library, under its own id, and says so.
        app.Answer<NewPartViewModel>(d => Assert.Equal((true, "user.local", true), (d.IsEditing, d.SelectedTarget!.Value, d.Note is not null)));
        app.Run("EDITCOMPONENT hella/4rd-933-332-091");
        WholeAppRun.Wait(app.Shown);
    }

    /// <summary>A laptop: every item of the Home tab is on the screen, in the longer language.</summary>
    [AvaloniaTheory]
    [InlineData("en", 1366)]
    [InlineData("vi", 1366)]
    [InlineData("vi", 1600)]
    public void TheHomeTab_FitsTheWindow(string language, double width)
    {
        using var app = Open(language, $"narrow {width}", width);
        app.Look("home");
        var body = app.Window.GetVisualDescendants().OfType<RibbonView>().Single().GetVisualDescendants().OfType<ScrollViewer>().Single();
        Assert.True(body.Extent.Width <= body.Viewport.Width + 1, $"{body.Extent.Width} in {body.Viewport.Width}");
        SchematicPages.For(app.Shell.Host).Active!.UseWire();
        app.Look("wire");
        app.Answer<NewPartViewModel>(d =>
        {
            d.ChooseKindCommand.Execute(d.Kinds.Single(k => k.Start.Id == "relay"));
            app.Dialog!.Settle();
            app.Look(app.Dialog!, "new component");
        });
        app.Run("NEWPART");
        WholeAppRun.Wait(app.Shown);
        Assert.True(!app.Wrong.Any(), string.Join('\n', app.Wrong));
    }

    /// <summary>CR-56: the pins of a controller are typed as in a spreadsheet - Enter goes to the next line and does not save -, lines are ticked
    /// one by one or from the last to this one, and the page reads right in both languages.</summary>
    [AvaloniaTheory]
    [InlineData("en")]
    [InlineData("vi")]
    public void ThePinsOfAController_AreASpreadsheet(string language)
    {
        using var app = Open(language, "pins");
        app.Answer<NewPartViewModel>(d =>
        {
            var dialog = app.Dialog!;
            d.ChooseKindCommand.Execute(d.Kinds.Single(k => k.Start.Id == "module"));
            (d.Maker, d.PartNumber) = ("Acme", "C-1");
            d.PastePins("1\tVBAT\n2\tGND\n3\tCAN_H\n4\tCAN_L\n5\tLamp left\n6\tn.c.\n7\tDIN1\n8\tDIN2");
            dialog.Settle();
            app.Look(dialog, "pins pasted");
            Assert.Null(d.ToDo);
            List<ListBoxItem> Lines() => [.. dialog.GetVisualDescendants().OfType<ListBox>().Single(l => l.Name == "ChannelList").GetVisualDescendants().OfType<ListBoxItem>()];
            TextBox Name(int line) => Lines()[line].GetVisualDescendants().OfType<TextBox>().Single(t => t.Name == "NameCell");

            Name(0).Focus();
            Name(0).SelectAll();
            dialog.KeyTextInput("KL30");
            dialog.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            dialog.KeyTextInput("KL31");
            WholeAppRun.Settle();
            Assert.False(d.IsSaved);
            Assert.Equal(["KL30", "KL31"], d.Channels.Take(2).Select(c => c.Name));

            void Tick(int line, RawInputModifiers with = RawInputModifiers.None)
            {
                var at = Lines()[line].TranslatePoint(new Point(18, 13), dialog)!.Value;
                dialog.MouseDown(at, MouseButton.Left, with);
                dialog.MouseUp(at, MouseButton.Left, with);
                WholeAppRun.Settle();
            }

            Assert.Equal(["Lamp left"], d.PickedChannels.Select(c => c.Name));
            Tick(3);
            Assert.Empty(d.PickedChannels);
            Tick(0);
            Tick(2, RawInputModifiers.Shift);
            Assert.Equal(["KL30", "KL31", "CAN"], d.Channels.Where(d.PickedChannels.Contains).Select(c => c.Name));
            Assert.Null(d.AllPicked);
            d.CancelCommand.Execute(null);
        });
        app.Run("NEWPART");
        WholeAppRun.Wait(app.Shown);
        Assert.True(!app.Wrong.Any(), string.Join('\n', app.Wrong));
    }

    /// <summary>CR-56: the Library page has each action once; the table for many parts says what is in it.</summary>
    [AvaloniaTheory]
    [InlineData("en")]
    [InlineData("vi")]
    public void TheLibraryPage_AndThePartsTable(string language)
    {
        using var app = Open(language, "library");
        app.Run("LIBRARY");
        var page = app.Window.GetVisualDescendants().OfType<Dcad.Modules.Library.Browser.LibraryManagerView>().Single();
        var library = (Dcad.Modules.Library.Browser.LibraryManagerViewModel)page.DataContext!;
        library.ShowPartsCommand.Execute(null);
        app.Window.Settle();
        app.Look("library");
        app.Answer<NewPartViewModel>(d => Assert.Equal((true, library.State.Selected!.Id), (d.IsEditing, d.IdOfEdited)));
        library.EditAction.Run();
        WholeAppRun.Wait(app.Shown);
        page.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "More").Flyout!.ShowAt(page);
        app.Look("library more");
        page.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "More").Flyout!.Hide();

        library.RunCommand.Execute("PARTS");
        app.Window.Settle();
        app.Look("parts table");
        var grid = app.Window.GetVisualDescendants().OfType<DataGrid>().Single(g => g.IsEffectivelyVisible);
        Assert.Contains(grid.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "amphenol/at06-4s"); // its cells had been empty
        Assert.True(!app.Wrong.Any(), string.Join('\n', app.Wrong));
    }
}
