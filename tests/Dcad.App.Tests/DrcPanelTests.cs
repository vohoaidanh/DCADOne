// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Headless.XUnit;
using Dcad.App.Localization;
using Dcad.App.Parts;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Model;
using Dcad.IO.Project;

namespace Dcad.App.Tests;

/// <summary>M5-T10 done-when: DRC panel works on the sample with injected errors - run, list, click to zoom to entity.</summary>
public sealed class DrcPanelTests
{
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

    private static ProjectDocument Sample() => ProjectStorage.Load(Path.Combine(RepoRoot(), "samples", "headlamp.dcad")).Document;

    private static MainWindowViewModel NewShell() =>
        new(new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")), library: BundledLibrary.Load());

    private static DocumentStore StoreOf(ProjectDocument document) => new(document, new CommandContext(BundledLibrary.Load()));

    private static HashSet<string> Keys(DrcPanelViewModel drc) => drc.Issues.Select(i => $"{i.RuleId}|{i.Message}").ToHashSet();

    [AvaloniaFact]
    public void Drc_OnTheSampleWithInjectedErrors_ListsThem_AndClickingOneZoomsToItsWire()
    {
        var sample = Sample();
        var shell = NewShell();
        shell.Session.Store = StoreOf(sample);
        shell.Drc.Run();
        var baseline = Keys(shell.Drc);

        // Inject: a drawn wire with a color missing from the color table, and a device placed on no sheet.
        var (drawnOn, wireId) = sample.Sheets.Values.OrderBy(s => s.Number)
            .SelectMany(s => s.WireGraphics.Values.Select(g => (Sheet: s.Id, g.WireId)))
            .First();
        var wire = sample.Wires[wireId];
        var stray = new Device { Id = DeviceId.New(), Tag = "E9", Parts = sample.Devices.Values.First(d => d.Tag == "E1").Parts };
        var injected = sample with
        {
            Wires = sample.Wires.SetItem(wire.Id, wire with { Color = "ZZ" }),
            Devices = sample.Devices.SetItem(stray.Id, stray),
        };
        shell.Session.Store = StoreOf(injected);
        Assert.Empty(shell.Drc.Issues); // a new project clears the old results

        var summary = shell.Drc.Run();

        var added = shell.Drc.Issues.Where(i => !baseline.Contains($"{i.RuleId}|{i.Message}")).ToList();
        var colorIssue = Assert.Single(added, i => i.RuleId == "DATA003");
        var strayIssue = Assert.Single(added, i => i.RuleId == "DATA002");
        Assert.Contains(stray.Id.ToString(), Assert.Single(strayIssue.Issue.Subjects), StringComparison.Ordinal);
        Assert.Equal(shell.Drc.Summary, summary);
        var severities = shell.Drc.Issues.Select(i => i.Issue.Severity).ToList();
        Assert.Equal(severities.OrderByDescending(s => s), severities); // errors first

        // Click the color issue: the wire becomes the selection, its sheet opens, and the view centres on it.
        Assert.True(shell.Drc.Show(colorIssue));
        Assert.Equal([wire.Id], shell.Selection.Current.Wires);
        var editor = shell.ActiveSheet!;
        Assert.Equal(drawnOn, editor.SheetId);
        Assert.Contains(EntityRef.Of(wire.Id), editor.State.Selected);
        var wireBounds = editor.Scene.Items.Where(i => i.Owner == EntityRef.Of(wire.Id)).Select(i => i.Bounds).Aggregate((a, b) => a.Union(b));
        Assert.True(wireBounds.Contains(editor.State.Viewport.Center), $"{editor.State.Viewport.Center} not in {wireBounds}");

        // The stray device is drawn nowhere: reported, nothing else opened.
        Assert.True(shell.Drc.Show(strayIssue));
        Assert.Equal(Strings.RevealNothingDrawn, shell.CommandLine.History[^1]);
        Assert.Equal(Strings.DrcNothingToShow, shell.Drc.Notice);
        Assert.Same(editor, shell.ActiveSheet);

        // Results are derived data: any edit marks them stale.
        Assert.False(shell.Drc.IsStale);
        shell.Session.Store!.Execute(new DeleteDevice(stray.Id));
        Assert.True(shell.Drc.IsStale);
    }

    [AvaloniaFact]
    public void TheDrcCommand_RunsTheRules_AndReportsTheSummary()
    {
        var shell = NewShell();
        shell.Session.Store = StoreOf(Sample());

        shell.CommandLine.Invoke("DRC");

        Assert.NotEmpty(shell.Drc.Issues);
        Assert.Equal($"DRC: {shell.Drc.Summary}", shell.CommandLine.History[^1]);
    }

    [Fact]
    public void Targets_ReadDeviceWireAndPartSubjects_AndSkipUnknownOnes()
    {
        var sample = Sample();
        var e1 = sample.Devices.Values.Single(d => d.Tag == "E1");
        var e2 = sample.Devices.Values.Single(d => d.Tag == "E2");
        var wire = sample.Wires.Values.First();

        var targets = DrcPanelViewModel.Targets(sample,
        [
            $"device:{e1.Id}:pin:X1.1",
            $"wire:{wire.Id}",
            $"part:{DeviceParts.MainId(e2)}",
            $"network:{Guid.NewGuid()}",
            $"device:{Guid.NewGuid()}",
            "garbage",
        ]);

        Assert.Equal(new HashSet<DeviceId> { e1.Id, e2.Id }, targets.Devices);
        Assert.Equal([wire.Id], targets.Wires);
    }
}
