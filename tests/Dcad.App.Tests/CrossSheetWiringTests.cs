// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Headless.XUnit;
using Dcad.App.Localization;
using Dcad.App.Services;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic;
using Dcad.Modules.Schematic.Pages;

namespace Dcad.App.Tests;

/// <summary>
/// M5-T11 done-when: "wire between two sheets, cross-refs shown on both" - the pending off-sheet flow and the pin
/// list (docs/07-ui-ux.md section 6), plus multi-instance ground symbols.
/// </summary>
public sealed class CrossSheetWiringTests
{
    /// <summary>The pin list dialog answered by typing <paramref name="label"/> and accepting.</summary>
    /// <param name="whileOpen">What the user does while the dialog is open, before picking.</param>
    private sealed class FakePinPicker(string label, Action? whileOpen = null) : IDialogService
    {
        public PinPickerViewModel? Shown { get; private set; }

        public Task ShowAsync(object dialog)
        {
            var viewModel = Assert.IsType<PinPickerViewModel>(Assert.IsType<PinPickerDialog>(dialog).DataContext);
            Shown = viewModel;
            whileOpen?.Invoke();
            viewModel.Filter = label;
            viewModel.AcceptCommand.Execute(null);
            return Task.CompletedTask;
        }
    }

    private sealed record Setup(MainWindowViewModel Shell, DocumentStore Store, SheetId Sheet1, SheetId Sheet2, DeviceId E1, DeviceId E2);

    /// <summary>E1 on sheet 1, E2 on sheet 2, sheet 1 open.</summary>
    private static Setup NewSetup(IDialogService? pinPicker = null)
    {
        var (e1, e2, sheet1, sheet2) = (DeviceId.New(), DeviceId.New(), SheetId.New(), SheetId.New());
        var store = new DocumentStore(ProjectDocument.Create("Test", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        foreach (var command in new IDocumentCommand[]
        {
            new AddDevice(new Device { Id = e1, Tag = "E1", Parts = DeviceParts.Only(TestParts.Lamp.Id) }),
            new AddDevice(new Device { Id = e2, Tag = "E2", Parts = DeviceParts.Only(TestParts.Lamp.Id) }),
            new AddSheet(new Sheet { Id = sheet1, Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId }),
            new AddSheet(new Sheet { Id = sheet2, Number = 2, PlotFrameId = PlotFrameDefaults.A3LandscapeId }),
            new PlaceSymbol(sheet1, new SymbolInstance { Id = SymbolInstanceId.New(), DeviceId = e1, Position = new Point2(100, 150) }),
            new PlaceSymbol(sheet2, new SymbolInstance { Id = SymbolInstanceId.New(), DeviceId = e2, Position = new Point2(200, 150) }),
        })
        {
            Assert.True(store.Execute(command).Succeeded, command.Description);
        }

        var shell = new MainWindowViewModel(
            new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")),
            dialogs: pinPicker);
        shell.Session.Store = store;
        Assert.Equal(sheet1, shell.ActiveSheet?.SheetId);
        return new Setup(shell, store, sheet1, sheet2, e1, e2);
    }

    private static Point2 PinAt(SheetEditorViewModel editor, DeviceId device, string pin)
    {
        var symbols = editor.Sheet!.Symbols.Values.Where(s => s.DeviceId == device).Select(s => EntityRef.Of(s.Id)).ToHashSet();
        return editor.Scene.Items.OfType<PinMarkerRenderItem>().First(m => symbols.Contains(m.Owner) && m.Pin.Pin == pin).Position;
    }

    private static void Submit(MainWindowViewModel shell, string text)
    {
        shell.CommandLine.InputText = text;
        shell.CommandLine.SubmitCommand.Execute(null);
    }

    private static void StartWireAtE1(Setup s)
    {
        s.Shell.CommandLine.Invoke("W");
        s.Shell.ActiveSheet!.PointerDown(PinAt(s.Shell.ActiveSheet!, s.E1, "1"));
        s.Shell.ActiveSheet!.PointerMove(new Point2(380, 150));
    }

    [AvaloniaFact]
    public void APendingOffSheetWire_CompletesOnTheNextSheet_AndBothSheetsShowTheCrossReference()
    {
        var s = NewSetup();
        StartWireAtE1(s);

        s.Shell.CommandLine.Invoke("O");
        Submit(s.Shell, string.Empty); // Enter = continue on another sheet
        Assert.NotNull(s.Shell.PendingWire);
        Assert.Empty(s.Store.Current.Wires); // nothing committed while pending

        var sheet2 = s.Shell.OpenSheet(s.Sheet2)!;
        Assert.True(sheet2.IsContinuingPendingWire);
        sheet2.PointerDown(PinAt(sheet2, s.E2, "1"));

        var wire = Assert.Single(s.Store.Current.Wires.Values);
        Assert.Equal((new PinRef(s.E1, "X1", "1"), new PinRef(s.E2, "X1", "1")), (wire.A, wire.B));
        Assert.Null(s.Shell.PendingWire);
        Assert.Equal(SchematicStrings.PendingWireCompleted, s.Shell.CommandLine.History[^1]);
        Assert.Equal("WIRE", sheet2.ActiveToolName); // the WIRE tool continues

        // Cross-references on both sheets: sheet 1's arrow points to sheet 2 and vice versa.
        var sheet1 = s.Shell.OpenSheets.Single(e => e.SheetId == s.Sheet1);
        Assert.Contains(sheet1.Scene.Items.OfType<CrossReferenceRenderItem>(), t => t.Text.StartsWith("2.", StringComparison.Ordinal));
        Assert.Contains(sheet2.Scene.Items.OfType<CrossReferenceRenderItem>(), t => t.Text.StartsWith("1.", StringComparison.Ordinal));
        Assert.Single(sheet1.Scene.Items.OfType<OffSheetMarkerRenderItem>());
        Assert.Single(sheet2.Scene.Items.OfType<OffSheetMarkerRenderItem>());

        // The wire and both drawings are one undo step.
        s.Store.Undo();
        Assert.Empty(s.Store.Current.Wires);
        Assert.All(s.Store.Current.Sheets.Values, sheet => Assert.Empty(sheet.WireGraphics));
    }

    [AvaloniaFact]
    public void Escape_OnTheContinuingSheet_CancelsThePendingWire()
    {
        var s = NewSetup();
        StartWireAtE1(s);
        s.Shell.CommandLine.Invoke("O");
        Submit(s.Shell, string.Empty);
        var sheet2 = s.Shell.OpenSheet(s.Sheet2)!;

        sheet2.Cancel();

        Assert.Null(s.Shell.PendingWire);
        Assert.False(sheet2.IsContinuingPendingWire);
        Assert.Equal(SchematicStrings.PendingWireCancelled, s.Shell.CommandLine.History[^1]);
        sheet2.PointerDown(PinAt(sheet2, s.E2, "1"));
        Assert.Empty(s.Store.Current.Wires);
    }

    [AvaloniaFact]
    public void AnUndo_EndsAPendingOffSheetWire_BeforeAnotherSheetContinuesIt()
    {
        var s = NewSetup();
        StartWireAtE1(s);
        s.Shell.CommandLine.Invoke("O");
        Submit(s.Shell, string.Empty);

        s.Store.Undo(); // E2's symbol on sheet 2 goes; the pending wire may hold what an undo removes

        Assert.Null(s.Shell.PendingWire);
        Assert.Equal(SchematicStrings.PendingWireCancelled, s.Shell.CommandLine.History[^1]);
        Assert.False(s.Shell.OpenSheet(s.Sheet2)!.IsContinuingPendingWire);
    }

    [AvaloniaFact]
    public void AnUndo_EndsAPendingOffSheetWire_WhileASheetContinuesIt()
    {
        var s = NewSetup();
        StartWireAtE1(s);
        s.Shell.CommandLine.Invoke("O");
        Submit(s.Shell, string.Empty);
        var sheet2 = s.Shell.OpenSheet(s.Sheet2)!;
        Assert.True(sheet2.IsContinuingPendingWire);

        s.Store.Undo();

        Assert.Null(s.Shell.PendingWire);
        Assert.False(sheet2.IsContinuingPendingWire);
        Assert.Equal("SELECT", sheet2.ActiveToolName);
    }

    [AvaloniaFact]
    public void ARejectedPendingWire_EndsTheWait()
    {
        var s = NewSetup();
        StartWireAtE1(s);
        s.Shell.CommandLine.Invoke("O");
        Submit(s.Shell, string.Empty);
        var e1Symbol = s.Store.Current.Sheets[s.Sheet1].Symbols.Values.Single(x => x.DeviceId == s.E1);
        Assert.True(s.Store.Execute(new RemoveSymbol(s.Sheet1, e1Symbol.Id)).Succeeded); // not an undo: the wire still waits
        var sheet2 = s.Shell.OpenSheet(s.Sheet2)!;
        Assert.True(sheet2.IsContinuingPendingWire);

        sheet2.PointerDown(PinAt(sheet2, s.E2, "1"));

        Assert.Empty(s.Store.Current.Wires);
        Assert.Null(s.Shell.PendingWire);
        Assert.Equal("WIRE", sheet2.ActiveToolName);
        Assert.False(sheet2.IsContinuingPendingWire);
    }

    [AvaloniaFact]
    public void APendingOffSheetWire_DoesNotContinueInTheNextProjectOpened()
    {
        var s = NewSetup();
        StartWireAtE1(s);
        s.Shell.CommandLine.Invoke("O");
        Submit(s.Shell, string.Empty);
        Assert.NotNull(s.Shell.PendingWire);

        // The shell opens the new project's first page before the host announces the new project.
        var other = new DocumentStore(ProjectDocument.Create("Other", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        Assert.True(other.Execute(new AddSheet(new Sheet { Id = SheetId.New(), Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId })).Succeeded);
        s.Shell.Session.Store = other;

        Assert.Null(s.Shell.PendingWire);
        var page = Assert.IsType<SheetEditorViewModel>(s.Shell.ActiveSheet);
        Assert.False(page.IsContinuingPendingWire);
        Assert.Equal("SELECT", page.ActiveToolName);
    }

    [AvaloniaFact]
    public void OffSheet_L_PicksTheOtherPinFromTheList_AndTheArrowTargetsWhereThatPinIsDrawn()
    {
        var picker = new FakePinPicker("E2.X1.1");
        var s = NewSetup(picker);
        StartWireAtE1(s);

        s.Shell.CommandLine.Invoke("O");
        Submit(s.Shell, "L");

        var wire = Assert.Single(s.Store.Current.Wires.Values);
        Assert.Equal(new PinRef(s.E2, "X1", "1"), wire.B);
        Assert.DoesNotContain(picker.Shown!.Pins, p => p.Pin == new PinRef(s.E1, "X1", "1")); // not its own start
        var graphic = Assert.Single(s.Store.Current.Sheets[s.Sheet1].WireGraphics.Values);
        Assert.IsType<OffSheetAnchor>(graphic.End);
        Assert.Contains(s.Shell.ActiveSheet!.Scene.Items.OfType<CrossReferenceRenderItem>(), t => t.Text.StartsWith("2.", StringComparison.Ordinal));
    }

    [AvaloniaFact]
    public void OffSheet_L_CommitsNothing_WhenTheProjectChangedWhileTheListWasOpen()
    {
        Setup? s = null;
        var other = new DocumentStore(ProjectDocument.Create("Other", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        s = NewSetup(new FakePinPicker("E2.X1.1", () => s!.Shell.Session.Store = other));
        StartWireAtE1(s);

        s.Shell.CommandLine.Invoke("O");
        Submit(s.Shell, "L");

        Assert.Empty(s.Store.Current.Wires);
        Assert.Empty(other.Current.Wires);
    }

    [AvaloniaFact]
    public void OffSheet_L_CommitsNothing_WhenThePageClosedWhileTheListWasOpen()
    {
        Setup? s = null;
        s = NewSetup(new FakePinPicker("E2.X1.1", () => s!.Shell.Host.CloseView(PageDocumentKind.KindId, s.Sheet1.ToString())));
        StartWireAtE1(s);

        s.Shell.CommandLine.Invoke("O");
        Submit(s.Shell, "L");

        Assert.Empty(s.Store.Current.Wires);
    }

    [AvaloniaFact]
    public void ADialogThatCannotBeShown_IsReported_AndEndsLikeACancelledOne()
    {
        var s = NewSetup(new FailingDialogs());

        var shown = s.Shell.Host.ShowDialogAsync(new object());

        Assert.True(shown.IsCompletedSuccessfully);
        Assert.Contains(s.Shell.CommandLine.History, h => h.Contains("not a window", StringComparison.Ordinal));
    }

    private sealed class FailingDialogs : IDialogService
    {
        public Task ShowAsync(object dialog) => throw new ArgumentException("not a window", nameof(dialog));
    }

    [AvaloniaFact]
    public void PlacingAGroundPointAgain_AddsANewPlace_WithAPinOfItsOwn()
    {
        var s = NewSetup();
        var gp = DeviceId.New();
        Assert.True(s.Store.Execute(new AddDevice(ConnectionDevices.New(gp, "GP1", FunctionTypes.GroundPoint, 1))).Succeeded);

        void PlaceAt(SheetEditorViewModel editor, Point2 at)
        {
            editor.UsePlaceDevice(gp);
            editor.PointerDown(at);
        }

        var sheet1 = s.Shell.ActiveSheet!;
        PlaceAt(sheet1, new Point2(50, 50)); // first: draws the place it was created with
        var sheet2 = s.Shell.OpenSheet(s.Sheet2)!;
        PlaceAt(sheet2, new Point2(50, 50)); // again: a new place
        PlaceAt(sheet2, new Point2(90, 50)); // and again

        Assert.Equal(3, s.Store.Current.Devices[gp].Functions.Count);
        var places = s.Store.Current.Sheets.Values.OrderBy(x => x.Number)
            .SelectMany(x => x.Symbols.Values.Where(y => y.DeviceId == gp).OrderBy(y => y.Position.X))
            .Select(y => string.Join(",", s.Store.Current.Devices[gp].Functions[y.Function!].Points.Values.Select(p => p.Pin)))
            .ToList();
        Assert.Equal(["1", "2", "3"], places);

        s.Store.Undo(); // the third placement is one step: the place and its symbol together
        Assert.Equal(2, s.Store.Current.Devices[gp].Functions.Count);
    }

    [AvaloniaFact]
    public void CtrlPageDown_StepsThroughTheSheetsByNumber()
    {
        var s = NewSetup();

        s.Shell.NextSheetCommand.Execute(null);
        Assert.Equal(s.Sheet2, s.Shell.ActiveSheet?.SheetId);
        s.Shell.NextSheetCommand.Execute(null);
        Assert.Equal(s.Sheet1, s.Shell.ActiveSheet?.SheetId);
        s.Shell.PreviousSheetCommand.Execute(null);
        Assert.Equal(s.Sheet2, s.Shell.ActiveSheet?.SheetId);
    }

    [Fact]
    public void PinPicker_ListsEveryPin_WithWhereItIsDrawn_AndFiltersByAllTerms()
    {
        var e1 = DeviceId.New();
        var e2 = DeviceId.New();
        var sheet = SheetId.New();
        var store = new DocumentStore(ProjectDocument.Create("Test", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        store.Execute(new AddDevice(new Device { Id = e1, Tag = "E1", Parts = DeviceParts.Only(TestParts.Lamp.Id), Description = "Left" }));
        store.Execute(new AddDevice(new Device { Id = e2, Tag = "E2", Parts = DeviceParts.Only(TestParts.Lamp.Id), Description = "Right" }));
        store.Execute(new AddSheet(new Sheet { Id = sheet, Number = 3, PlotFrameId = PlotFrameDefaults.A3LandscapeId }));
        store.Execute(new PlaceSymbol(sheet, new SymbolInstance { Id = SymbolInstanceId.New(), DeviceId = e2 }));

        var picker = new PinPickerViewModel(store.Current, TestParts.Catalog);

        Assert.Equal(["E1.X1.1", "E1.X1.2", "E2.X1.1", "E2.X1.2"], picker.Pins.Select(p => p.Label));
        Assert.Equal(SchematicStrings.PinPickerNotDrawn, picker.Pins[0].Sheets);
        Assert.Equal("3", picker.Pins[2].Sheets);
        Assert.False(picker.AcceptCommand.CanExecute(null));

        picker.Filter = "right x1.2";

        var only = Assert.Single(picker.Pins);
        Assert.Equal("E2.X1.2", only.Label);
        Assert.Same(only, picker.SelectedPin); // a single match is preselected
        picker.AcceptCommand.Execute(null);
        Assert.Equal(new PinRef(e2, "X1", "2"), picker.Result);
    }

    [AvaloniaFact]
    public void OffSheetWireTool_FourClicksAcrossSheets_ShowsWireInstantlyOnSheet1_AndEndsToolOnBothSheets()
    {
        var s = NewSetup();
        var sheet1 = s.Shell.OpenSheet(s.Sheet1)!;
        sheet1.UseOffSheetWire();
        Assert.Equal("OFFSHEET", sheet1.ActiveToolName);

        // 1. Click start pin on Sheet 1
        sheet1.PointerDown(PinAt(sheet1, s.E1, "1"));

        // 2. Click to place departure arrow on Sheet 1
        sheet1.PointerDown(new Point2(380, 100));

        // Wire 1 and Arrow 1 should be immediately visible in ToolPreviews on Sheet 1
        Assert.NotNull(sheet1.State.ToolPreviews);
        Assert.Equal(3, sheet1.State.ToolPreviews.Count);

        // 3. Switch to Sheet 2
        var sheet2 = s.Shell.OpenSheet(s.Sheet2)!;
        Assert.Equal("OFFSHEET", sheet2.ActiveToolName);
        // Sheet 1 retains source preview
        Assert.NotNull(sheet1.State.ToolPreviews);
        Assert.Equal(2, sheet1.State.ToolPreviews.Count);

        // Click to place arrival arrow on Sheet 2
        sheet2.PointerDown(new Point2(20, 100));

        // 4. Click destination pin on Sheet 2
        sheet2.PointerDown(PinAt(sheet2, s.E2, "1"));

        // Both sheets MUST immediately end the OFFSHEET tool and return to SELECT
        Assert.Equal("SELECT", sheet2.ActiveToolName);
        Assert.Equal("SELECT", sheet1.ActiveToolName);
        Assert.Null(sheet1.State.ToolPreviews);
        Assert.Null(sheet2.State.ToolPreviews);

        // Real wire committed
        var wire = Assert.Single(s.Store.Current.Wires.Values);
        Assert.Equal((new PinRef(s.E1, "X1", "1"), new PinRef(s.E2, "X1", "1")), (wire.A, wire.B));
    }
}
