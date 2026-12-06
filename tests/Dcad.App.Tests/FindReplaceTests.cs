// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Headless.XUnit;
using Dcad.App.Localization;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Pages;

namespace Dcad.App.Tests;

/// <summary>SE-18 find and replace across the project, SE-17 the undo and redo buttons say what they undo and redo.</summary>
public sealed class FindReplaceTests
{
    private static readonly SheetId Page = SheetId.New();

    private sealed record Project(MainWindowViewModel Shell, DocumentStore Store, SheetEditorViewModel Editor, SymbolInstanceId S1, WireId Wire, SignalLabelId Label, TextNoteId Text);

    /// <summary>E1 "Headlamp left" and E2, wire 5 with the signal HEADLAMP_FUSED, a label HEADLAMP and a text "Check headlamp aim".</summary>
    private static Project NewProject()
    {
        var shell = new MainWindowViewModel(new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")));
        var store = new DocumentStore(ProjectDocument.Create("Find", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        var (e1, e2, s1, s2, wire) = (DeviceId.New(), DeviceId.New(), SymbolInstanceId.New(), SymbolInstanceId.New(), WireId.New());
        var (label, text) = (SignalLabelId.New(), TextNoteId.New());
        Assert.True(store.Execute(new Transaction("Set up",
        [
            new AddSheet(new Sheet { Id = Page, Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId }),
            new AddDevice(new Device { Id = e1, Tag = "E1", Parts = DeviceParts.Only(TestParts.Lamp.Id), Description = "Headlamp left" }),
            new AddDevice(new Device { Id = e2, Tag = "E2", Parts = DeviceParts.Only(TestParts.Lamp.Id) }),
            new PlaceSymbol(Page, new SymbolInstance { Id = s1, DeviceId = e1, Position = new Point2(50, 100) }),
            new PlaceSymbol(Page, new SymbolInstance { Id = s2, DeviceId = e2, Position = new Point2(150, 100) }),
            new AddWire(new Wire { Id = wire, Number = "5", A = new PinRef(e1, "X1", "2"), B = new PinRef(e2, "X1", "1"), CsaMm2 = 1.5, Color = "RD", SignalName = "HEADLAMP_FUSED" }),
            new AddLabel(Page, new SignalLabel { Id = label, SignalName = "HEADLAMP", Position = new Point2(100, 120) }),
            new AddText(Page, new TextNote { Id = text, Text = "Check headlamp aim", Position = new Point2(50, 160) }),
        ])).Succeeded);
        shell.Session.Store = store;
        return new Project(shell, store, SchematicPages.For(shell.Host).Open(Page)!, s1, wire, label, text);
    }

    private static string Output(Project p) => string.Join('\n', p.Shell.CommandLine.Log.Lines.Select(l => string.Concat(l.Parts.Select(part => part.Text))));

    private static void Answer(Project p, string text)
    {
        p.Shell.CommandLine.InputText = text;
        p.Shell.CommandLine.SubmitCommand.Execute(null);
    }

    [AvaloniaFact]
    public void Find_ListsEveryKindOfMatch_AndTheDeviceAndWireAreLinks()
    {
        var p = NewProject();

        p.Shell.CommandLine.Invoke("FIND headlamp");

        var output = Output(p);
        Assert.Contains("4 match(es) for 'headlamp'", output, StringComparison.Ordinal); // E1's description, the wire's signal, the label, the text
        Assert.Contains("E1: device Headlamp left, page 1", output, StringComparison.Ordinal);
        Assert.Contains("wire 5: E1.X1.2 to E2.X1.1 (HEADLAMP_FUSED)", output, StringComparison.Ordinal);
        Assert.Contains("label HEADLAMP, page 1", output, StringComparison.Ordinal);
        Assert.Contains("text \"Check headlamp aim\", page 1", output, StringComparison.Ordinal);
        var links = p.Shell.CommandLine.Log.Lines.SelectMany(l => l.Parts).Where(part => part.IsLink).Select(part => part.Text).ToList();
        Assert.Contains("E1", links); // a click on it selects and reveals it
        Assert.Contains("5", links);
    }

    [AvaloniaFact]
    public void Find_ByWireNumber_FindsTheWire_AndAnEmptyResultIsNotAnError()
    {
        var p = NewProject();

        p.Shell.CommandLine.Invoke("FIND 5");
        Assert.Contains("wire 5:", Output(p), StringComparison.Ordinal);

        p.Shell.CommandLine.Invoke("FIND zzz");
        Assert.Contains("0 match(es) for 'zzz'", Output(p), StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public void Replace_ChangesTextsLabelsAndSignalNames_InOneStep_AndKeepsTheirIds()
    {
        var p = NewProject();
        var steps = p.Store.UndoSteps.Count;

        p.Shell.CommandLine.Invoke("REPLACE headlamp");
        Answer(p, "front lamp");

        var sheet = p.Store.Current.Sheets[Page];
        Assert.Equal("Check front lamp aim", sheet.Texts[p.Text].Text);
        Assert.Equal("front lamp", sheet.Labels[p.Label].SignalName);
        Assert.Equal("front lamp_FUSED", p.Store.Current.Wires[p.Wire].SignalName);
        Assert.Equal("Headlamp left", p.Store.Current.Devices.Values.Single(d => d.Tag == "E1").Description); // tags and descriptions are not replaced
        Assert.Equal(steps + 1, p.Store.UndoSteps.Count);
        Assert.Contains("3 change(s)", Output(p), StringComparison.Ordinal);

        p.Store.Undo();
        Assert.Equal("Check headlamp aim", p.Store.Current.Sheets[Page].Texts[p.Text].Text);
        Assert.Equal("HEADLAMP_FUSED", p.Store.Current.Wires[p.Wire].SignalName);
    }

    [AvaloniaFact]
    public void Replace_WithNothing_ClearsASignalNameButKeepsAnEmptyLabelOrText()
    {
        var p = NewProject();

        p.Shell.CommandLine.Invoke("REPLACE HEADLAMP_FUSED");
        Answer(p, string.Empty);
        Assert.Null(p.Store.Current.Wires[p.Wire].SignalName);

        p.Shell.CommandLine.Invoke("REPLACE headlamp");
        Answer(p, string.Empty);
        Assert.Equal("Check  aim", p.Store.Current.Sheets[Page].Texts[p.Text].Text); // what is left is not empty
        Assert.Equal("HEADLAMP", p.Store.Current.Sheets[Page].Labels[p.Label].SignalName); // it would be empty: kept
    }

    [AvaloniaFact]
    public void Replace_AWordByItself_IsNotAChange_AndLeavesNoUndoStep()
    {
        var p = NewProject();
        var before = p.Store.Current;

        p.Shell.CommandLine.Invoke("REPLACE Check headlamp aim");
        Answer(p, "Check headlamp aim"); // only the one text has it, and it comes out as it was

        Assert.Same(before, p.Store.Current);
    }

    [AvaloniaFact]
    public void Replace_WhenNothingHasTheText_SaysSo_AndChangesNothing()
    {
        var p = NewProject();
        var before = p.Store.Current;

        p.Shell.CommandLine.Invoke("REPLACE zzz");
        Answer(p, "x");

        Assert.Same(before, p.Store.Current);
        Assert.Contains("no text, label or signal name has 'zzz'", Output(p), StringComparison.Ordinal); // the Output drops the command's own prefix
    }

    [AvaloniaFact]
    public void TheUndoAndRedoButtons_SayWhatTheyWouldUndoAndRedo()
    {
        var p = NewProject();
        p.Editor.State.ReplaceSelection([EntityRef.Of(p.S1)]);

        p.Shell.CommandLine.Invoke("ROTATE");
        Assert.Equal($"{Strings.QatUndo} - Rotate symbol", p.Shell.UndoTooltip);

        p.Shell.UndoCommand.Execute(null);
        Assert.Equal($"{Strings.QatRedo} - Rotate symbol", p.Shell.RedoTooltip);
    }
}
