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
using Dcad.Drawing;
using Dcad.Modules.Library.PartEditor.Editing;
using Dcad.Modules.Library.PartEditor.Editor;
using Dcad.Modules.Library.PartEditor.Views;
using Dcad.Modules.Schematic.Pages;

namespace Dcad.App.Tests;

/// <summary>CR-52 b in the app's own window: a symbol is made, drawn, saved and placed, and it is of the type asked for.</summary>
[Collection(nameof(AppLanguage))]
public sealed class SymbolWorkflowTests
{
    private static PartEditorViewModel Editor(WholeAppRun app, bool readOnly = false) =>
        app.Window.GetVisualDescendants().OfType<SymbolEditorView>().Select(v => v.DataContext).OfType<PartEditorViewModel>().Single(e => e.IsReadOnly == readOnly);

    private static void Click(PartEditorViewModel editor, double x, double y)
    {
        editor.PointerPressed(new Point2(x, y), ToolModifiers.None, 1, 0.5);
        editor.PointerReleased(new Point2(x, y), ToolModifiers.None);
        WholeAppRun.Settle();
    }

    [AvaloniaTheory]
    [InlineData("en")]
    [InlineData("vi")]
    public void ASymbolIsMade_Drawn_Saved_AndPlaced_AsTheTypeItDraws(string language)
    {
        using var app = new WholeAppRun(language, "symbol");
        WholeAppRun.Wait(app.Library.ReloadAsync());
        var store = new DocumentStore(ProjectDocument.Create("Machine", DateTimeOffset.UnixEpoch), new CommandContext(app.Library.Catalog));
        Assert.True(store.Execute(new AddSheet(new Sheet { Id = SheetId.New(), Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId })).Succeeded);
        app.Shell.Session.Store = store;
        WholeAppRun.Settle();

        app.Answer<NewSymbolViewModel>(d =>
        {
            d.Search = language == "vi" ? "van dien" : "solen"; // Vietnamese typed without its marks
            WholeAppRun.Settle();
            d.SelectedType = d.Types.Single(t => t.Type.Id.Value == "dcad/solenoid");
            d.Name = language == "vi" ? "Van điện từ thuỷ lực" : "Hydraulic valve";
            d.SelectedTarget = d.Targets.Single(t => t.Value == "user.local");
            Assert.NotEmpty(d.Drawings);
            d.DrawCommand.Execute(null);
        });
        app.Run("NEWSYMBOL");
        WholeAppRun.Wait(app.Shown);
        var editor = Editor(app);
        editor.ConfirmSave = _ => Task.FromResult(true);
        Assert.True(editor.ArePointsComplete);
        app.Look("symbol editor");

        var shapes = editor.CurrentFunction!.Symbol!.Graphics.Count;

        // One pin taken away and put back: the list says which is missing and gives it its name again.
        editor.Session.Apply(SymbolEdits.Delete(editor.CurrentFunction!.Symbol!, SymbolItems.Of(pins: ["2"]), SymbolMode.Role));
        WholeAppRun.Settle();
        Assert.False(editor.ArePointsComplete);
        editor.ChoosePointCommand.Execute(editor.Points.Single(p => p.Name == "2"));
        app.Look("symbol editor pin missing");
        Click(editor, 15, 0);
        Assert.Equal(["1", "2"], editor.CurrentFunction!.Symbol!.Pins.Select(p => p.Id));
        Assert.Equal(shapes, editor.CurrentFunction!.Symbol!.Graphics.Count); // its line was still there: not drawn twice
        Assert.Contains(editor.Scene.Items, i => i is Dcad.Canvas.Rendering.TextRenderItem { Text: "-M1" }); // the letter the libraries give a solenoid
        editor.ChoosePointCommand.Execute(editor.Points.Single(p => p.Name == "2"));
        app.Look("symbol editor pin picked");
        Assert.True(WholeAppRun.Wait(editor.SaveAsync()), editor.Message);
        WholeAppRun.Wait(app.Library.ReloadAsync());

        var id = SymbolMode.SymbolOf(editor.Session.State)!.Id;
        Assert.True(app.Library.Catalog.TryGetSymbol(id, out var saved));
        Assert.Equal(FunctionTypeId.Parse("dcad/solenoid"), saved.Function);

        // Placed, it makes a device of that type - not a black box.
        SchematicPages.For(app.Shell.Host).Open(store.Current.Sheets.Keys.Single());
        WholeAppRun.Settle();
        app.Run($"PLACESYM {id}");
        var page = SchematicPages.For(app.Shell.Host).Active!;
        page.PointerMove(new Point2(100, 100));
        page.PointerDown(new Point2(100, 100));
        page.PointerUp(new Point2(100, 100));
        WholeAppRun.Settle();
        Assert.Equal(FunctionTypeId.Parse("dcad/solenoid"), Assert.Single(Assert.Single(store.Current.Devices.Values).Functions.Values).Type);

        // A symbol dcad ships is read only: the way out makes one of one's own from it.
        app.Run("EDITSYMBOL dcad.iec/relay-coil");
        var shipped = Editor(app, readOnly: true);
        app.Look("shipped symbol");
        app.Answer<NewSymbolViewModel>(d => d.DrawCommand.Execute(null));
        WholeAppRun.Wait(shipped.SaveAsAsync());
        var copy = Editor(app);
        Assert.Equal(FunctionTypeId.Parse("dcad/coil"), SymbolMode.SymbolOf(copy.Session.State)!.Function);
        Assert.True(copy.ArePointsComplete);

        Assert.True(!app.Wrong.Any(), string.Join('\n', app.Wrong));
    }
}
