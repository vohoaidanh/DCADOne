// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Headless.XUnit;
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
}
