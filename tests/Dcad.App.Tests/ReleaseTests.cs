// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Dcad.App.Localization;
using Dcad.App.Output;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Project;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Model;
using Dcad.IO.Project;
using Dcad.Modules.Schematic;
using Dcad.Modules.Schematic.Pages;
using Dcad.Sdk.Drc;
using Dcad.Sdk.Ui;

namespace Dcad.App.Tests;

/// <summary>CR-48: releasing a revision, correcting it, and the status bar's word on it.</summary>
public sealed class ReleaseTests
{
    private static readonly DateTimeOffset Today = new(2026, 12, 19, 8, 0, 0, TimeSpan.FromHours(7));

    private static readonly DrcIssue Fault = new("X001", DrcSeverity.Error, "x", "Something is wrong");

    private static DocumentStore Project()
    {
        var store = new DocumentStore(ProjectDocument.Create("Lamp", Today), new CommandContext(TestParts.Catalog));
        var (e1, e2) = (DeviceId.New(), DeviceId.New());
        Run(store, new Core.Commands.Devices.AddDevice(new Device { Id = e1, Tag = "E1", Parts = DeviceParts.Only(TestParts.Lamp.Id) }));
        Run(store, new Core.Commands.Devices.AddDevice(new Device { Id = e2, Tag = "E2", Parts = DeviceParts.Only(TestParts.Lamp.Id) }));
        PinRef PinOf(DeviceId device) => new(device, "X1", "1");
        Run(store, new AddWire(new Wire { Id = WireId.New(), Number = "1", A = PinOf(e1), B = PinOf(e2), CsaMm2 = 1, Color = "RD" }));
        return store;
    }

    private static void Run(DocumentStore store, IDocumentCommand command) => Assert.True(store.Execute(command).Succeeded, command.Description);

    private static ReleaseViewModel Dialog(DocumentStore store, params DrcIssue[] issues) => new(store, issues, "summary", Today, (_, _) => { });

    [Fact]
    public void TheDialog_OffersTheNextRevision_AndReleasesInOneStep()
    {
        var store = Project();
        Run(store, new UpdateMeta(store.Current.Meta with { Author = "Ann" }));
        var before = store.Current;
        var vm = Dialog(store);
        Assert.Equal(("A", "2026-12-19", "Ann"), (vm.Index, vm.DateText, vm.Author));
        vm.Text = "First issue";
        var closed = false;
        vm.Closed += (_, _) => closed = true;

        vm.ReleaseCommand.Execute(null);

        Assert.True(closed);
        var revision = Assert.Single(store.Current.Revisions);
        Assert.Equal(("A", "Ann", "First issue"), (revision.Rev, revision.Author, revision.Description));
        Assert.Equal(new DateTimeOffset(2026, 12, 19, 0, 0, 0, TimeSpan.Zero), revision.Date);
        Assert.Equal(ProjectFingerprint.Of(store.Current), revision.Fingerprint);
        Assert.All(store.Current.Wires.Values, w => Assert.True(w.NumberLocked));
        store.Undo();
        Assert.Equal(before, store.Current);

        store.Redo();
        Assert.Equal(("B", "Ann"), (Dialog(store).Index, Dialog(store).Author));
    }

    [Fact]
    public void AWrongIndexOrDate_IsSaid_AndCannotBeReleased()
    {
        var store = Project();
        Run(store, new ReleaseRevision(new Revision("A", Today, "Ann", "First")));
        var vm = Dialog(store);
        Assert.Null(vm.Error);

        vm.Index = "a";
        Assert.Equal(Strings.Format(Strings.ReleaseExists, "a"), vm.Error);
        Assert.False(vm.ReleaseCommand.CanExecute(null));
        vm.Index = " ";
        Assert.Equal(Strings.ReleaseNoIndex, vm.Error);
        vm.Index = "B";
        vm.DateText = "19/12/2026";
        Assert.Equal(Strings.ReleaseBadDate, vm.Error);
        vm.DateText = "2026-12-20";
        Assert.True(vm.ReleaseCommand.CanExecute(null));
    }

    [Fact]
    public void Errors_HaveToBeAccepted_WarningsDoNot()
    {
        var store = Project();

        Assert.True(Dialog(store, Fault with { Severity = DrcSeverity.Warning }).ReleaseCommand.CanExecute(null));
        var vm = Dialog(store, Fault, Fault);
        Assert.Equal(2, vm.ErrorLines.Count);
        Assert.False(vm.ReleaseCommand.CanExecute(null));
        vm.IsAccepted = true;
        Assert.True(vm.ReleaseCommand.CanExecute(null));
    }

    [Fact]
    public async Task TheStatus_SaysWhetherTheProjectHasChangedSince()
    {
        var store = Project();
        using var watch = new RevisionWatch(TimeSpan.Zero);
        watch.Follow(store);
        Assert.Equal(string.Empty, watch.Status);

        Dialog(store).ReleaseCommand.Execute(null);
        await watch.Pending;
        Assert.Equal(Strings.Format(Strings.StatusRevision, "A"), watch.Status);

        Run(store, new UpdateMeta(store.Current.Meta with { Name = "Another" }));
        await watch.Pending;
        Assert.Equal(Strings.Format(Strings.StatusChangedSince, "A"), watch.Status);

        // Seen again when the project is opened the next day.
        using var later = new RevisionWatch(TimeSpan.Zero);
        later.Follow(new DocumentStore(ProjectFormat.Deserialize(ProjectFormat.Serialize(store.Current)).Document, store.Context));
        await later.Pending;
        Assert.True(later.HasChanged);

        store.Undo();
        await watch.Pending;
        Assert.False(watch.HasChanged);

        watch.Follow(null);
        Assert.Equal(string.Empty, watch.Status);
    }

    [Fact]
    public async Task ARevisionEnteredWithoutAFingerprint_IsNamedOnly()
    {
        var store = Project();
        Run(store, new AddRevision(new Revision("7", Today, "Ann", "By hand")));
        using var watch = new RevisionWatch(TimeSpan.Zero);

        watch.Follow(store);
        Run(store, new UpdateMeta(store.Current.Meta with { Name = "Another" }));
        await watch.Pending;

        Assert.Equal(Strings.Format(Strings.StatusRevision, "7"), watch.Status);
    }

    [Fact]
    public async Task ARowTypedOnTopOfARelease_IsNamed_AndAChangeIsSaidAgainstTheRelease()
    {
        var store = Project();
        using var watch = new RevisionWatch(TimeSpan.Zero);
        watch.Follow(store);
        Dialog(store).ReleaseCommand.Execute(null);
        Run(store, new AddRevision(new Revision("C", Today, "Ann", "By hand")));
        await watch.Pending;
        Assert.Equal(Strings.Format(Strings.StatusRevision, "C"), watch.Status);

        Run(store, new UpdateMeta(store.Current.Meta with { Name = "Another" }));
        await watch.Pending;

        Assert.Equal(Strings.Format(Strings.StatusChangedSince, "A"), watch.Status);
    }

    [Fact]
    public void AProjectNoFileCanHold_IsNotReleased_AndItIsSaid()
    {
        var store = Project();
        var orphan = TopologyId.New();
        store = new DocumentStore(store.Current with { Topologies = store.Current.Topologies.Add(orphan, new Topology { Id = orphan }) }, store.Context);
        var dialog = Dialog(store);

        dialog.ReleaseCommand.Execute(null);

        Assert.Empty(store.Current.Revisions);
        Assert.Contains(orphan.ToString(), dialog.Failure, StringComparison.Ordinal);
    }

    [Fact]
    public void ProjectProperties_WriteTheRevisionHistory_AnyRow_InOneStepWithTheRest()
    {
        var store = Project();
        Run(store, new ReleaseRevision(new Revision("A", Today, "Ann", "First") { Fingerprint = "f" }));
        Run(store, new AddRevision(new Revision("B", Today, "Ann", "Secnd")));
        var before = store.Current;

        var vm = new ProjectPropertiesViewModel(store) { Name = "Renamed" };
        Assert.Equal(["B", "A"], vm.Revisions.Select(r => r.Index)); // newest on top, as printed
        vm.Revisions[1].Text = "As sent";
        vm.Revisions[0].Text = "Second";
        vm.ApplyCommand.Execute(null);

        Assert.Equal([before.Revisions[0] with { Description = "As sent" }, before.Revisions[1] with { Description = "Second" }], store.Current.Revisions); // time of day and fingerprint too
        Assert.Equal("Renamed", store.Current.Meta.Name);
        store.Undo();
        Assert.Equal(before, store.Current);

        vm = new ProjectPropertiesViewModel(store);
        vm.RemoveRevisionCommand.Execute(vm.Revisions[0]);
        vm.ApplyCommand.Execute(null);
        Assert.Equal(["A"], store.Current.Revisions.Select(r => r.Rev));
    }

    [Fact]
    public void ANewRowOfTheHistory_HasTheNextIndex_Today_AndTheAuthor_AndAMistakeIsSaid()
    {
        var store = Project();
        Run(store, new UpdateMeta(store.Current.Meta with { Author = "Ann" }));
        var vm = new ProjectPropertiesViewModel(store, new Clock(Today));
        Assert.True(vm.HasNoRevisions);

        vm.AddRevisionCommand.Execute(null);
        vm.Revisions[0].Author = "Bob";
        vm.AddRevisionCommand.Execute(null);

        Assert.Equal([("B", "Bob"), ("A", "Bob")], vm.Revisions.Select(r => (r.Index, r.Author)));
        Assert.Equal(Today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), vm.Revisions[0].Date);

        vm.Revisions[0].Date = "soon";
        vm.ApplyCommand.Execute(null);
        Assert.Equal((SchematicStrings.Format(SchematicStrings.RevisionBadDate, "B"), ProjectPropertiesViewModel.HistoryPage), (vm.Error, vm.Page));
        vm.Revisions[0].Date = "2026-01-31";
        vm.Revisions[0].Index = "a";
        vm.ApplyCommand.Execute(null);
        Assert.Equal(SchematicStrings.Format(SchematicStrings.RevisionTwice, "a"), vm.Error);
        vm.Revisions[0].Index = " ";
        vm.ApplyCommand.Execute(null);
        Assert.Equal(SchematicStrings.RevisionNoIndex, vm.Error);
        Assert.Empty(store.Current.Revisions);

        vm.Revisions[0].Index = "B";
        vm.ApplyCommand.Execute(null);
        Assert.Null(vm.Error);
        Assert.Equal(["A", "B"], store.Current.Revisions.Select(r => r.Rev));
    }

    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    [AvaloniaFact]
    public void RELEASE_ChecksTheProject_ShowsTheDialog_AndTheStatusBarNamesTheRevision()
    {
        var dialogs = new Dialogs();
        var shell = new Dcad.App.ViewModels.MainWindowViewModel(
            new Dcad.App.Settings.AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")), dialogs: dialogs);
        shell.Session.Store = Project();
        Assert.Equal(string.Empty, shell.Revision.Status);

        shell.CommandLine.Invoke("RELEASE");

        var dialog = Assert.IsType<ReleaseDialog>(Assert.Single(dialogs.Shown));
        var vm = Assert.IsType<ReleaseViewModel>(dialog.DataContext);
        Assert.Equal(shell.Drc.Summary, vm.CheckText);
        vm.IsAccepted = true;
        vm.ReleaseCommand.Execute(null);
        Assert.Equal(Strings.Format(Strings.StatusRevision, "A"), shell.Revision.Status);
    }

    [AvaloniaFact]
    public void REVISIONS_OpensTheHistory_OfTheProject()
    {
        var dialogs = new Dialogs();
        var shell = new Dcad.App.ViewModels.MainWindowViewModel(
            new Dcad.App.Settings.AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")), dialogs: dialogs);
        shell.Session.Store = Project();

        shell.CommandLine.Invoke("REVISIONS");

        var dialog = Assert.IsType<ProjectPropertiesDialog>(Assert.Single(dialogs.Shown));
        Assert.Equal(ProjectPropertiesViewModel.HistoryPage, Assert.IsType<ProjectPropertiesViewModel>(dialog.DataContext).Page);
    }

    private sealed class Dialogs : Dcad.App.Services.IDialogService
    {
        public List<object> Shown { get; } = [];

        public Task ShowAsync(object dialog)
        {
            Shown.Add(dialog);
            return Task.CompletedTask;
        }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReviewArtifact_TheReleaseDialog(bool dark)
    {
        var dialog = new ReleaseDialog { DataContext = new ReleaseViewModel(Project(), [Fault with { Message = "E1.X1.2 is connected to nothing." }], "1 error(s), 2 warning(s), 0 info", Today, (_, _) => { }) { Text = "Fuse F3 changed from 10 A to 15 A" } };
        Shoot(dialog, "release", dark);
    }

    [AvaloniaFact]
    public void ReviewArtifact_TheRevisionsOfAProject()
    {
        var store = Project();
        Run(store, new ReleaseRevision(new Revision("A", Today, "Ann", "First issue")));
        Run(store, new ReleaseRevision(new Revision("B", Today, "Ann", "Lamp E2 added")));
        var dialog = new ProjectPropertiesDialog { DataContext = new ProjectPropertiesViewModel(store) { Page = ProjectPropertiesViewModel.HistoryPage } };
        Shoot(dialog, "project-revisions", dark: false);
    }

    private static void Shoot(Avalonia.Controls.Window dialog, string name, bool dark, Action? prepare = null)
    {
        var output = Environment.GetEnvironmentVariable("DCAD_UI_SCREENSHOTS") == "1"
            ? Path.Combine(Root(), "docs", "ui", "shots", "CR48")
            : Path.Combine(Path.GetTempPath(), "dcad-screenshots-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(output);
        var application = Avalonia.Application.Current!;
        application.RequestedThemeVariant = dark ? Avalonia.Styling.ThemeVariant.Dark : Avalonia.Styling.ThemeVariant.Light;
        try
        {
            dialog.Show();
            prepare?.Invoke();
            Dispatcher.UIThread.RunJobs();
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            using var frame = dialog.CaptureRenderedFrame();
            Assert.NotNull(frame);
            frame.Save(Path.Combine(output, $"{name}{(dark ? "-dark" : "")}.png"), new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
        }
        finally
        {
            dialog.Close();
            application.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Default;
        }
    }

    private static string Root()
    {
        var root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "dcad.slnx")))
        {
            root = Path.GetDirectoryName(root)!;
        }

        return root;
    }
}

file static class Visuals
{
    public static T FindDescendant<T>(this Avalonia.Visual visual)
        where T : class =>
        Avalonia.VisualTree.VisualExtensions.GetVisualDescendants(visual).OfType<T>().First();
}
