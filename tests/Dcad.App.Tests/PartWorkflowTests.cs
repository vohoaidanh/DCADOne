// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Library.PartEditor.Editor;
using Dcad.Modules.Library.PartEditor.Views;
using Dcad.Modules.Schematic.Pages;

namespace Dcad.App.Tests;

/// <summary>CR-52 c in the app's own window: a part in three steps, with a symbol drawn on the way, saved and placed.</summary>
[Collection(nameof(AppLanguage))]
public sealed class PartWorkflowTests
{
    [AvaloniaTheory]
    [InlineData("en")]
    [InlineData("vi")]
    public void APartIsMadeInThreeSteps_WithASymbolDrawnOnTheWay_AndPlaced(string language)
    {
        using var app = new WholeAppRun(language, "part");
        WholeAppRun.Wait(app.Library.ReloadAsync());
        var store = new DocumentStore(ProjectDocument.Create("Machine", DateTimeOffset.UnixEpoch), new CommandContext(app.Library.Catalog));
        Assert.True(store.Execute(new AddSheet(new Sheet { Id = SheetId.New(), Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId })).Succeeded);
        app.Shell.Session.Store = store;
        WholeAppRun.Settle();

        // Step one and two; the coil gets a symbol of its own, drawn in the symbol editor.
        app.Answer<NewPartViewModel>(d =>
        {
            d.ChooseKindCommand.Execute(d.Kinds.Single(k => k.Start.Id == "relay"));
            d.NextCommand.Execute(null);
            d.Pieces[0].Points.Single(p => p.Point == "A1").Pin = "1";
            d.Pieces[0].ChooseCommand.Execute(null);
            WholeAppRun.Settle();
            app.Look(app.Dialog!, "new part pieces");
            d.Pieces[0].DrawNewCommand.Execute(null);
        });
        app.Answer<NewSymbolViewModel>(d =>
        {
            Assert.Equal("dcad/coil", Assert.Single(d.Types).Type.Id.Value); // what it draws is settled
            d.Name = language == "vi" ? "Cuộn của tôi" : "My coil";
            d.DrawCommand.Execute(null);
        });
        app.Run("NEWPART");
        WholeAppRun.Wait(app.Shown);
        var editor = Assert.IsType<PartEditorViewModel>(app.Window.GetVisualDescendants().OfType<SymbolEditorView>().Single().DataContext);
        editor.ConfirmSave = _ => Task.FromResult(true);
        Assert.True(editor.CanGoBack);
        app.Look("symbol for a part");

        // Saved, the dialog is back on the same step with the symbol and the pin typed before; then its number, and onto the page.
        app.Answer<NewPartViewModel>(d =>
        {
            Assert.Equal(NewPartStep.Pieces, d.Step);
            Assert.Equal(language == "vi" ? "user.sym/cuon-cua-toi" : "user.sym/my-coil", d.Pieces[0].SelectedDrawing!.Symbol.Id.Value);
            Assert.Equal("1", d.Pieces[0].Points.Single(p => p.Point == "A1").Pin);
            d.NextCommand.Execute(null);
            d.Maker = "Bosch";
            d.PartNumber = "0 332 209 150";
            d.SelectedTarget = d.Targets.Single(t => t.Value == "user.local");
            WholeAppRun.Settle();
            app.Look(app.Dialog!, "new part number");
            Assert.True(d.SaveAndPlaceCommand.CanExecute(null), d.ToDo);
            d.SaveAndPlaceCommand.Execute(null);
            Assert.True(d.IsSaved, d.Error);
        });
        SchematicPages.For(app.Shell.Host).Open(store.Current.Sheets.Keys.Single());
        WholeAppRun.Settle();
        WholeAppRun.Wait(editor.SaveAndGoBackCommand.ExecuteAsync(null));
        WholeAppRun.Wait(app.Shown);
        Assert.Empty(app.Answers);
        Assert.Empty(app.Window.GetVisualDescendants().OfType<SymbolEditorView>());
        WholeAppRun.Wait(app.Library.ReloadAsync());
        Assert.True(app.Library.Catalog.TryGetPart(PartId.Parse("bosch/0-332-209-150"), out var part));
        Assert.Equal(["30", "85", "1", "87", "87a"], part.ConnectionPoints.Single().Pins.Select(p => p.Id));
        Assert.DoesNotContain(app.Library.Problems, p => (p.File + p.Message).Contains("0-332-209-150", StringComparison.Ordinal));

        // In hand on the page: a click makes K1 of the part.
        var page = SchematicPages.For(app.Shell.Host).Active!;
        page.PointerMove(new Point2(100, 150));
        page.PointerDown(new Point2(100, 150));
        page.PointerUp(new Point2(100, 150));
        WholeAppRun.Settle();
        var device = Assert.Single(store.Current.Devices.Values);
        Assert.Equal("K1", device.Tag);

        Assert.True(!app.Wrong.Any(), string.Join('\n', app.Wrong));
    }

    /// <summary>CR-53: a controller of fifty channels is a few adds, in low lines with no pictures; its channels are drawn on a page.</summary>
    [AvaloniaTheory]
    [InlineData("en")]
    [InlineData("vi")]
    public void AControllerOfFiftyChannels_IsAFewAdds(string language)
    {
        using var app = new WholeAppRun(language, "controller");
        WholeAppRun.Wait(app.Library.ReloadAsync());
        var store = new DocumentStore(ProjectDocument.Create("Machine", DateTimeOffset.UnixEpoch), new CommandContext(app.Library.Catalog));
        app.Shell.Session.Store = store;
        app.Answer<NewPartViewModel>(d =>
        {
            d.ChooseKindCommand.Execute(d.Kinds.Single(k => k.Start.Id == "module"));
            d.NextCommand.Execute(null);
            WholeAppRun.Settle();
            app.Look(app.Dialog!, "controller empty");
            foreach (var (type, count, current) in new[] { ("dcad/io-di", 24, ""), ("dcad/io-ai", 8, ""), ("dcad/io-do-hs", 16, "2.5"), ("dcad/io-can", 2, "") })
            {
                var line = d.NewChannels;
                line.Type = line.Types.Single(t => t.Type.Id.Value == type);
                (line.Count, line.MaxCurrent) = (count.ToString(System.Globalization.CultureInfo.InvariantCulture), current);
                if (type == "dcad/io-do-hs")
                {
                    line.PinsText = "X2.1"; // on a second connector
                }

                Assert.True(line.CanAdd, line.Preview);
                line.AddCommand.Execute(null);
                if (type == "dcad/io-do-hs")
                {
                    WholeAppRun.Settle();
                    d.ReadAlso(null);
                    d.AlsoChoices.Single(c => c.Name == line.Types.Single(t => t.Type.Id.Value == "dcad/io-pwm").Name).IsOn = true;
                    WholeAppRun.Settle();
                    app.Look(app.Dialog!, "controller outputs");
                    var shown = app.Dialog!.GetVisualDescendants().OfType<ListBox>().Single(l => l.Name == "ChannelList");
                    Assert.NotNull(shown.ContainerFromIndex(d.Channels.Count - 1)); // the run just added is in view
                }
            }

            WholeAppRun.Settle();
            var list = app.Dialog!.GetVisualDescendants().OfType<ListBox>().Single(l => l.Name == "ChannelList");
            Assert.Equal(2, list.SelectedItems!.Count); // the run just added
            list.SelectedItems.Clear();
            list.ScrollIntoView(0);
            WholeAppRun.Settle();
            list.SelectedItems.Add(d.Channels[1]);
            list.SelectedItems.Add(d.Channels[2]);
            WholeAppRun.Settle();
            Assert.Equal(2, d.PickedChannels.Count);
            app.Look(app.Dialog!, "controller channels");
            var lines = list.GetVisualDescendants().OfType<ListBoxItem>().ToList();
            Assert.All(lines, l => Assert.InRange(l.Bounds.Height, 20, 28));
            Assert.True(list.Bounds.Height / 26 >= 10, $"{list.Bounds.Height}");
            Assert.True(lines.Count < d.Channels.Count, "only the lines in view are made");

            // The list of a line's other kinds opens on it, with the kinds that fit.
            var also = list.ContainerFromIndex(5)!.GetVisualDescendants().OfType<Button>().First(b => b.Classes.Contains("also"));
            also.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            WholeAppRun.Settle();
            Assert.Same(d.Channels[5], Assert.Single(d.PickedChannels));
            Assert.True(d.AlsoChoices.Count >= 3);
            var flyout = Assert.IsType<Flyout>(app.Dialog!.FindResource("AlsoFlyout"));
            Assert.True(flyout.IsOpen);
            Assert.Equal(d.AlsoChoices.Count, ((Control)flyout.Content!).GetVisualDescendants().OfType<CheckBox>().Count());
            flyout.Hide();
            d.PickedChannels.Clear();
            d.PickedChannels.Add(d.Channels[1]);
            d.PickedChannels.Add(d.Channels[2]);

            // Scrolled to the end and back, no line has lost what it is.
            list.ScrollIntoView(d.Channels.Count - 1);
            WholeAppRun.Settle();
            list.ScrollIntoView(0);
            WholeAppRun.Settle();
            Assert.Equal([24, 8, 16, 2], d.Channels.GroupBy(c => c.Type).Select(g => g.Count()));

            // Delete takes the selected lines away, but a letter away while a cell is typed in.
            var cell = list.ContainerFromIndex(1)!.GetVisualDescendants().OfType<TextBox>().First();
            cell.Focus();
            cell.CaretIndex = 0;
            app.Dialog!.KeyPress(Key.Delete, RawInputModifiers.None, PhysicalKey.Delete, null);
            Assert.Equal((50, "I2"), (d.Channels.Count, d.Channels[1].Name));
            list.ContainerFromIndex(1)!.Focus();
            app.Dialog!.KeyPress(Key.Delete, RawInputModifiers.None, PhysicalKey.Delete, null);
            Assert.Equal(48, d.Channels.Count);

            d.NextCommand.Execute(null);
            (d.Maker, d.PartNumber) = ("Acme", "C50");
            d.SelectedTarget = d.Targets.Single(t => t.Value == "user.local");
            d.SaveCommand.Execute(null);
            Assert.True(d.IsSaved, d.Error ?? d.ToDo);
        });
        app.Run("NEWPART");
        WholeAppRun.Wait(app.Shown);

        WholeAppRun.Wait(app.Library.ReloadAsync());
        Assert.True(app.Library.Catalog.TryGetPart(PartId.Parse("acme/c50"), out var part));
        Assert.Equal((48, 50), (part.Functions.Count, part.ConnectionPoints.Sum(p => p.Pins.Count)));
        Assert.All(part.Functions.Where(f => f.Name.StartsWith("DO", StringComparison.Ordinal)), f => Assert.Equal("dcad/io-pwm", f.Alternatives.Single().Value));
        Assert.Equal(["X1", "X2"], part.ConnectionPoints.Select(p => p.Id));
        Assert.DoesNotContain(app.Library.Problems, p => (p.File + p.Message).Contains("c50", StringComparison.Ordinal));
        Assert.True(!app.Wrong.Any(), string.Join('\n', app.Wrong));
    }

    /// <summary>The largest controller of the library, copied: its 75 channels are lines too.</summary>
    [AvaloniaFact]
    public void ACopiedController_ShowsItsChannelsAsLines()
    {
        using var app = new WholeAppRun("en", "controller copy");
        WholeAppRun.Wait(app.Library.ReloadAsync());
        Assert.True(app.Library.Catalog.TryGetPart(PartId.Parse("ifm/cr711s"), out var source));
        app.Answer<NewPartViewModel>(d =>
        {
            d.StartCopyCommand.Execute(null);
            d.SelectedPart = d.Parts.Single(p => p.Value == "ifm/cr711s");
            d.NextCommand.Execute(null);
            WholeAppRun.Settle();
            Assert.Equal((source.Functions.Count, 0), (d.Channels.Count, d.Pieces.Count));
            Assert.Null(d.ToDo);
            app.Look(app.Dialog!, "controller copied");
            d.NextCommand.Execute(null);
            d.PartNumber = "CR711S-mine";
            d.Maker = "ifm";
            d.SelectedTarget = d.Targets.Single(t => t.Value == "user.local");
            d.SaveCommand.Execute(null);
            Assert.True(d.IsSaved, d.Error ?? d.ToDo);
            Assert.Equal(source.Functions, d.Result!.Value.Part.Functions); // nothing typed, nothing changed
            Assert.Equal(source.ConnectionPoints, d.Result!.Value.Part.ConnectionPoints);
        });
        app.Run("NEWPART");
        WholeAppRun.Wait(app.Shown);
        Assert.Empty(app.Answers);
    }
}
