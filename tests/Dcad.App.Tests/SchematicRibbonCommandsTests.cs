// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Immutable;
using Avalonia.Headless.XUnit;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Ribbon;
using Dcad.Sdk.Ui;

namespace Dcad.App.Tests;

/// <summary>U2.5 slice f1: the ribbon items of step U2.5 that ran no command yet - Ground point (GROUND / GND), Pick
/// target pin (PICKPIN), Rename tag (RENAMETAG), Pins shown (PINS) - run the existing M5 behaviour.</summary>
public sealed class SchematicRibbonCommandsTests
{
    private sealed record Setup(MainWindowViewModel Shell, DocumentStore Store, SheetId Sheet, DeviceId E1, SymbolInstanceId E1Symbol);

    /// <summary>Lamp E1 drawn on the one open page.</summary>
    private static Setup NewSetup(bool withGround = true)
    {
        var (e1, sheet, symbol) = (DeviceId.New(), SheetId.New(), SymbolInstanceId.New());
        var store = new DocumentStore(ProjectDocument.Create("Test", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        var commands = new List<IDocumentCommand>
        {
            new AddDevice(new Device { Id = e1, Tag = "E1", PartId = TestParts.Lamp.Id }),
            new AddSheet(new Sheet { Id = sheet, Number = 1, TemplateId = SheetTemplateDefaults.A3LandscapeId }),
            new PlaceSymbol(sheet, new SymbolInstance { Id = symbol, DeviceId = e1, Position = new Point2(100, 150) }),
        };
        if (withGround)
        {
            commands.Add(new AddDevice(new Device { Id = DeviceId.New(), Tag = "GP2", PartId = BuiltInParts.GroundPoint, DynamicPinCount = 1 }));
            commands.Add(new AddDevice(new Device { Id = DeviceId.New(), Tag = "GP1", PartId = BuiltInParts.GroundPoint, DynamicPinCount = 1 }));
        }

        foreach (var command in commands)
        {
            Assert.True(store.Execute(command).Succeeded, command.Description);
        }

        var shell = new MainWindowViewModel(new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")));
        shell.Session.Store = store;
        return new Setup(shell, store, sheet, e1, symbol);
    }

    private static void Type(MainWindowViewModel shell, string line)
    {
        shell.CommandLine.InputText = line;
        shell.CommandLine.SubmitCommand.Execute(null);
    }

    [AvaloniaFact]
    public void TheRibbonItemsOfU25_AllRunACommand_ExceptTheWireDefaultCombos()
    {
        var s = NewSetup();
        var ids = new SchematicRibbon().Tabs.SelectMany(t => t.Groups).SelectMany(g => g.Items)
            .Where(i => i.AvailableIn == "U2.5").Select(i => i.Id).Distinct().ToList();
        Assert.NotEmpty(ids);

        var unbound = ids.Where(id => s.Shell.Ribbon.FindItem(id) is not { IsAvailable: true }).ToList();

        Assert.Equal(["SR-WIRE-04", "SR-WIRE-05", "SR-WIRE-06"], unbound); // the combos come with slice f2
    }

    [AvaloniaFact]
    public void Gnd_OffersTheFirstGroundPoint_AndPlacesItWhereClicked()
    {
        var s = NewSetup();

        s.Shell.CommandLine.Invoke("GND");
        Assert.Equal("Ground point <GP1>:", s.Shell.CommandLine.ActivePrompt);
        Type(s.Shell, string.Empty); // the default
        s.Shell.ActiveSheet!.PointerDown(new Point2(60, 60));

        var placed = Assert.Single(s.Store.Current.Sheets[s.Sheet].Symbols.Values, x => x.DeviceId != s.E1);
        Assert.Equal("GP1", s.Store.Current.Devices[placed.DeviceId].Tag);
    }

    [AvaloniaFact]
    public void Gnd_TakesATypedTag_AndSaysWhenThereIsNoGroundPoint()
    {
        var s = NewSetup();
        s.Shell.CommandLine.Invoke("GROUND");
        Type(s.Shell, "gp2");
        s.Shell.ActiveSheet!.PointerDown(new Point2(60, 60));
        Assert.Contains(s.Store.Current.Sheets[s.Sheet].Symbols.Values, x => s.Store.Current.Devices[x.DeviceId].Tag == "GP2");

        var none = NewSetup(withGround: false);
        none.Shell.CommandLine.Invoke("GND");
        Assert.Null(none.Shell.CommandLine.ActivePrompt);
        Assert.Contains(none.Shell.CommandLine.History, l => l.StartsWith("GROUND: the project has no ground point", StringComparison.Ordinal));
    }

    [AvaloniaFact]
    public void RenameTag_RenamesTheOneSelectedDevice_AsOneUndoStep()
    {
        var s = NewSetup();
        s.Shell.Host.Selection.SelectEntities(new SelectionTarget { Devices = ImmutableHashSet.Create(s.E1) });

        s.Shell.CommandLine.Invoke("RENAMETAG");
        Assert.Equal("New tag for E1:", s.Shell.CommandLine.ActivePrompt);
        Type(s.Shell, "E9");

        Assert.Equal("E9", s.Store.Current.Devices[s.E1].Tag);
        s.Store.Undo();
        Assert.Equal("E1", s.Store.Current.Devices[s.E1].Tag);
    }

    [AvaloniaFact]
    public void RenameTag_WithoutOneSelectedDevice_OrToATakenTag_ChangesNothing()
    {
        var s = NewSetup();
        s.Shell.CommandLine.Invoke("RENAMETAG");
        Assert.Contains("RENAMETAG: select one device first.", s.Shell.CommandLine.History);

        s.Shell.Host.Selection.SelectEntities(new SelectionTarget { Devices = ImmutableHashSet.Create(s.E1) });
        s.Shell.CommandLine.Invoke("RENAMETAG");
        Type(s.Shell, "GP1");

        Assert.Equal("E1", s.Store.Current.Devices[s.E1].Tag);
        Assert.Contains(s.Shell.CommandLine.History, l => l.StartsWith("RENAMETAG: ", StringComparison.Ordinal) && !l.Contains("select", StringComparison.Ordinal));
    }

    [AvaloniaFact]
    public void Pins_SetsThePinsTheSelectedSymbolDraws_AndStarShowsAllAgain()
    {
        var s = NewSetup();
        s.Shell.Host.Selection.SelectEntities(new SelectionTarget { Symbols = ImmutableHashSet.Create(s.E1Symbol) });

        s.Shell.CommandLine.Invoke("PINS");
        Assert.Equal("Pins shown (PORT.PIN, ... or * for all) <*>:", s.Shell.CommandLine.ActivePrompt);
        Type(s.Shell, "X1.1");
        Assert.Equal([new LocalPinRef("X1", "1")], s.Store.Current.Sheets[s.Sheet].Symbols[s.E1Symbol].PinSubset);

        s.Shell.CommandLine.Invoke("PINS");
        Assert.Equal("Pins shown (PORT.PIN, ... or * for all) <X1.1>:", s.Shell.CommandLine.ActivePrompt);
        Type(s.Shell, "*");
        Assert.Empty(s.Store.Current.Sheets[s.Sheet].Symbols[s.E1Symbol].PinSubset);
    }

    [AvaloniaFact]
    public void Pins_WithAPinTheSymbolDoesNotHave_OrABadEntry_ChangesNothing()
    {
        var s = NewSetup();
        s.Shell.Host.Selection.SelectEntities(new SelectionTarget { Symbols = ImmutableHashSet.Create(s.E1Symbol) });

        s.Shell.CommandLine.Invoke("PINS");
        Type(s.Shell, "X1");
        s.Shell.CommandLine.Invoke("PINS");
        Type(s.Shell, "X9.9");

        Assert.Empty(s.Store.Current.Sheets[s.Sheet].Symbols[s.E1Symbol].PinSubset);
        Assert.Contains("PINS: expected PORT.PIN, got 'X1'.", s.Shell.CommandLine.History);
    }

    [AvaloniaFact]
    public void PickPin_WithoutAWireBeingDrawn_SaysSo()
    {
        var s = NewSetup();

        s.Shell.CommandLine.Invoke("PICKPIN");

        Assert.Contains("PICKPIN: start a wire on a pin first.", s.Shell.CommandLine.History);
    }
}
