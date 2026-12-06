// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Headless.XUnit;
using Dcad.App.Localization;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic;
using Dcad.Modules.Schematic.Pages;

namespace Dcad.App.Tests;

/// <summary>CR-32: a wire's signal name is drawn as its labels and kept with them; page shapes are picked by their edge,
/// resized by their grips and deleted.</summary>
public sealed class SignalNameAndShapeTests
{
    private static readonly SheetId Page = SheetId.New();
    private static readonly SheetId Other = SheetId.New();

    private sealed record Project(MainWindowViewModel Shell, DocumentStore Store, SheetEditorViewModel Editor, WireId Wire);

    /// <summary>E1 and E2 on page 1 joined by wire 5, drawn on page 1 and again (E2 drawn there too) on page 2.</summary>
    private static Project NewProject()
    {
        var shell = new MainWindowViewModel(new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")));
        var store = new DocumentStore(ProjectDocument.Create("Signals", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        var (e1, e2) = (DeviceId.New(), DeviceId.New());
        var (s1, s2, s3, s4) = (SymbolInstanceId.New(), SymbolInstanceId.New(), SymbolInstanceId.New(), SymbolInstanceId.New());
        var wire = WireId.New();
        Assert.True(store.Execute(new Transaction("Set up",
        [
            new AddSheet(new Sheet { Id = Page, Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId }),
            new AddSheet(new Sheet { Id = Other, Number = 2, PlotFrameId = PlotFrameDefaults.A3LandscapeId }),
            new AddDevice(new Device { Id = e1, Tag = "E1", Parts = DeviceParts.Only(TestParts.Lamp.Id) }),
            new AddDevice(new Device { Id = e2, Tag = "E2", Parts = DeviceParts.Only(TestParts.Lamp.Id) }),
            new PlaceSymbol(Page, new SymbolInstance { Id = s1, DeviceId = e1, Position = new Point2(50, 100) }),
            new PlaceSymbol(Page, new SymbolInstance { Id = s2, DeviceId = e2, Position = new Point2(150, 100) }),
            new PlaceSymbol(Other, new SymbolInstance { Id = s3, DeviceId = e1, Position = new Point2(50, 100) }),
            new PlaceSymbol(Other, new SymbolInstance { Id = s4, DeviceId = e2, Position = new Point2(150, 100) }),
            new AddWire(new Wire { Id = wire, Number = "5", A = new PinRef(e1, "X1", "2"), B = new PinRef(e2, "X1", "1"), CsaMm2 = 1.5, Color = "RD" }),
            new AddWireGraphic(Page, new WireGraphic { Id = WireGraphicId.New(), WireId = wire, Start = new PinGraphicAnchor(s1, new("X1", "2")), End = new PinGraphicAnchor(s2, new("X1", "1")) }),
            new AddWireGraphic(Other, new WireGraphic { Id = WireGraphicId.New(), WireId = wire, Start = new PinGraphicAnchor(s3, new("X1", "2")), End = new PinGraphicAnchor(s4, new("X1", "1")) }),
        ])).Succeeded);
        shell.Session.Store = store;
        return new Project(shell, store, SchematicPages.For(shell.Host).Open(Page)!, wire);
    }

    private static List<(SheetId Sheet, SignalLabel Label)> Labels(Project p) =>
        [.. p.Store.Current.Sheets.Values.SelectMany(s => s.Labels.Values.Select(l => (s.Id, l)))];

    private static PropertyFieldViewModel SignalField(Project p) =>
        p.Shell.Properties.Sections.Single(s => s.Title.StartsWith(SchematicStrings.PropertiesWire, StringComparison.Ordinal))
            .Fields.Single(f => f.Label == SchematicStrings.PropertiesWireSignal);

    private static Point2 OnTheWire(Project p)
    {
        var points = p.Editor.Scene.ItemsOf(EntityRef.Of(p.Wire)).OfType<WireRenderItem>().Single().Points;
        return new Point2((points[0].X + points[1].X) / 2, (points[0].Y + points[1].Y) / 2);
    }

    [AvaloniaFact]
    public void ANameGivenInProperties_IsDrawnOnEveryPageOfTheWire_AndNoneTakesItAway_EachOneStep()
    {
        var p = NewProject();
        p.Editor.Select(EntityRef.Of(p.Wire));
        var field = SignalField(p);
        Assert.Equal(Strings.PropertiesNone, field.SuggestionList[0]);
        var steps = p.Store.UndoSteps.Count;

        field.Value = "+12V_BAT";

        Assert.Equal("+12V_BAT", p.Store.Current.Wires[p.Wire].SignalName);
        var labels = Labels(p);
        Assert.Equal(2, labels.Count);
        Assert.Contains(labels, l => l.Sheet == Page);
        Assert.Contains(labels, l => l.Sheet == Other);
        Assert.All(labels, l => Assert.Equal(("+12V_BAT", p.Wire), (l.Label.SignalName, l.Label.AttachedWireId!.Value)));
        Assert.Equal(steps + 1, p.Store.UndoSteps.Count);

        SignalField(p).Value = Strings.PropertiesNone;

        Assert.Null(p.Store.Current.Wires[p.Wire].SignalName);
        Assert.Empty(Labels(p));
        Assert.Equal(steps + 2, p.Store.UndoSteps.Count);
    }

    [AvaloniaFact]
    public void ALabelPlaced_NamesItsWire_AndTheOtherPageShowsItToo_InOneStep()
    {
        var p = NewProject();
        var steps = p.Store.UndoSteps.Count;

        p.Editor.UseLabel("IGN_ON");
        p.Editor.PointerDown(OnTheWire(p));

        Assert.Equal("IGN_ON", p.Store.Current.Wires[p.Wire].SignalName);
        Assert.Equal(2, Labels(p).Count);
        Assert.Equal(steps + 1, p.Store.UndoSteps.Count);

        p.Store.Undo();
        Assert.Null(p.Store.Current.Wires[p.Wire].SignalName);
        Assert.Empty(Labels(p));
    }

    [AvaloniaFact]
    public void ALabelRenamed_RenamesTheWireAndItsOtherLabels()
    {
        var p = NewProject();
        p.Editor.UseLabel("IGN");
        p.Editor.PointerDown(OnTheWire(p));
        var label = Labels(p).Single(l => l.Sheet == Page).Label;

        Assert.True(p.Editor.RenameLabel(label, "IGN_ON"));

        Assert.Equal("IGN_ON", p.Store.Current.Wires[p.Wire].SignalName);
        Assert.All(Labels(p), l => Assert.Equal("IGN_ON", l.Label.SignalName));
    }

    [AvaloniaFact]
    public void TheLastLabelOfAWireDeleted_TakesItsNameAway_AnotherLeftKeepsIt()
    {
        var p = NewProject();
        p.Editor.UseLabel("IGN");
        p.Editor.PointerDown(OnTheWire(p));
        var (onPage, onOther) = (Labels(p).Single(l => l.Sheet == Page).Label, Labels(p).Single(l => l.Sheet == Other).Label);

        p.Editor.Select(EntityRef.Of(onPage.Id));
        Assert.True(p.Editor.DeleteSelection(withDevices: false));
        Assert.Equal("IGN", p.Store.Current.Wires[p.Wire].SignalName); // still drawn on page 2

        var other = SchematicPages.For(p.Shell.Host).Open(Other)!;
        other.Select(EntityRef.Of(onOther.Id));
        Assert.True(other.DeleteSelection(withDevices: false));
        Assert.Null(p.Store.Current.Wires[p.Wire].SignalName);
    }

    [AvaloniaFact]
    public void SignalNames_ShowAndHideForTheWholeProject_TheNameStays()
    {
        var p = NewProject();
        p.Editor.UseLabel("IGN");
        p.Editor.PointerDown(OnTheWire(p));
        Assert.Single(p.Editor.Scene.Items.OfType<LabelRenderItem>());

        p.Shell.CommandLine.Invoke("SIGNALNAMES");

        Assert.False(p.Store.Current.Settings.Drawing.ShowSignalNames);
        Assert.Empty(p.Editor.Scene.Items.OfType<LabelRenderItem>());
        Assert.Equal("IGN", p.Store.Current.Wires[p.Wire].SignalName);
    }

    [AvaloniaFact]
    public void LabelWithWiresSelected_NamesThemAtOnce()
    {
        var p = NewProject();
        p.Editor.Select(EntityRef.Of(p.Wire));

        p.Shell.CommandLine.Invoke("LABEL CAN_H");

        Assert.Equal("CAN_H", p.Store.Current.Wires[p.Wire].SignalName);
        Assert.Equal(2, Labels(p).Count);
    }

    [AvaloniaFact]
    public void ARectangle_IsPickedOnItsEdgeOnly_ResizedByACorner_AndDeleted()
    {
        var p = NewProject();
        var id = SheetGraphicId.New();
        Assert.True(p.Store.Execute(new AddSheetGraphic(Page, new SheetGraphic { Id = id, Primitive = new RectanglePrimitive(new Point2(200, 150), new Point2(260, 190)) })).Succeeded);

        p.Editor.PointerDown(new Point2(230, 170)); // inside, on empty paper
        p.Editor.PointerUp(new Point2(230, 170));
        Assert.DoesNotContain(EntityRef.Of(id), p.Editor.State.Selected);
        p.Editor.PointerDown(new Point2(230, 150)); // on its top edge
        p.Editor.PointerUp(new Point2(230, 150));
        Assert.Contains(EntityRef.Of(id), p.Editor.State.Selected);

        p.Editor.PointerDown(new Point2(260, 190)); // the bottom right corner's grip
        p.Editor.PointerMove(new Point2(280, 200));
        p.Editor.PointerUp(new Point2(280, 200));
        var rect = Assert.IsType<RectanglePrimitive>(p.Store.Current.Sheets[Page].Graphics[id].Primitive);
        Assert.Equal((new Point2(200, 150), new Point2(280, 200)), (rect.Corner1, rect.Corner2));

        p.Editor.Select(EntityRef.Of(id));
        Assert.True(p.Editor.DeleteSelection(withDevices: false));
        Assert.Empty(p.Store.Current.Sheets[Page].Graphics);
    }

    [Fact]
    public void AnEllipseCorner_KeepsTheOppositeOne_AndALineEndMovesAlone()
    {
        var ellipse = (EllipsePrimitive)ShapeHandles.Moved(new EllipsePrimitive(new Point2(10, 10), 5, 3), 2, new Point2(25, 17))!;
        Assert.Equal((new Point2(15, 12), 10.0, 5.0), (ellipse.Center, ellipse.RadiusX, ellipse.RadiusY)); // from (5, 7) to (25, 17)

        var line = (LinePrimitive)ShapeHandles.Moved(new LinePrimitive(new Point2(0, 0), new Point2(10, 0)), 1, new Point2(10, 5))!;
        Assert.Equal((new Point2(0, 0), new Point2(10, 5)), (line.From, line.To));
        Assert.Null(ShapeHandles.Moved(new RectanglePrimitive(new Point2(0, 0), new Point2(10, 10)), 2, new Point2(0, 20))); // no width left
    }
}
