// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Headless.XUnit;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Canvas.Tools;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Model;
using Dcad.Modules.Schematic;
using Dcad.Modules.Schematic.Pages;

namespace Dcad.App.Tests;

/// <summary>S7 DP-01 Quick insert, DP-02 Repeat, DP-03 Edit in place.</summary>
public sealed class FasterDrawingTests
{
    private static readonly SheetId Page = SheetId.New();

    private sealed record Project(MainWindowViewModel Shell, DocumentStore Store, SheetEditorViewModel Editor, SymbolInstanceId S1, WireId Wire);

    /// <summary>E1 placed and wired (wire 5) to E2; F3 and F4 exist but are not placed.</summary>
    private static Project NewProject()
    {
        var shell = new MainWindowViewModel(new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")));
        var store = new DocumentStore(ProjectDocument.Create("S7e", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        var (e1, e2) = (DeviceId.New(), DeviceId.New());
        var (s1, s2) = (SymbolInstanceId.New(), SymbolInstanceId.New());
        var wire = WireId.New();
        Assert.True(store.Execute(new Transaction("Set up",
        [
            new AddSheet(new Sheet { Id = Page, Number = 1, TemplateId = SheetTemplateDefaults.A3LandscapeId }),
            new AddDevice(new Device { Id = e1, Tag = "E1", PartId = TestParts.Lamp.Id }),
            new AddDevice(new Device { Id = e2, Tag = "E2", PartId = TestParts.Lamp.Id }),
            new AddDevice(new Device { Id = DeviceId.New(), Tag = "F3", PartId = TestParts.Fuse.Id }),
            new AddDevice(new Device { Id = DeviceId.New(), Tag = "F4", PartId = TestParts.Fuse.Id }),
            new PlaceSymbol(Page, new SymbolInstance { Id = s1, DeviceId = e1, Position = new Point2(50, 100) }),
            new PlaceSymbol(Page, new SymbolInstance { Id = s2, DeviceId = e2, Position = new Point2(150, 100) }),
            new AddWire(new Wire { Id = wire, Number = "5", A = new PinRef(e1, "X1", "2"), B = new PinRef(e2, "X1", "1"), CsaMm2 = 1.5, Color = "RD" }),
            new AddWireGraphic(Page, new WireGraphic { Id = WireGraphicId.New(), WireId = wire, Start = new PinGraphicAnchor(s1, new("X1", "2")), End = new PinGraphicAnchor(s2, new("X1", "1")) }),
        ])).Succeeded);
        shell.Session.Store = store;
        var editor = SchematicPages.For(shell.Host).Open(Page)!;
        return new Project(shell, store, editor, s1, wire);
    }

    [AvaloniaFact]
    public void QuickInsert_ListsDevicesNotPlacedFirst_ThenSymbolsAndParts_AndTakesOne()
    {
        var p = NewProject();
        p.Shell.CommandLine.Invoke("INSERT");
        var box = p.Editor.QuickInsert!;
        Assert.Empty(box.Rows); // nothing placed through it yet: no recent rows

        box.Text = "f";
        Assert.Equal(["F3", "F4"], box.Rows.TakeWhile(r => r.Kind == QuickInsertKind.Device).Select(r => r.Name));
        Assert.DoesNotContain(box.Rows, r => r.Kind == QuickInsertKind.Device && r.Name.StartsWith('E')); // placed

        box.Text = "lamp";
        Assert.Contains(box.Rows, r => r.Kind == QuickInsertKind.Part);
        Assert.True(box.Rows.Count <= QuickInsertViewModel.MaxRows);

        box.Text = "F4";
        box.Complete();
        Assert.Equal("F4", box.Text);
        Assert.True(box.Take());
        Assert.Null(p.Editor.QuickInsert);
        Assert.IsType<PlaceSymbolTool>(p.Editor.ActiveTool);
        Assert.Equal("PLACEDEVICE F4", p.Shell.CommandLine.LastCommand); // DP-02: Enter takes it again

        p.Shell.CommandLine.Invoke("INSERT");
        Assert.Equal("F4", p.Editor.QuickInsert!.Rows.Single().Name); // the recent placements
    }

    [AvaloniaFact]
    public void QuickInsert_Esc_LeavesTheRunningToolAsItWas()
    {
        var p = NewProject();
        p.Shell.CommandLine.Invoke("WIRE");
        var tool = p.Editor.ActiveTool;
        p.Shell.CommandLine.Invoke("INSERT");

        p.Editor.QuickInsert!.Close();

        Assert.Null(p.Editor.QuickInsert);
        Assert.Same(tool, p.Editor.ActiveTool);
    }

    [AvaloniaFact]
    public void Repeat_AfterAPartChosenOnce_TakesTheSamePartAgain()
    {
        var p = NewProject();
        SchematicPages.For(p.Shell.Host).PlacePart(TestParts.Lamp.Id);

        Assert.Equal($"PLACEPART {TestParts.Lamp.Id}", p.Shell.CommandLine.LastCommand);
    }

    [AvaloniaFact]
    public void EditInPlace_ASymbol_TagAndDescription_OneStep()
    {
        var p = NewProject();
        p.Editor.State.ReplaceSelection([EntityRef.Of(p.S1)]);
        var steps = p.Store.UndoSteps.Count;

        p.Shell.CommandLine.Invoke("EDITTEXT"); // F2
        var box = p.Editor.InPlaceEdit!;
        box.Fields[0].Text = "H1";
        box.Fields[1].Text = "Left headlamp";
        Assert.True(box.Apply());

        var device = p.Store.Current.Devices.Values.Single(d => d.Tag == "H1");
        Assert.Equal("Left headlamp", device.Description);
        Assert.Equal(steps + 1, p.Store.UndoSteps.Count);
        Assert.Null(p.Editor.InPlaceEdit);
    }

    [AvaloniaFact]
    public void EditInPlace_AWireNumber_ARefusedValueKeepsTheBoxOpen()
    {
        var p = NewProject();
        p.Editor.State.ReplaceSelection([EntityRef.Of(p.Wire)]);
        p.Shell.CommandLine.Invoke("EDITTEXT");
        var box = p.Editor.InPlaceEdit!;

        box.Fields[0].Text = string.Empty;
        Assert.False(box.Apply());
        Assert.Equal(SchematicStrings.InPlaceEmpty, box.Error);
        Assert.Same(box, p.Editor.InPlaceEdit);

        box.Fields[0].Text = "12";
        Assert.True(box.Apply());
        Assert.Equal("12", p.Store.Current.Wires[p.Wire].Number);
    }
}
