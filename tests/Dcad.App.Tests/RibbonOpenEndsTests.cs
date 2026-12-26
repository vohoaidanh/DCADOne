// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Headless.XUnit;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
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

/// <summary>S7 DP-G1: the ribbon items that ran nothing - Select all, the selection filter, Shield group, the Text
/// Tools, the template combo, the cross-reference switch and the pressed looks (D-104).</summary>
public sealed class RibbonOpenEndsTests
{
    private static readonly SheetId Page = SheetId.New();

    private sealed record Project(MainWindowViewModel Shell, DocumentStore Store, SheetEditorViewModel Editor, WireId Wire, TextNoteId Text, SignalLabelId Label);

    /// <summary>E1 and E2 joined by wire 5, a label on the wire and a text on page 1.</summary>
    private static Project NewProject()
    {
        var shell = new MainWindowViewModel(new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")));
        var store = new DocumentStore(ProjectDocument.Create("S7", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        var (e1, e2) = (DeviceId.New(), DeviceId.New());
        var (s1, s2) = (SymbolInstanceId.New(), SymbolInstanceId.New());
        var wire = WireId.New();
        var text = TextNoteId.New();
        var label = SignalLabelId.New();
        Assert.True(store.Execute(new Transaction("Set up",
        [
            new AddSheet(new Sheet { Id = Page, Number = 1, PlotFrameId = PlotFrameDefaults.A3LandscapeId }),
            new AddDevice(new Device { Id = e1, Tag = "E1", Parts = DeviceParts.Only(TestParts.Lamp.Id) }),
            new AddDevice(new Device { Id = e2, Tag = "E2", Parts = DeviceParts.Only(TestParts.Lamp.Id) }),
            new PlaceSymbol(Page, new SymbolInstance { Id = s1, DeviceId = e1, Position = new Point2(50, 100) }),
            new PlaceSymbol(Page, new SymbolInstance { Id = s2, DeviceId = e2, Position = new Point2(150, 100) }),
            new AddWire(new Wire { Id = wire, Number = "5", A = new PinRef(e1, "X1", "2"), B = new PinRef(e2, "X1", "1"), CsaMm2 = 1.5, Color = "RD" }),
            new AddWireGraphic(Page, new WireGraphic { Id = WireGraphicId.New(), WireId = wire, Start = new PinGraphicAnchor(s1, new("X1", "2")), End = new PinGraphicAnchor(s2, new("X1", "1")) }),
            new AddLabel(Page, new SignalLabel { Id = label, SignalName = "HEADLAMP", Position = new Point2(100, 120), AttachedWireId = wire }),
            new AddText(Page, new TextNote { Id = text, Text = "note", Position = new Point2(50, 160) }),
        ])).Succeeded);
        shell.Session.Store = store;
        var editor = SchematicPages.For(shell.Host).Open(Page)!;
        return new Project(shell, store, editor, wire, text, label);
    }

    private static void Type(MainWindowViewModel shell, string line)
    {
        shell.CommandLine.InputText = line;
        shell.CommandLine.SubmitCommand.Execute(null);
    }

    private static HashSet<string> SelectedKinds(Project p) => [.. p.Editor.State.Selected.Select(o => o.Kind)];

    [AvaloniaFact]
    public void SelectAll_TakesEveryItemOfThePage_ButWhatTheFilterLeavesOut()
    {
        var p = NewProject();

        p.Shell.CommandLine.Invoke("SELECTALL");
        Assert.Equal(5, p.Editor.State.Selected.Count); // two symbols, the wire, the label, the text
        Assert.Equal([EntityKind.Label, EntityKind.Symbol, EntityKind.Text, EntityKind.Wire], SelectedKinds(p).Order());

        // SR-HOME-08: the drop-down turns Wires off - the selection drops them at once, Select all leaves them out.
        var filter = p.Shell.Ribbon.FindItem("SR-HOME-08")!;
        Assert.True(filter.IsAvailable && filter.IsCombo);
        Assert.Equal(SchematicStrings.FilterAll, filter.Value);
        filter.Choices.Single(c => c.Label.EndsWith(SchematicStrings.FilterWires, StringComparison.Ordinal)).Run.Execute(null);
        Assert.DoesNotContain(EntityKind.Wire, SelectedKinds(p));
        Assert.Equal(SchematicStrings.Format(SchematicStrings.FilterSome, 4), filter.Value);

        p.Shell.CommandLine.Invoke("SELECTALL");
        Assert.DoesNotContain(EntityKind.Wire, SelectedKinds(p));
        Assert.False(p.Editor.State.IsSelectable(EntityRef.Of(p.Wire)));

        // SELFILTER typed: T turns texts off; A turns everything on again.
        p.Shell.CommandLine.Invoke("SELFILTER");
        Assert.True(p.Shell.CommandLine.AnswerChoice('t'));
        Assert.Equal(SelectionFilterKinds.All & ~SelectionFilterKinds.Wires & ~SelectionFilterKinds.Texts, SchematicPages.For(p.Shell.Host).SelectionFilter);
        p.Shell.CommandLine.Invoke("SELFILTER");
        Assert.True(p.Shell.CommandLine.AnswerChoice('a'));
        Assert.Equal(SelectionFilterKinds.All, SchematicPages.For(p.Shell.Host).SelectionFilter);
    }

    [AvaloniaFact]
    public void Shield_PutsTheSelectedWiresInTheNextFreeGroup_AndDashTakesThemOut()
    {
        var p = NewProject();
        p.Editor.State.ReplaceSelection([EntityRef.Of(p.Wire)]);

        p.Shell.CommandLine.Invoke("SHIELD");
        Assert.Contains("SH1", p.Shell.CommandLine.ActivePrompt, StringComparison.Ordinal);
        Type(p.Shell, string.Empty);
        Assert.Equal("SH1", p.Store.Current.Wires[p.Wire].ShieldGroup);

        p.Shell.CommandLine.Invoke("SHIELD");
        Type(p.Shell, "-");
        Assert.Null(p.Store.Current.Wires[p.Wire].ShieldGroup);
        p.Store.Undo();
        Assert.Equal("SH1", p.Store.Current.Wires[p.Wire].ShieldGroup); // one step each
    }

    [AvaloniaFact]
    public void TextTools_BoldFrameHeightAlign_EachOneStep_AndTheTogglesShowTheSelection()
    {
        var p = NewProject();
        var bold = p.Shell.Ribbon.FindItem("SR-TXT-05")!;
        var height = p.Shell.Ribbon.FindItem("SR-TXT-02")!;
        Assert.True(bold.IsAvailable);
        Assert.False(bold.IsChecked);

        p.Editor.State.ReplaceSelection([EntityRef.Of(p.Text), EntityRef.Of(p.Label)]);
        bold.IsChecked = true; // the toggle runs TEXTBOLD
        Assert.True(p.Store.Current.Sheets[Page].Texts[p.Text].Bold);
        Assert.True(bold.IsChecked);

        height.Choices.Single(c => c.Label == "5 mm").Run.Execute(null);
        Assert.Equal(5, p.Store.Current.Sheets[Page].Texts[p.Text].HeightMm);
        Assert.Equal(5, p.Store.Current.Sheets[Page].Labels[p.Label].HeightMm); // labels take the height too
        Assert.Equal("5 mm", height.Value);

        p.Shell.Ribbon.FindItem("SR-TXT-03")!.Choices.Single(c => c.Label == SchematicStrings.AlignRightName).Run.Execute(null);
        Assert.Equal(HorizontalAlign.Right, p.Store.Current.Sheets[Page].Texts[p.Text].HAlign);

        p.Shell.CommandLine.Invoke("TEXTFRAME");
        Assert.True(p.Store.Current.Sheets[Page].Texts[p.Text].Framed);
        Assert.True(p.Shell.Ribbon.FindItem("SR-TXT-06")!.IsChecked);

        p.Store.Undo(); // frame
        p.Store.Undo(); // align
        p.Store.Undo(); // height
        Assert.Equal(2.5, p.Store.Current.Sheets[Page].Texts[p.Text].HeightMm);
        Assert.True(p.Store.Current.Sheets[Page].Texts[p.Text].Bold);
        Assert.Equal(2.5, p.Store.Current.Sheets[Page].Labels[p.Label].HeightMm);
    }

    [AvaloniaFact]
    public void ViewToggles_ShowTheirState_CrossReferencesAreASettingOfTheModule()
    {
        var p = NewProject();
        var pins = p.Shell.Ribbon.FindItem("SR-VIEW-06")!;
        Assert.True(pins.IsChecked);
        pins.IsChecked = false; // runs PINNUMBERS
        Assert.False(p.Store.Current.Settings.Drawing.ShowPinNumbers);
        Assert.False(pins.IsChecked);

        var xrefs = p.Shell.Ribbon.FindItem("SR-VIEW-09")!;
        Assert.True(xrefs.IsChecked);
        p.Shell.CommandLine.Invoke("XREFS");
        Assert.False(xrefs.IsChecked);
        Assert.False(p.Editor.ShowCrossReferences);
        Assert.False(SchematicPages.For(p.Shell.Host).ShowCrossReferences);
        Assert.Equal("false", p.Shell.Host.Settings.Read(SchematicPages.ShowCrossReferencesKey));
    }

    [AvaloniaFact]
    public void WireData_WritesSizeAndColourBesideTheNumbers_WhichComeOnWithThem_OneStep()
    {
        var p = NewProject();
        var data = p.Shell.Ribbon.FindItem("SR-VIEW-15")!;
        var numbers = p.Shell.Ribbon.FindItem("SR-VIEW-07")!;
        Assert.True(data.IsAvailable);
        Assert.False(data.IsChecked);
        numbers.IsChecked = false;
        var steps = p.Store.UndoSteps.Count;

        data.IsChecked = true; // runs WIRESPECS: with the numbers hidden it would show nothing
        Assert.True(p.Store.Current.Settings.Drawing is { ShowWireSpecs: true, ShowWireNumbers: true });
        Assert.True(data.IsChecked && numbers.IsChecked);
        Assert.Equal(steps + 1, p.Store.UndoSteps.Count);

        numbers.IsChecked = false; // what is not on the page is not shown pressed
        Assert.False(data.IsChecked);
        data.IsChecked = true;
        Assert.True(p.Store.Current.Settings.Drawing is { ShowWireSpecs: true, ShowWireNumbers: true });

        data.IsChecked = false;
        Assert.True(p.Store.Current.Settings.Drawing is { ShowWireSpecs: false, ShowWireNumbers: true });
    }

    [AvaloniaFact]
    public void LockPosition_TogglesBySelection_AndShowsPressed()
    {
        var p = NewProject();
        var symbol = p.Store.Current.Sheets[Page].Symbols.Keys.First();
        var item = p.Shell.Ribbon.FindItem("SR-SYM-04")!;
        p.Editor.State.ReplaceSelection([EntityRef.Of(symbol)]);
        Assert.False(item.IsChecked);

        p.Shell.CommandLine.Invoke("LOCKPOSITION");
        Assert.True(SymbolLock.IsLocked(p.Store.Current.Sheets[Page].Symbols[symbol]));
        Assert.True(item.IsChecked);
        p.Shell.CommandLine.Invoke("LOCKPOSITION");
        Assert.False(SymbolLock.IsLocked(p.Store.Current.Sheets[Page].Symbols[symbol]));
    }

    [AvaloniaFact]
    public void TemplateCombo_ChangesTheActivePagesTemplate()
    {
        var p = NewProject();
        var template = p.Shell.Ribbon.FindItem("SR-PAGE-09")!;
        Assert.Equal(PlotFrameDefaults.A3LandscapeId, template.Value);
        var other = template.Choices.Select(c => c.Label).First(l => l != PlotFrameDefaults.A3LandscapeId);

        template.Choices.Single(c => c.Label == other).Run.Execute(null);

        Assert.Equal(other, p.Store.Current.Sheets[Page].PlotFrameId);
        Assert.Equal(other, template.Value);
    }

    [AvaloniaFact]
    public void MatchProperties_CopiesTheSourcesLook_OneStepPerClick()
    {
        var p = NewProject();
        var other = TextNoteId.New();
        Assert.True(p.Store.Execute(new AddText(Page, new TextNote { Id = other, Text = "other", Position = new Point2(200, 160) })).Succeeded);
        Assert.True(p.Store.Execute(new UpdateText(Page, p.Store.Current.Sheets[Page].Texts[p.Text] with { HeightMm = 5, Bold = true, Framed = true })).Succeeded);

        p.Shell.CommandLine.Invoke("MATCHPROP"); // nothing selected
        Assert.Contains(SchematicStrings.MatchSelectFirst, p.Shell.CommandLine.History);

        p.Editor.State.ReplaceSelection([EntityRef.Of(p.Text)]);
        p.Shell.CommandLine.Invoke("MA");
        Assert.IsType<MatchPropertiesTool>(p.Editor.ActiveTool);
        var steps = p.Store.UndoSteps.Count;
        var copy = MatchPropertiesTool.Copy(p.Store.Current, EntityRef.Of(p.Text), EntityRef.Of(other))!;
        Assert.True(p.Store.Execute(copy).Succeeded);

        var matched = p.Store.Current.Sheets[Page].Texts[other];
        Assert.Equal((5.0, true, true, "other"), (matched.HeightMm, matched.Bold, matched.Framed, matched.Text));
        Assert.Equal(steps + 1, p.Store.UndoSteps.Count);
        Assert.Null(MatchPropertiesTool.Copy(p.Store.Current, EntityRef.Of(p.Text), EntityRef.Of(p.Wire))); // another kind
    }

    [AvaloniaFact]
    public void AddBend_NotchesTheWireAtThePoint_RemoveBendTakesItOut_EachOneStep()
    {
        var p = NewProject();
        var graphic = p.Store.Current.Sheets[Page].WireGraphics.Values.Single();
        var path = p.Editor.Scene.Items.OfType<Dcad.Canvas.Rendering.WireRenderItem>().Single().Points;
        var longest = Enumerable.Range(0, path.Count - 1).MaxBy(i => Math.Abs(path[i + 1].X - path[i].X) + Math.Abs(path[i + 1].Y - path[i].Y));
        var middle = new Point2((path[longest].X + path[longest + 1].X) / 2, (path[longest].Y + path[longest + 1].Y) / 2);

        Assert.True(p.Editor.AddBendAt(middle));
        var bent = p.Store.Current.Sheets[Page].WireGraphics[graphic.Id];
        Assert.Equal(WireRouting.Manual, bent.Routing);
        Assert.Equal(graphic.Vertices.Count + 4, bent.Vertices.Count);

        var corner = p.Editor.Scene.Items.OfType<Dcad.Canvas.Rendering.WireRenderItem>().Single().Points[longest + 2]; // the notch's outer corner
        p.Editor.ContextPoint = corner;
        p.Shell.CommandLine.Invoke("REMOVEBEND");
        Assert.Equal(graphic.Vertices.Count, p.Store.Current.Sheets[Page].WireGraphics[graphic.Id].Vertices.Count);

        p.Store.Undo();
        Assert.Equal(bent, p.Store.Current.Sheets[Page].WireGraphics[graphic.Id]);
        p.Store.Undo();
        Assert.Equal(graphic, p.Store.Current.Sheets[Page].WireGraphics[graphic.Id]);
    }

    [AvaloniaFact]
    public void EditText_AsksForTheSelectedTextsWords()
    {
        var p = NewProject();
        p.Editor.State.ReplaceSelection([EntityRef.Of(p.Text)]);

        p.Shell.CommandLine.Invoke("EDITTEXT");
        Type(p.Shell, "changed");

        Assert.Equal("changed", p.Store.Current.Sheets[Page].Texts[p.Text].Text);
    }
}
