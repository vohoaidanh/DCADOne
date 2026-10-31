// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Headless.XUnit;
using Dcad.App.Parts;
using Dcad.App.Services;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine.Connectivity;
using Dcad.IO.Project;

namespace Dcad.App.Tests;

/// <summary>
/// M5-T7 done-when: "build the headlamp sample from scratch via UI view-models". Every step goes through
/// what a user drives - the new-device dialog, the device grid, the command line (NEWSHEET, PD, W, O, L,
/// T) and pointer clicks on the sheet editors - and the result must be the same circuit as
/// samples/headlamp.dcad: the same devices, the same 14 wires pin to pin and therefore the same nets.
/// Locations, wire CSA/color/signal names need the Properties panel (M5-T8) and harnesses/topology are M7,
/// so those are not compared; nor is drawing geometry (the sample draws only some of its wires).
/// </summary>
public sealed class HeadlampScenarioTests
{
    private sealed class FakeProjectDialogService(string folder) : IProjectDialogService
    {
        public Task<string?> PickNewProjectFolderAsync() => Task.FromResult<string?>(folder);

        public Task<string?> PickOpenFolderAsync() => Task.FromResult<string?>(null);

        public Task<string?> PickSaveAsFolderAsync() => Task.FromResult<string?>(null);

        public Task<UnsavedChangesChoice> ConfirmUnsavedChangesAsync() => Task.FromResult(UnsavedChangesChoice.Discard);
    }

    private sealed class CapturingNewDeviceDialogs : INewDeviceDialogService
    {
        public NewDeviceViewModel? Last { get; private set; }

        public Task ShowAsync(NewDeviceViewModel viewModel)
        {
            Last = viewModel;
            return Task.CompletedTask;
        }
    }

    private static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "dcad.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("Repository root not found.");
    }

    [AvaloniaFact]
    public async Task TheHeadlampSample_CanBeBuiltFromScratchThroughTheUi()
    {
        var folder = Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString());
        var dialogs = new CapturingNewDeviceDialogs();
        var shell = new MainWindowViewModel(
            new AppSettingsStore(Path.Combine(folder + ".settings", "settings.json")), new FakeProjectDialogService(folder), dialogs, BundledLibrary.Load());
        await shell.Session.NewProjectCommand.ExecuteAsync(null);

        // Devices, through the new-device dialog (part, tag, description, pin count).
        async Task NewDevice(string tag, string part, string description, int? pins = null)
        {
            await shell.NewDeviceCommand.ExecuteAsync(null);
            var dialog = dialogs.Last!;
            Assert.True(dialog.Picker.Select(PartId.Parse(part)), part);
            dialog.Tag = tag;
            dialog.Description = description;
            if (pins is { } count)
            {
                dialog.PinCount = count;
            }

            dialog.CreateCommand.Execute(null);
            Assert.Null(dialog.Error);
        }

        await NewDevice("G1", "generic/battery-12v-60ah", "Battery");
        await NewDevice("A1", "generic/fuse-relay-box-small", "Front fuse and relay box");
        await NewDevice("F1", "generic/fuse-ato-10a", "Headlamp fuse");
        await NewDevice("K1", "generic/micro-relay-5pin", "Headlamp relay");
        await NewDevice("S1", "generic/switch-headlamp", "Headlamp switch");
        await NewDevice("E1", "generic/lamp-h7-12v-55w", "Headlamp left");
        await NewDevice("E2", "generic/lamp-h7-12v-55w", "Headlamp right");
        await NewDevice("SP1", BuiltInParts.Splice.Value, "Headlamp splice", 3);
        await NewDevice("GP1", BuiltInParts.GroundPoint.Value, "Body ground front", 1); // grows one pin per extra symbol
        await NewDevice("X10", BuiltInParts.InlineConnector.Value, "Inline front/dash", 2);

        // Parents, through the device grid's Parent column.
        shell.DeviceGrid().Rows.Single(r => r.Tag == "F1").Parent = "A1";
        shell.DeviceGrid().Rows.Single(r => r.Tag == "K1").Parent = "A1";

        // Two sheets.
        shell.CommandLine.Invoke("NEWSHEET");
        var sheet1 = shell.ActiveSheet!.SheetId;
        shell.CommandLine.Invoke("NEWSHEET");
        var sheet2 = shell.ActiveSheet!.SheetId;

        void Place(string device, double x, double y)
        {
            shell.CommandLine.Invoke("PD " + device);
            shell.ActiveSheet!.PointerDown(new Point2(x, y));
            shell.ActiveSheet!.PointerUp(new Point2(x, y));
        }

        Point2 PinAt(string tag, string port, string pin)
        {
            var editor = shell.ActiveSheet!;
            var device = shell.Session.Store!.Current.Devices.Values.Single(d => d.Tag == tag).Id;
            var symbols = editor.Sheet!.Symbols.Values.Where(s => s.DeviceId == device).Select(s => RenderOwner.Of(s.Id)).ToHashSet();
            return editor.Scene.Items.OfType<PinMarkerRenderItem>().First(m => symbols.Contains(m.Owner) && m.Pin == new LocalPinRef(port, pin)).Position;
        }

        void Wire(string a, string b)
        {
            var (ta, pa, na) = Split(a);
            var (tb, pb, nb) = Split(b);
            shell.CommandLine.Invoke("W");
            shell.ActiveSheet!.PointerDown(PinAt(ta, pa, na));
            shell.ActiveSheet!.PointerDown(PinAt(tb, pb, nb));
            if (shell.CommandLine.ActivePrompt?.Contains("already has wire", StringComparison.Ordinal) == true)
            {
                // The sample has two wires on A1.BAT.1 and on F1.P.2: allow them, as the user would.
                shell.CommandLine.InputText = "A";
                shell.CommandLine.SubmitCommand.Execute(null);
            }

            shell.ActiveSheet!.Cancel();
        }

        // Sheet 1: supply, fuse, relay and switch.
        shell.OpenSheet(sheet1);
        Place("G1", 40, 150);
        Place("A1", 40, 80);
        Place("F1", 110, 150);
        Place("K1 contact", 190, 150);
        Place("K1 coil", 190, 80);
        Place("X10", 260, 150);
        Place("S1", 320, 80);
        Place("GP1", 190, 30);
        Wire("G1.POS.1", "A1.BAT.1");
        Wire("A1.BAT.1", "F1.P.1");
        Wire("F1.P.2", "K1.P.30");
        Wire("F1.P.2", "X10.M.1");
        Wire("X10.F.1", "S1.X1.1");
        Wire("S1.X1.2", "X10.F.2");
        Wire("X10.M.2", "K1.P.86");
        Wire("K1.P.85", "GP1.P.1");

        // K1.87 leaves sheet 1 for the splice drawn on sheet 2.
        shell.CommandLine.Invoke("W");
        shell.ActiveSheet!.PointerDown(PinAt("K1", "P", "87"));
        shell.ActiveSheet!.PointerMove(new Point2(380, 150));
        shell.CommandLine.Invoke("O SP1.P.1");
        shell.ActiveSheet!.Cancel();

        var document = shell.Session.Store!.Current;
        var k87 = new PinRef(document.Devices.Values.Single(d => d.Tag == "K1").Id, "P", "87");
        var wire9 = document.Wires.Values.Single(w => w.A == k87 || w.B == k87).Id;
        var drawn9 = shell.ActiveSheet!.Scene.Items.OfType<WireRenderItem>().Single(i => i.Owner == RenderOwner.Of(wire9)).Points;
        shell.CommandLine.Invoke("L HEADLAMP");
        shell.ActiveSheet!.PointerDown(new Point2((drawn9[0].X + drawn9[1].X) / 2, (drawn9[0].Y + drawn9[1].Y) / 2));
        shell.CommandLine.Invoke("T Relay K1 and fuse F1 sit in fuse box A1.");
        shell.ActiveSheet!.PointerDown(new Point2(20, 20));

        // Sheet 2: splice, lamps and ground.
        shell.OpenSheet(sheet2);
        Place("SP1", 80, 150);
        Place("E1", 200, 200);
        Place("E2", 200, 100);
        Place("GP1", 320, 200); // each further ground symbol is a new pin: GP1.P.2
        Place("GP1", 320, 100); // GP1.P.3
        Wire("SP1.P.2", "E1.X1.1");
        Wire("SP1.P.3", "E2.X1.1");
        Wire("E1.X1.2", "GP1.P.2");
        Wire("E2.X1.2", "GP1.P.3");

        // Back on sheet 1: the battery's own ground symbol, GP1.P.4.
        shell.OpenSheet(sheet1);
        Place("GP1", 40, 200);
        Wire("G1.NEG.1", "GP1.P.4");

        await shell.Session.SaveProjectCommand.ExecuteAsync(null);
        var built = ProjectStorage.Load(folder).Document;
        var sample = ProjectStorage.Load(Path.Combine(RepoRoot(), "samples", "headlamp.dcad")).Document;

        Assert.Equal(DevicesOf(sample), DevicesOf(built));
        Assert.Equal(WiresOf(sample), WiresOf(built));
        Assert.Equal(NetsOf(sample), NetsOf(built));
        Assert.Equal(2, built.Sheets.Count);
        var label = Assert.Single(built.Sheets.Values.SelectMany(s => s.Labels.Values));
        Assert.Equal("HEADLAMP", label.SignalName);
        Assert.Equal(wire9, label.AttachedWireId);
        Assert.Single(built.Sheets.Values.SelectMany(s => s.Texts.Values));
    }

    private static (string Tag, string Port, string Pin) Split(string text)
    {
        var parts = text.Split('.');
        return (parts[0], parts[1], parts[2]);
    }

    private static string Label(ProjectDocument document, PinRef pin) => $"{document.Devices[pin.Device].Tag}.{pin.Port}.{pin.Pin}";

    private static List<string> DevicesOf(ProjectDocument document) =>
        document.Devices.Values
            .Select(d => $"{d.Tag}|{d.PartId}|{d.Description}|{(d.ParentId is { } p ? document.Devices[p].Tag : "")}|{d.DynamicPinCount}")
            .Order(StringComparer.Ordinal)
            .ToList();

    private static List<string> WiresOf(ProjectDocument document) =>
        document.Wires.Values
            .Select(w => string.Join(" - ", new[] { Label(document, w.A), Label(document, w.B) }.Order(StringComparer.Ordinal)))
            .Order(StringComparer.Ordinal)
            .ToList();

    private static List<string> NetsOf(ProjectDocument document) =>
        NetBuilder.Build(document, InMemoryPartCatalog.Empty).All
            .Select(n => string.Join(", ", n.Members.Select(m => Label(document, m)).Order(StringComparer.Ordinal)))
            .Order(StringComparer.Ordinal)
            .ToList();
}
