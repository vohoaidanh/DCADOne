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
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Pages;

namespace Dcad.App.Tests;

/// <summary>SE-13 align, SE-14 select similar, SE-16 lock, SE-19 the menu entries that go with them.</summary>
public sealed class AlignLockSelectTests
{
    private static readonly SheetId Page = SheetId.New();

    private sealed record Project(MainWindowViewModel Shell, DocumentStore Store, SheetEditorViewModel Editor, SymbolInstanceId[] Lamps, SymbolInstanceId SecondOfFirst, SymbolInstanceId Relay);

    /// <summary>Three lamps E1 (50, 100), E2 (150, 120), E3 (250, 80), a second symbol of E1 at (50, 40), and a relay K1 at (150, 40).</summary>
    private static Project NewProject()
    {
        var shell = new MainWindowViewModel(new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")));
        var store = new DocumentStore(ProjectDocument.Create("Align", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        var devices = Enumerable.Range(0, 3).Select(_ => DeviceId.New()).ToArray();
        var lamps = Enumerable.Range(0, 3).Select(_ => SymbolInstanceId.New()).ToArray();
        var (relay, relaySymbol, second) = (DeviceId.New(), SymbolInstanceId.New(), SymbolInstanceId.New());
        var at = new[] { new Point2(50, 100), new Point2(150, 120), new Point2(250, 80) };
        var commands = new List<IDocumentCommand> { new AddSheet(new Sheet { Id = Page, Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId }) };
        commands.AddRange(devices.Select((d, i) => new AddDevice(new Device { Id = d, Tag = $"E{i + 1}", Parts = DeviceParts.Only(TestParts.Lamp.Id) })));
        commands.Add(new AddDevice(new Device { Id = relay, Tag = "K1", Parts = DeviceParts.Only(TestParts.Relay.Id) }));
        commands.AddRange(lamps.Select((s, i) => new PlaceSymbol(Page, new SymbolInstance { Id = s, DeviceId = devices[i], Position = at[i] })));
        commands.Add(new PlaceSymbol(Page, new SymbolInstance { Id = second, DeviceId = devices[0], Position = new Point2(50, 40) }));
        commands.Add(new PlaceSymbol(Page, new SymbolInstance { Id = relaySymbol, DeviceId = relay, Position = new Point2(150, 40) }));
        Assert.True(store.Execute(new Transaction("Set up", commands)).Succeeded);
        shell.Session.Store = store;
        return new Project(shell, store, SchematicPages.For(shell.Host).Open(Page)!, lamps, second, relaySymbol);
    }

    private static void Select(Project p, params SymbolInstanceId[] symbols) => p.Editor.State.ReplaceSelection(symbols.Select(s => EntityRef.Of(s)));

    private static Point2 At(Project p, SymbolInstanceId symbol) => p.Store.Current.Sheets[Page].Symbols[symbol].Position;

    [AvaloniaFact]
    public void Align_AsksForOneKey_AndLinesTheSelectionUpInOneStep()
    {
        var p = NewProject();
        Select(p, p.Lamps);
        var steps = p.Store.UndoSteps.Count;

        p.Shell.CommandLine.Invoke("ALIGN");
        Assert.Equal("ALIGN", p.Shell.CommandLine.ActiveCommandName);
        Assert.Equal("LCRTMBHV", p.Shell.CommandLine.ActiveChoiceKeys);
        Assert.True(p.Shell.CommandLine.AnswerChoice('t')); // top

        Assert.All(p.Lamps, lamp => Assert.Equal(120, At(p, lamp).Y));
        Assert.Equal(steps + 1, p.Store.UndoSteps.Count);
        Assert.Null(p.Shell.CommandLine.ActiveCommandName);
    }

    [AvaloniaFact]
    public void Align_WithOneSymbolSelected_ChangesNothing()
    {
        var p = NewProject();
        Select(p, p.Lamps[0]);
        var before = p.Store.Current;

        p.Shell.CommandLine.Invoke("ALIGN");
        p.Shell.CommandLine.AnswerChoice('l');

        Assert.Same(before, p.Store.Current);
    }

    [AvaloniaFact]
    public void SelectDevice_TakesEverySymbolOfTheDevice_AndSelectSame_EverySymbolOfThePart()
    {
        var p = NewProject();
        Select(p, p.Lamps[0]);

        p.Shell.CommandLine.Invoke("SELECTDEVICE");
        Assert.Equal(2, p.Editor.SelectedSymbols.Count);
        Assert.Contains(p.SecondOfFirst, p.Editor.SelectedSymbols);

        Select(p, p.Lamps[0]);
        p.Shell.CommandLine.Invoke("SELECTSAME");
        Assert.Equal(4, p.Editor.SelectedSymbols.Count); // the three lamps and the second symbol of the first
        Assert.DoesNotContain(p.Relay, p.Editor.SelectedSymbols);
    }

    [AvaloniaFact]
    public void ALockedSymbol_DoesNotNudge_Turn_OrAlign_AndAWindowDoesNotTakeIt()
    {
        var p = NewProject();
        Select(p, p.Lamps[0]);
        p.Shell.CommandLine.Invoke("LOCK");
        Assert.True(p.Editor.SelectionIsLocked);
        var locked = At(p, p.Lamps[0]);

        Assert.False(p.Editor.Nudge(1, 0, ToolModifiers.None)); // nothing movable is selected
        Assert.False(p.Editor.RotateSelection());
        Select(p, p.Lamps[0], p.Lamps[1]);
        p.Shell.CommandLine.Invoke("ALIGN");
        p.Shell.CommandLine.AnswerChoice('b');
        Assert.Equal(locked, At(p, p.Lamps[0]));
        Assert.Equal(100, At(p, p.Lamps[1]).Y); // went to the bottom edge, the locked one's

        // A window left to right over the first column: the locked lamp is not taken, the second symbol of its device is.
        p.Editor.State.ClearSelection();
        p.Editor.PointerDown(new Point2(20, 150));
        p.Editor.PointerMove(new Point2(100, 20));
        p.Editor.PointerUp(new Point2(100, 20));
        Assert.DoesNotContain(p.Lamps[0], p.Editor.SelectedSymbols);
        Assert.Contains(p.SecondOfFirst, p.Editor.SelectedSymbols);

        // A click takes it.
        p.Editor.State.ClearSelection();
        p.Editor.PointerDown(locked);
        p.Editor.PointerUp(locked);
        Assert.Contains(p.Lamps[0], p.Editor.SelectedSymbols);

        p.Shell.CommandLine.Invoke("UNLOCK");
        Assert.True(p.Editor.RotateSelection());
    }

    [AvaloniaFact]
    public void TheContextMenu_OffersCopyLockAlignAndSelectSimilar_ForSymbols_AndPasteOnPaper_OnlyWithAClipboard()
    {
        var p = NewProject();
        var host = p.Shell.Host;
        p.Editor.State.ClearSelection();
        Assert.DoesNotContain(PageContextMenu.Entries(host, p.Editor), e => e.CommandLine == "PASTE");
        Assert.Contains(PageContextMenu.Entries(host, p.Editor), e => e.CommandLine == "PAGEPROPERTIES"); // CR-36 a
        Assert.Contains(PageContextMenu.Entries(host, p.Editor), e => e.CommandLine == "PLOTFRAME");

        Select(p, p.Lamps[0]);
        p.Shell.CommandLine.Invoke("COPY");
        p.Editor.State.ClearSelection();
        Assert.Contains(PageContextMenu.Entries(host, p.Editor), e => e.CommandLine == "PASTE" && e.Keys == "Ctrl+V");

        Select(p, p.Lamps[0]);
        var one = PageContextMenu.Entries(host, p.Editor).Select(e => e.CommandLine).ToList();
        Assert.Contains("COPY", one);
        Assert.Contains("CUT", one);
        Assert.Contains("LOCK", one);
        Assert.Contains("SELECTDEVICE", one);
        Assert.Contains("SELECTSAME", one);
        Assert.Contains("DELETEDEVICE", one);
        Assert.DoesNotContain("ALIGN", one); // one symbol has nothing to line up with

        Select(p, p.Lamps);
        Assert.Contains(PageContextMenu.Entries(host, p.Editor), e => e.CommandLine == "ALIGN");
        p.Shell.CommandLine.Invoke("LOCK");
        Assert.Contains(PageContextMenu.Entries(host, p.Editor), e => e.CommandLine == "UNLOCK");
    }
}
