// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Pages;

namespace Dcad.App.Tests.Effort;

/// <summary>CR-55: how many operations a job takes, counted by a hand that presses only what is on the screen.</summary>
[Collection(nameof(AppLanguage))]
public sealed class EffortTests
{
    [AvaloniaTheory]
    [InlineData("circuit", 57, 1)] // before CR-55: 95 operations, 11 switches
    [InlineData("relay", 13, 1)] // before: 21, 3
    [InlineData("sensor", 11, 6)]
    [InlineData("controller", 14, 1)]
    [InlineData("pin table", 9, 1)]
    [InlineData("controller again", 10, 3)] // before CR-56 a tab of its own, and a question typed as a pattern
    public void AJob_TakesNoMoreOperationsThanItDid(string job, int operations, int switches)
    {
        var (app, hand) = Start(job);
        using (app)
        {
            try
            {
                (job switch
                {
                    "relay" => (Action<WholeAppRun, Hand>)MakeRelay,
                    "sensor" => DrawASensor,
                    "controller" => MakeController,
                    "pin table" => PasteAController,
                    "controller again" => EditAController,
                    _ => Draw,
                })(app, hand);
                Assert.True(hand.Operations <= operations && hand.Switches <= switches, $"{job}: {hand.Summary}, and it took {operations} and {switches}");
            }
            finally
            {
                Say(job, hand);
                app.Look("end");
            }
        }
    }

    private static (WholeAppRun App, Hand Hand) Start(string name)
    {
        var app = new WholeAppRun("en", "effort-" + name);
        WholeAppRun.Wait(app.Library.ReloadAsync());
        app.NewProjectFolder = Path.Combine(app.Folder, "Work lights.dcad");
        WholeAppRun.Wait(app.Shell.Session.NewProjectCommand.ExecuteAsync(null));
        WholeAppRun.Settle();
        var hand = new Hand(app);
        hand.See();
        return (app, hand);
    }

    private static void Draw(WholeAppRun app, Hand hand)
    {
        var store = app.Shell.Session.Store!;
        var page = SchematicPages.For(app.Shell.Host).Active!;

        Point2 Pin(double x, double y) => page.Scene.Items.OfType<PinMarkerRenderItem>().Select(m => m.Position).MinBy(p => Math.Abs(p.X - x) + Math.Abs(p.Y - y));

        void Place(string name, params (double X, double Y)[] at)
        {
            hand.Press(name);
            foreach (var (x, y) in at)
            {
                hand.ClickPage(x, y);
            }
        }

        void Wire(Point2 from, Point2 to, bool asked = false)
        {
            hand.DragPage(from, to);
            if (asked)
            {
                hand.Key(Key.A); // two wires on one pin: allowed, and not asked again
            }
        }

        // The devices, from the palette: battery, two fuses, a switch, a relay in two pieces, two lamps, the grounds.
        Place("Battery", (60, 150));
        Place("Fuse", (110, 220));
        hand.Fill("Value", "20", enter: true);
        hand.ClickPage(110, 180);
        Place("Toggle switch", (170, 220));
        Place("Relay coil", (230, 220));
        Place("NO contact", (230, 180));
        Place("Lamp", (300, 187.5), (300, 147.5));
        Place("Chassis ground", (270, 210), (330, 180), (330, 140), (90, 130));
        app.Look("placed");
        Assert.Equal(8, store.Current.Devices.Count); // G1, F1, F2, S1, K1, E1, E2, the ground point

        // The wires: the control circuit, the supply, the ground.
        hand.Key(Key.W);
        app.Look("wire tool");
        hand.Press("1");
        hand.Press("WH");
        Wire(new(125, 220), new(170, 220));
        Wire(new(185, 220), new(230, 220));
        hand.Press("2.5");
        hand.Press("RD");
        Wire(new(60, 150), new(110, 220));
        Wire(new(60, 150), new(110, 180), asked: true);
        Wire(new(125, 180), new(230, 180));
        Wire(Pin(230, 165), new(300, 187.5));
        Wire(Pin(230, 165), new(300, 147.5));
        hand.Press("BK");
        Wire(new(245, 220), new(270, 210));
        Wire(new(315, 187.5), new(330, 180));
        Wire(new(315, 147.5), new(330, 140));
        Wire(new(75, 150), new(90, 130));
        hand.Key(Key.Escape);
        Assert.Equal(11, store.Current.Wires.Count);
        app.Look("wires");

        // What is bought: a relay for K1.
        hand.ClickPage(237.5, 220);
        hand.InNextDialog(() => hand.Type("relay", enter: true));
        hand.Press("Assign part...");
        app.Look("relay assigned");
        Assert.NotNull(DeviceParts.MainId(store.Current.Devices.Values.Single(d => d.Tag == "K1")));

        // Set right afterwards: the switch has a name of its own, a wire another colour, the page a title; saved.
        hand.ClickPage(177.5, 220);
        hand.Fill("Tag", "S7", enter: true);
        Assert.Contains(store.Current.Devices.Values, d => d.Tag == "S7");
        hand.ClickPage(150, 220);
        app.Look("wire selected");
        hand.Choose("Colour", i => i.ToString()!.Contains("YE", StringComparison.Ordinal));
        hand.ClickPage(200, 100);
        hand.Fill("Title", "Work lights", enter: true);
        hand.Key(Key.S, KeyModifiers.Control);
        hand.See();
        app.Look("page");
        Assert.Equal("Work lights", store.Current.Sheets[page.SheetId].Title);
    }

    /// <summary>A part nobody has yet, from its datasheet, placed on the page: its two pieces.</summary>
    private static void MakeRelay(WholeAppRun app, Hand hand)
    {
        var store = app.Shell.Session.Store!;
        hand.InNextDialog(() =>
        {
            app.Look(app.Dialog!, "new component");
            hand.Press("Relay");
            app.Look(app.Dialog!, "relay");
            hand.Type("Bosch");
            hand.Fill("Part number", "0 332 209 150");
            hand.Fill("Coil voltage (V)", "24");
            hand.Fill("Rated current NO (A)", "10");
            app.Look(app.Dialog!, "relay filled in");
            hand.Press("Save and place");
        });
        hand.Press("New component…");
        app.Look("saved");
        hand.ClickPage(200, 200);
        hand.ClickPage(200, 160); // its contact: the next piece
        hand.Key(Key.Escape);
        hand.See();
        Assert.Single(store.Current.Devices);
        Assert.Equal(2, SchematicPages.For(app.Shell.Host).Active!.Scene.Items.OfType<PinMarkerRenderItem>().Select(m => m.Owner.Id).Distinct().Count());
    }

    /// <summary>A part whose symbol nobody has: its own drawing, made on the way.</summary>
    private static void DrawASensor(WholeAppRun app, Hand hand)
    {
        var store = app.Shell.Session.Store!;
        hand.InNextDialog(() =>
        {
            hand.Press("Sensors");
            hand.Type("Danfoss");
            hand.Fill("Part number", "MBS 1250");
            hand.Press("Change…");
            app.Look(app.Dialog!, "drawings");
            hand.Press("Draw it yourself…");
        });
        hand.Press("New component…");
        app.Look("symbol editor");
        hand.InNextDialog(() =>
        {
            app.Look(app.Dialog!, "back with the drawing");
            hand.Press("Save and place");
        });
        hand.Press("Save and back to the part");
        app.Look("sensor in hand");
        hand.ClickPage(200, 150);
        hand.Key(Key.Escape);
        hand.See();
        Assert.Equal("danfoss/mbs-1250", DeviceParts.MainId(Assert.Single(store.Current.Devices.Values))!.Value.Value);
    }

    /// <summary>A controller of 24 inputs and 8 outputs, from its pin table.</summary>
    private static void MakeController(WholeAppRun app, Hand hand)
    {
        hand.InNextDialog(() =>
        {
            hand.Press("ECU / module");
            hand.Type("Danfoss");
            hand.Fill("Part number", "MC050-010");
            hand.Fill("Count", "24");
            hand.Press("Add");
            hand.Choose("Type", i => i is Dcad.Modules.Library.PartEditor.Editing.ChannelType { Prefix: "HS" or "DO" });
            hand.Fill("Count", "8");
            hand.Press("Add");
            app.Look(app.Dialog!, "controller");
            hand.Press("Save");
        });
        hand.Press("New component…");
        WholeAppRun.Wait(app.Shown);
        hand.See();
        WholeAppRun.Wait(app.Library.ReloadAsync());
        Assert.True(app.Library.Catalog.TryGetPart(PartId.Parse("danfoss/mc050-010"), out var part));
        Assert.Equal(32, part.Functions.Count);
    }

    /// <summary>CR-56: the same from a datasheet's table: every pin with its name, 24 V, ground and CAN among them; two do not say what they are.</summary>
    private static void PasteAController(WholeAppRun app, Hand hand)
    {
        hand.InNextDialog(() =>
        {
            hand.Press("ECU / module");
            hand.Type("Danfoss");
            hand.Fill("Part number", "MC050-010");
            WholeAppRun.Wait(app.Dialog!.Clipboard!.SetTextAsync(Datasheet));
            hand.Press("Paste from Excel");
            app.Look(app.Dialog!, "pasted");
            hand.Choose("2 selected", i => i is Dcad.Modules.Library.PartEditor.Editing.ChannelType { Word: "HS" });
            hand.Press("Save");
        });
        hand.Press("New component…");
        WholeAppRun.Wait(app.Shown);
        hand.See();
        WholeAppRun.Wait(app.Library.ReloadAsync());
        Assert.True(app.Library.Catalog.TryGetPart(PartId.Parse("danfoss/mc050-010"), out var part));
        Assert.Equal(["dcad/io-can 1", "dcad/io-di 20", "dcad/io-do-hs 2", "dcad/io-ground 1", "dcad/io-power 1", "dcad/io-pwm 10", "dcad/io-supply 1"],
            part.Functions.GroupBy(f => f.Type.Value).Select(g => $"{g.Key} {g.Count()}").Order(StringComparer.Ordinal));
        Assert.Equal(38, part.ConnectionPoints.Single().Pins.Count);
    }

    private static readonly string Datasheet = string.Join('\n', (string[])
    [
        "Pin\tName\tMax current", "1\tVBAT\t", "2\tGND\t", "3\tCAN0_H\t", "4\tCAN0_L\t", "5\tSensor supply 5 V\t",
        .. Enumerable.Range(6, 20).Select(n => $"{n}\tDIN{n - 5}\t"), .. Enumerable.Range(26, 10).Select(n => $"{n}\tPWM/DOUT\t3"), "36\tLamp left\t", "37\tLamp right\t", "38\tn.c.\t",
    ]);

    /// <summary>CR-56: a saved controller opened from the Library page is on the page it was made on; it gets eight inputs on a second plug.</summary>
    private static void EditAController(WholeAppRun app, Hand hand)
    {
        app.Answer<Dcad.Modules.Library.PartEditor.Editor.NewPartViewModel>(d =>
        {
            d.ChooseKindCommand.Execute(d.Kinds.Single(k => k.Start.Id == "module"));
            (d.Maker, d.PartNumber) = ("Danfoss", "MC050-010");
            d.PastePins(Datasheet);
            d.SaveCommand.Execute(null);
            Assert.True(d.IsSaved, d.Error);
        });
        app.Run("NEWPART");
        WholeAppRun.Wait(app.Shown);
        WholeAppRun.Wait(app.Library.ReloadAsync());

        hand.Press("Library");
        hand.PressIn("Library", new Avalonia.Rect(0, 60, 80, 80)); // the tab, then the page
        app.Window.Settle();
        hand.PressIn("Parts", new Avalonia.Rect(30, 200, 300, 60));
        hand.Press<Avalonia.Controls.TextBox>(t => t.Classes.Contains("search"), "search");
        hand.Type("MC050-010");
        app.Look("library");
        hand.InNextDialog(() =>
        {
            app.Look(app.Dialog!, "the same page");
            hand.Fill("Connector", "X2");
            hand.Press("Add");
            app.Look(app.Dialog!, "a second plug");
            hand.Press("Save");
        });
        hand.Press("Edit…");
        WholeAppRun.Wait(app.Shown);
        hand.See();
        WholeAppRun.Wait(app.Library.ReloadAsync());
        Assert.True(app.Library.Catalog.TryGetPart(PartId.Parse("danfoss/mc050-010"), out var part));
        Assert.Equal([("X1", 38), ("X2", 8)], part.ConnectionPoints.Select(p => (p.Id, p.Pins.Count)));
        Assert.Contains(part.Functions, f => f.Name == "DIN21" && f.Points["I"] == new LocalPinRef("X2", "1"));
    }

    private static void Say(string job, Hand hand)
    {
        if (Environment.GetEnvironmentVariable("DCAD_EFFORT") is { Length: > 0 } folder)
        {
            Directory.CreateDirectory(folder);
            File.WriteAllLines(Path.Combine(folder, job + ".txt"), [hand.Summary, .. hand.Log]);
        }
    }
}
