// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Drawing;
using Dcad.Modules.Library.Catalog;
using Dcad.Modules.Library.PartEditor.Editing;
using Dcad.Modules.Library.PartEditor.Editor;

namespace Dcad.Modules.Library.Tests;

/// <summary>
/// The scenarios of the component editor (component-editor.md §2, K-01…K-08) end to end through the view models - the
/// acceptance of S4 as tests. K-06 is <see cref="SaveFlowTests"/>, K-07 <see cref="SymbolModeTests"/>.
/// </summary>
public sealed class ComponentEditorScenarioTests
{
    private const ToolModifiers None = ToolModifiers.None;

    private static readonly LibrarySymbol Lamp = new()
    {
        Id = SymbolRef.Parse("dcad.iec/lamp"),
        SourceLibrary = "dcad.base",
        Graphics = [new CirclePrimitive(Point2.Origin, 3)],
        Pins = [new LibrarySymbolPin("1", new Point2(-5, 0), Direction.Left), new LibrarySymbolPin("2", new Point2(5, 0), Direction.Right)],
    };

    private static (FakeLibraryService Library, TestHost Host) Setup()
    {
        var library = Samples.Service();
        library.Catalog = new InMemoryPartCatalog(library.Catalog.Parts, [Lamp]);
        library.AttributeDefs =
        [
            new AttributeDef("coilVoltage", AttributeKind.Text) { Names = ValueDictionary.Create([new KeyValuePair<string, string>("en", "Coil voltage")]), Categories = [ProductGroupId.Relay], Required = true },
            new AttributeDef("contactRating", AttributeKind.Text) { Names = ValueDictionary.Create([new KeyValuePair<string, string>("en", "Contact rating")]), Categories = [ProductGroupId.Relay], Required = true },
        ];
        return (library, new TestHost(library));
    }

    /// <summary>The New component dialog as the user fills it, then the editor on its draft (as NEWPART opens it).</summary>
    private static PartEditorViewModel NewComponent(TestHost host, string type, string maker, string number, params (string Key, string Value)[] options)
    {
        var dialog = new NewPartViewModel(host) { Maker = maker, PartNumber = number };
        dialog.Starts.Single(s => s.Start.Id == type).IsSelected = true;
        foreach (var (key, value) in options)
        {
            dialog.Options.Single(o => o.Option.Key == key).Value = value;
        }

        dialog.SelectedTarget = dialog.Targets.Single(t => t.Value == "user.local");
        Assert.True(dialog.CreateCommand.CanExecute(null), dialog.StartError ?? dialog.IdError);
        dialog.CreateCommand.Execute(null);
        var session = new PartEditSession(dialog.Draft!, PartEditorOpening.TargetOf(host, dialog.Result!.Value.Target), isNew: true, PartEditorOpening.CheckSources(host));
        return new PartEditorViewModel(host, session, (t, id) => PartEditorOpening.IsTaken(host, t, id)) { ConfirmSave = _ => Task.FromResult(true) };
    }

    private static void Click(PartEditorViewModel editor, double x, double y)
    {
        editor.PointerPressed(new Point2(x, y), None, 1, 0.5);
        editor.PointerReleased(new Point2(x, y), None);
    }

    [Fact]
    public async Task K01_AFivePinRelay_FromTheType_ItsAttributes_Saved()
    {
        var (library, host) = Setup();
        var editor = NewComponent(host, "relay", "Hella", "4RA 933 332");

        Assert.Equal(["coil", "contact"], editor.Functions.Select(f => f.Role));
        Assert.Equal(["30", "85", "86", "87", "87a"], editor.Pins.Select(p => p.Pin));
        Assert.Equal(3, editor.Links.Count);
        Assert.Equal(2, editor.Session.Checks.Count(c => c.Code == "ATTR_EMPTY"));

        editor.Select(EditorSelection.Component);
        var attributes = Assert.IsType<AttributesSection>(editor.VisibleSections.Single(s => s is AttributesSection));
        attributes.Fields.Single(f => f.Key == "attr:coilVoltage").Value = "12 V";
        attributes.Fields.Single(f => f.Key == "attr:contactRating").Value = "40 A";
        Assert.DoesNotContain(editor.Session.Checks, c => c.Code == "ATTR_EMPTY");

        Assert.True(await editor.SaveAsync());
        var saved = Assert.Single(library.SavedParts);
        Assert.Equal(("user.local", PartId.Parse("hella/4ra-933-332")), (saved.Source, saved.Part.Id));
        Assert.Equal("12 V", saved.Part.Properties["coilVoltage"]);
        Assert.Empty(library.SavedSymbols); // drawn by the bundled symbols
    }

    [Fact]
    public void PartPins_StandPastTheirPoints_AndTheSymbolsOwnPinNamesShowOnlyWhenAsked()
    {
        var symbol = new LibrarySymbol
        {
            Id = SymbolRef.Parse("user/four"),
            Pins = [new("L", new Point2(0, 0), Direction.Left), new("R", new Point2(15, 0), Direction.Right),
                new("U", new Point2(7.5, 5), Direction.Up), new("D", new Point2(7.5, -5), Direction.Down)],
        };
        var map = new PartFunction
        {
            Id = "coil",
            Type = FunctionTypes.BlackBox,
            Symbol = symbol.Id,
            Points = ValueDictionary.Create([new KeyValuePair<string, LocalPinRef>("L", new("P", "86")),
                new KeyValuePair<string, LocalPinRef>("R", new("P", "85")), new KeyValuePair<string, LocalPinRef>("U", new("P", "U"))]),
        };
        var function = new ComponentFunction("coil", map, symbol, DrawingSource.Own, []);
        var part = Samples.Part("user/k", "K", "ACME", ProductGroupId.Relay);

        var texts = ComponentScene.Build(function, part).Items.OfType<Dcad.Canvas.Rendering.TextRenderItem>().ToList();
        foreach (var pin in symbol.Pins) // D-94: never over the connection point
        {
            Assert.DoesNotContain(texts, t => t.Owner == ComponentItems.Pin(pin.Id) && t.Bounds.Contains(pin.Position));
        }

        Assert.Equal(["86", "85", "U", "?"], texts.Where(t => t.Owner.Sub!.StartsWith("pin:", StringComparison.Ordinal)).Select(t => t.Text));
        var named = ComponentScene.Build(function, part, showSymbolPins: true).Items.OfType<Dcad.Canvas.Rendering.TextRenderItem>()
            .Select(t => t.Text).ToList();
        Assert.Contains("L", named);
        Assert.Contains("D", named);
        Assert.Equal(1, named.Count(t => t == "U")); // the same name is not written twice
    }

    [Fact]
    public async Task K02_AValve_WithASymbolDrawnHere_PinsAndTag_SavedTogether()
    {
        var (library, host) = Setup();
        var editor = NewComponent(host, "blank", "ACME", "SV-12");
        editor.Run("drawnew");

        editor.SetTool(DrawTools.Rectangle);
        Click(editor, -5, -2.5);
        Click(editor, 5, 2.5);
        editor.KeyPressed("N", None);
        Click(editor, -10, 0);
        Click(editor, 10, 0);
        editor.KeyPressed("K", None);
        Click(editor, -5, 5);

        var symbol = editor.CurrentFunction!.Symbol!;
        Assert.Contains(symbol.Graphics, g => g is RectanglePrimitive);
        Assert.Equal(["1", "2"], symbol.Pins.Select(p => p.Id));
        Assert.Equal(SymbolAnchorNames.Tag, Assert.Single(symbol.Anchors).Name);
        Assert.DoesNotContain(editor.Session.Checks, c => c.Severity == PartCheckSeverity.Error);

        Assert.True(await editor.SaveAsync());
        Assert.Equal([("user.local", SymbolRef.Parse("user.sym/sv-12"))], library.SavedSymbols);
        Assert.Equal(["1", "2"], Assert.Single(library.SavedParts).Part.ConnectionPoints.Single().Pins.Select(p => p.Id));
    }

    [Fact]
    public async Task K03_ABundledLampSymbol_EditedAsACopyForThisPartOnly()
    {
        var (library, host) = Setup();
        var editor = NewComponent(host, "lamp", "Osram", "H4");
        Assert.Equal(DrawingSource.ReadOnly, editor.CurrentFunction!.Source);

        Assert.True(editor.HasDrawingChip); // D-96: no bar to press; the first stroke copies it
        editor.SetTool(DrawTools.Line);
        Click(editor, -2.5, -2.5);
        Click(editor, 2.5, 2.5);
        editor.Cancel();
        Assert.True(editor.CurrentFunction!.CanDraw);

        Assert.True(await editor.SaveAsync());
        Assert.Equal([("user.local", SymbolRef.Parse("user.sym/h4"))], library.SavedSymbols);
        Assert.Equal(2, library.Catalog.Symbols.Single(s => s.Id == Lamp.Id).Pins.Count); // the bundled one untouched
        Assert.Equal(SymbolRef.Parse("user.sym/h4"), Assert.Single(library.SavedParts).Part.Functions.Single().Symbol);
    }

    [Fact]
    public void K04_A48PinEcu_PastedFromADatasheet_DrawnAsABox()
    {
        var (_, host) = Setup();
        var editor = NewComponent(host, "module", "Bosch", "ME7-48");
        var rows = string.Join("\n", Enumerable.Range(1, 48).Select(i => $"{i}\tPIN{i}\t{(i == 1 ? "Power" : i == 2 ? "Ground" : "Signal")}"));

        editor.PastePins(rows);
        Assert.Equal(LibraryStrings.Format(LibraryStrings.StepPastePins, 48), editor.UndoDescription);
        editor.GenerateBox();

        Assert.Equal(48, editor.CurrentFunction!.Symbol!.Pins.Count);
        Assert.Equal(48, editor.CurrentFunction.Map.Points.Count);
        Assert.DoesNotContain(editor.Session.Checks, c => c.Severity == PartCheckSeverity.Error);
    }

    [Fact]
    public async Task K05_ATwelveWayConnector_InSnakeOrder_SavedToTheProjectInOneStep()
    {
        var (library, host) = Setup();
        var store = new DocumentStore(ProjectDocument.Create("p", DateTimeOffset.UnixEpoch), new CommandContext(library.Catalog));
        host.Store = store;
        var dialog = new NewPartViewModel(host) { Maker = "TE", PartNumber = "1-1418390" };
        dialog.Starts.Single(s => s.Start.Id == "connector").IsSelected = true;
        dialog.Options.Single(o => o.Option.Key == "order").Value = nameof(ConnectorOrder.Snake);
        dialog.SelectedTarget = dialog.Targets.Single(t => t.Value == LibraryIndex.ProjectId);
        dialog.CreateCommand.Execute(null);
        var editor = new PartEditorViewModel(host, new PartEditSession(dialog.Draft!, PartEditorOpening.TargetOf(host, LibraryIndex.ProjectId), isNew: true));

        Assert.Equal(Enumerable.Range(1, 12).Select(i => i.ToString(System.Globalization.CultureInfo.InvariantCulture)), editor.Pins.Select(p => p.Pin));
        Assert.True(await editor.SaveAsync());

        Assert.True(store.Current.LocalParts.ContainsKey(PartId.Parse("te/1-1418390")));
        store.Undo(1);
        Assert.Empty(store.Current.LocalParts);
    }

    [Fact]
    public void K08_ABundledPart_OpensReadOnly_NothingChanges()
    {
        var (_, host) = Setup();
        var bundled = Samples.Part("generic/lamp-h7", "lamp-h7", "Generic", ProductGroupId.Lamp, source: "dcad.base");
        var editor = new PartEditorViewModel(host, new PartEditSession(bundled, PartEditorOpening.TargetOf(host, "dcad.base")));

        Assert.True(editor.IsReadOnly);
        editor.PastePins("9\tExtra");
        editor.Run("drawnew");
        editor.KeyPressed("N", None);

        Assert.Equal(bundled, editor.Session.Draft);
        Assert.False(editor.Session.CanUndo);
    }
}
