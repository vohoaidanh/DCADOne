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
using Dcad.Modules.Schematic.Devices;
using Dcad.Modules.Schematic.Pages;

namespace Dcad.App.Tests;

/// <summary>
/// P10 (ADR 0023): <c>samples/machine-24v.dcad</c> rebuilt through what a user drives only - the New device dialog, the
/// command line (NEWSHEET, PD, GROUND, W, O), symbol placing with its Tool tab, Assign part, the Devices table and pointer
/// clicks on the pages - once part-first (a device from its part, then its pieces placed) and once symbol-first (symbols
/// placed, pieces of one device added to it, the part assigned afterwards). Both must give the sample's circuit: the same
/// devices with the same parts and functions, the same 46 wires pin to pin and so the same nets. Where each piece stands
/// and each wire's look (size, colour, signal) are the sample's data, not compared.
/// </summary>
public sealed class MachineScenarioTests
{
    private sealed class FakeProjectDialogService(string folder) : IProjectDialogService
    {
        public Task<string?> PickNewProjectFolderAsync() => Task.FromResult<string?>(folder);

        public Task<string?> PickOpenFolderAsync() => Task.FromResult<string?>(null);

        public Task<string?> PickSaveAsFolderAsync() => Task.FromResult<string?>(null);

        public Task<UnsavedChangesChoice> ConfirmUnsavedChangesAsync() => Task.FromResult(UnsavedChangesChoice.Discard);
    }

    /// <summary>One placed piece of the sample, in the order the sample places them.</summary>
    private sealed record Piece(int Page, string Tag, string Function, SymbolRef Symbol, Point2 At);

    private static readonly ProjectDocument Sample =
        ProjectStorage.Load(Path.Combine(RepoRoot(), "samples", "machine-24v.dcad")).Document;

    [AvaloniaFact]
    public async Task TheMachineSample_CanBeBuiltPartFirst()
    {
        var (shell, dialogs, folder) = await NewShellAsync();
        foreach (var device in Sample.Devices.Values.Where(d => d.Tag != "GP1").OrderBy(d => d.Tag, StringComparer.Ordinal))
        {
            shell.CommandLine.Invoke($"NEWDEVICE {DeviceParts.MainId(device)}");
            var dialog = dialogs.Last!;
            Assert.Equal(DeviceParts.MainId(device), dialog.Part?.Id);
            dialog.Tag = device.Tag;
            dialog.Description = device.Description;
            dialog.CreateCommand.Execute(null);
            Assert.Null(dialog.Error);
        }

        var pages = Pages(shell);
        foreach (var piece in Pieces())
        {
            shell.OpenSheet(pages[piece.Page]);
            if (piece.Tag == "GP1")
            {
                Ground(shell, piece.At);
                continue;
            }

            shell.CommandLine.Invoke($"PD {piece.Tag} {piece.Function}");
            Click(shell.ActiveSheet!, piece.At);
            Assert.Equal(piece.Function, PlacedLast(shell).Function);
        }

        DescribeGround(shell);
        WireAll(shell, pages);
        await AssertTheSampleAsync(shell, folder, withFunctionIds: true);
    }

    [AvaloniaFact]
    public async Task TheMachineSample_CanBeBuiltSymbolFirst()
    {
        var (shell, _, folder) = await NewShellAsync();
        var pages = Pages(shell);
        var made = new Dictionary<string, DeviceId>(StringComparer.Ordinal);
        foreach (var piece in Pieces())
        {
            shell.OpenSheet(pages[piece.Page]);
            var editor = shell.ActiveSheet!;
            if (piece.Tag == "GP1")
            {
                Ground(shell, piece.At);
                continue;
            }

            Assert.True(editor.UsePlaceSymbol(piece.Symbol), $"{piece.Tag} {piece.Symbol}");
            if (made.TryGetValue(piece.Tag, out var device))
            {
                // ADR 0023 §3: same tag, same device - the click adds a function of the symbol's block to it.
                var options = editor.PlacementOptions!.Symbol!;
                options.SelectedDevice = options.DeviceChoices.Single(c => c.Adds && c.Device == device);
            }

            var before = shell.Session.Store!.Current.Devices.Keys.ToHashSet();
            Click(editor, piece.At);
            if (!made.ContainsKey(piece.Tag))
            {
                made[piece.Tag] = Assert.Single(shell.Session.Store!.Current.Devices.Keys, k => !before.Contains(k));
            }

            editor.UseSelect();
        }

        // The parts, chosen afterwards (Devices tab ▸ Assign part…, each device as Change part would pair it).
        var store = shell.Session.Store!;
        foreach (var (tag, id) in made)
        {
            var wanted = DeviceParts.MainId(Sample.Devices.Values.Single(d => d.Tag == tag))!.Value;
            Assert.True(PartResolver.TryResolve(store.Current, store.Context.Parts, wanted, out var part));
            var plan = PartAssignment.Plan(store.Current, store.Context.Parts, [id], part);
            Assert.Empty(plan.NeedChangePart);
            Assert.Null(PartAssignment.Apply(store, plan, "Assign part"));
        }

        // The tags and descriptions, typed in the Devices table (through free tags first: the drawn ones may be taken).
        var rows = shell.DeviceGrid().Rows;
        foreach (var (tag, id) in made)
        {
            rows.Single(r => r.Id == id).Tag = "Z" + tag;
        }

        foreach (var (tag, id) in made)
        {
            rows.Single(r => r.Id == id).Tag = tag;
            rows.Single(r => r.Id == id).Description = Sample.Devices.Values.Single(d => d.Tag == tag).Description;
        }

        DescribeGround(shell);
        WireAll(shell, pages);
        await AssertTheSampleAsync(shell, folder, withFunctionIds: false);
    }

    private static async Task<(MainWindowViewModel Shell, NewDeviceDialogs Dialogs, string Folder)> NewShellAsync()
    {
        var folder = Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString());
        var dialogs = new NewDeviceDialogs();
        var shell = new MainWindowViewModel(
            new AppSettingsStore(Path.Combine(folder + ".settings", "settings.json")), new FakeProjectDialogService(folder), library: BundledLibrary.Load(), dialogs: dialogs);
        await shell.Session.NewProjectCommand.ExecuteAsync(null);
        return (shell, dialogs, folder);
    }

    /// <summary>The new project's page 1 and three more (NEWSHEET), by page number.</summary>
    private static Dictionary<int, SheetId> Pages(MainWindowViewModel shell)
    {
        var pages = new Dictionary<int, SheetId> { [1] = shell.Session.Store!.Current.Sheets.Values.Single(s => s.Number == 1).Id };
        for (var n = 2; n <= Sample.Sheets.Count; n++)
        {
            shell.CommandLine.Invoke("NEWSHEET");
            pages[n] = shell.ActiveSheet!.SheetId;
        }

        return pages;
    }

    /// <summary>The sample's pieces, each with the library symbol that draws it (its own, else its block's first).</summary>
    private static IEnumerable<Piece> Pieces()
    {
        var catalog = BundledLibrary.Load();
        return Sample.Sheets.Values
            .OrderBy(s => s.Number)
            .SelectMany(s => s.Symbols.Values
                .OrderBy(p => p.Id.Value)
                .Select(p => new Piece(s.Number, Sample.Devices[p.DeviceId].Tag, p.Function!, p.Symbol ?? SymbolOf(catalog, p), p.Position)));
    }

    private static SymbolRef SymbolOf(IPartCatalog catalog, SymbolInstance placed)
    {
        Assert.True(DeviceParts.TryBody(Sample, catalog, Sample.Devices[placed.DeviceId], out var body));
        var function = PartFunctions.Of(Sample, catalog, body).Single(f => f.Id == placed.Function);
        return SymbolResolver.SymbolOf(Sample, catalog, function) ?? throw new InvalidOperationException($"No symbol draws {function.Type}.");
    }

    private static void Click(SheetEditorViewModel editor, Point2 at)
    {
        editor.PointerMove(at);
        editor.PointerDown(at);
        editor.PointerUp(at);
    }

    private static SymbolInstance PlacedLast(MainWindowViewModel shell) =>
        shell.ActiveSheet!.Sheet!.Symbols.Values.MaxBy(s => s.Id.Value)!;

    /// <summary>GP1, the chassis ground with no part: drawn again on every page, one more place each time.</summary>
    private static void Ground(MainWindowViewModel shell, Point2 at)
    {
        shell.CommandLine.Invoke("GROUND GP1");
        Click(shell.ActiveSheet!, at);
        shell.ActiveSheet!.Cancel();
    }

    private static void DescribeGround(MainWindowViewModel shell) =>
        shell.DeviceGrid().Rows.Single(r => r.Tag == "GP1").Description = Sample.Devices.Values.Single(d => d.Tag == "GP1").Description;

    /// <summary>
    /// Every wire of the sample, page by page: drawn pin to pin when both ends are on the page, else from the end that is
    /// to an off-sheet arrow with the far pin typed (O TAG.PORT.PIN). A second wire on a pin is allowed, as the sample has.
    /// </summary>
    private static void WireAll(MainWindowViewModel shell, Dictionary<int, SheetId> pages)
    {
        var left = Sample.Wires.Values.OrderBy(w => w.Id.Value).Select(w => (A: Label(Sample, w.A), B: Label(Sample, w.B))).ToList();
        foreach (var page in pages.OrderBy(p => p.Key))
        {
            shell.OpenSheet(page.Value);
            foreach (var wire in left.ToList())
            {
                var a = PinOnPage(shell, wire.A);
                var b = PinOnPage(shell, wire.B);
                if (a is null && b is null)
                {
                    continue;
                }

                shell.CommandLine.Invoke("W");
                if (a is { } from && b is { } to)
                {
                    shell.ActiveSheet!.PointerDown(from);
                    shell.ActiveSheet!.PointerDown(to);
                }
                else
                {
                    shell.ActiveSheet!.PointerDown((a ?? b)!.Value);
                    shell.ActiveSheet!.PointerMove(new Point2(400, 20 + (left.Count * 5 % 250)));
                    shell.CommandLine.Invoke("O " + (a is null ? wire.A : wire.B));
                }

                AllowSecondWire(shell);
                shell.ActiveSheet!.Cancel();
                left.Remove(wire);
            }
        }

        Assert.Empty(left);
    }

    private static void AllowSecondWire(MainWindowViewModel shell)
    {
        if (shell.CommandLine.ActivePrompt?.Contains("already has wire", StringComparison.Ordinal) == true)
        {
            shell.CommandLine.InputText = "A";
            shell.CommandLine.SubmitCommand.Execute(null);
        }
    }

    private static Point2? PinOnPage(MainWindowViewModel shell, string label)
    {
        var parts = label.Split('.');
        var editor = shell.ActiveSheet!;
        var device = shell.Session.Store!.Current.Devices.Values.Single(d => d.Tag == parts[0]).Id;
        var symbols = editor.Sheet!.Symbols.Values.Where(s => s.DeviceId == device).Select(s => EntityRef.Of(s.Id)).ToHashSet();
        return editor.Scene.Items.OfType<PinMarkerRenderItem>()
            .FirstOrDefault(m => symbols.Contains(m.Owner) && m.Pin == new LocalPinRef(parts[1], parts[2]))?.Position;
    }

    private static async Task AssertTheSampleAsync(MainWindowViewModel shell, string folder, bool withFunctionIds)
    {
        await shell.Session.SaveProjectCommand.ExecuteAsync(null);
        var built = ProjectStorage.Load(folder).Document;

        Assert.Equal(DevicesOf(Sample, withFunctionIds), DevicesOf(built, withFunctionIds));
        Assert.Equal(WiresOf(Sample), WiresOf(built));
        Assert.Equal(NetsOf(Sample), NetsOf(built));
        Assert.Equal(Sample.Sheets.Count, built.Sheets.Count);
        Assert.Equal(Sample.Sheets.Values.Sum(s => s.Symbols.Count), built.Sheets.Values.Sum(s => s.Symbols.Count));
    }

    private static string Label(ProjectDocument document, PinRef pin) => $"{document.Devices[pin.Device].Tag}.{pin.Port}.{pin.Pin}";

    /// <summary>
    /// Each device: tag, part, description and its functions - type and points; symbol-first leaves the ids of the functions
    /// to the order the pieces were drawn in, so that path compares them without their ids.
    /// </summary>
    private static List<string> DevicesOf(ProjectDocument document, bool withFunctionIds) =>
        document.Devices.Values
            .Select(d => $"{d.Tag}|{DeviceParts.MainId(d)}|{d.Description}|{string.Join(" ", d.Functions
                .Select(f => $"{(withFunctionIds ? f.Key + ":" : "")}{f.Value.Type}:{string.Join(",", f.Value.Points.Values)}")
                .Order(StringComparer.Ordinal))}")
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
}
