// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Diagnostics;
using Dcad.App.Services;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Core;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Model;
using Dcad.IO.Project;

namespace Dcad.App.Tests;

/// <summary>
/// M5-T12: autosave to <c>.autosave/</c>, crash recovery, undo limit (docs/07-ui-ux.md section 9). Done-when: a
/// killed process's autosaved state is restored - <see cref="AKilledProcess_LeavesAnAutosave_ThatTheNextSessionRecovers"/>
/// runs a real child process that edits, autosaves and is killed.
/// </summary>
public sealed class AutosaveRecoveryTests
{
    private const string KillFolderVariable = "DCAD_AUTOSAVE_KILL_TEST_FOLDER";

    private sealed class Dialogs(string folder, RecoveryChoice recovery = RecoveryChoice.Recover) : IProjectDialogService
    {
        public int RecoveryPrompts { get; private set; }

        public UnsavedChangesChoice UnsavedChoice { get; set; } = UnsavedChangesChoice.Discard;

        public string? OpenFolder { get; set; }

        public Task<string?> PickNewProjectFolderAsync() => Task.FromResult<string?>(folder);

        public Task<string?> PickOpenFolderAsync() => Task.FromResult(OpenFolder);

        public Task<string?> PickSaveAsFolderAsync() => Task.FromResult<string?>(null);

        public Task<UnsavedChangesChoice> ConfirmUnsavedChangesAsync() => Task.FromResult(UnsavedChoice);

        public Task<RecoveryChoice> ConfirmRecoveryAsync(string projectName, DateTimeOffset savedAt)
        {
            RecoveryPrompts++;
            return Task.FromResult(recovery);
        }
    }

    /// <summary>A clock whose timers fire only when told to.</summary>
    private sealed class ManualTimers : TimeProvider
    {
        private readonly List<(TimerCallback Callback, object? State)> _timers = [];
        private readonly List<TimeSpan> _periods = [];

        public IReadOnlyList<TimeSpan> Periods => _periods;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            _timers.Add((callback, state));
            _periods.Add(period);
            return new NoTimer();
        }

        public void FireAll()
        {
            foreach (var (callback, state) in _timers)
            {
                callback(state);
            }
        }

        private sealed class NoTimer : ITimer
        {
            public bool Change(TimeSpan dueTime, TimeSpan period) => true;

            public void Dispose()
            {
            }

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }

    private static string NewRoot() => Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString("N"));

    private static AppSettingsStore Settings(string root, AppSettings? settings = null)
    {
        var store = new AppSettingsStore(Path.Combine(root, "settings", "settings.json"));
        if (settings is not null)
        {
            store.Save(settings);
        }

        return store;
    }

    private static ProjectSessionViewModel NewSession(string root, IProjectDialogService dialogs, TimeProvider? time = null, AppSettings? settings = null) =>
        new(dialogs, Settings(root, settings), time, TestParts.Catalog);

    private static void AddLamp(ProjectSessionViewModel session, string tag) =>
        Assert.True(session.Store!.Execute(new AddDevice(new Device { Id = DeviceId.New(), Tag = tag, Parts = DeviceParts.Only(TestParts.Lamp.Id) })).Succeeded);

    [Fact]
    public async Task AKilledProcess_LeavesAnAutosave_ThatTheNextSessionRecovers()
    {
        var root = NewRoot();
        var project = Path.Combine(root, "Killed.dcad");

        // The child: this same test assembly, running only ChildProcess_EditsAutosavesAndIsKilled.
        var assembly = typeof(AutosaveRecoveryTests).Assembly.Location;
        var host = Environment.ProcessPath!;
        var runsUnderDotnet = Path.GetFileNameWithoutExtension(host).Equals("dotnet", StringComparison.OrdinalIgnoreCase);
        var start = new ProcessStartInfo(host) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        if (runsUnderDotnet)
        {
            start.ArgumentList.Add(assembly);
        }

        // Run directly (not under the testing platform), the test executable takes xUnit's own filters.
        start.ArgumentList.Add("-method");
        start.ArgumentList.Add($"{typeof(AutosaveRecoveryTests).FullName}.{nameof(ChildProcess_EditsAutosavesAndIsKilled)}");
        start.Environment[KillFolderVariable] = root;
        using var child = Process.Start(start)!;
        var output = child.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        var errors = child.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        Assert.True(child.WaitForExit(TimeSpan.FromMinutes(2)), "child did not finish");
        Assert.True(File.Exists(Path.Combine(root, "edited")), $"child never reached the kill: {await output}{await errors}");
        Assert.NotEqual(0, child.ExitCode); // killed, not a clean test run

        // On disk: the project as created (no devices); the edits live only in the autosave.
        Assert.Empty(ProjectStorage.Load(project).Document.Devices);

        var dialogs = new Dialogs(project);
        var session = NewSession(root, dialogs);
        Assert.True(await session.RecoverAfterCrashAsync());

        Assert.Equal(1, dialogs.RecoveryPrompts);
        Assert.Equal(project, session.ProjectFolder);
        Assert.Equal(["E1", "E2"], session.Store!.Current.Devices.Values.Select(d => d.Tag).Order(StringComparer.Ordinal));
        Assert.True(session.IsDirty); // recovered, not saved: the user decides

        await session.SaveProjectCommand.ExecuteAsync(null);
        Assert.Equal(2, ProjectStorage.Load(project).Document.Devices.Count);
        Assert.Null(AutosaveStore.TryLoad(project)); // saved: nothing left to recover
        Assert.False(await NewSession(root, new Dialogs(project)).RecoverAfterCrashAsync());
    }

    /// <summary>The child half of the kill test; does nothing in a normal test run.</summary>
    [Fact]
    public async Task ChildProcess_EditsAutosavesAndIsKilled()
    {
        if (Environment.GetEnvironmentVariable(KillFolderVariable) is not { Length: > 0 } root)
        {
            return;
        }

        var session = NewSession(root, new Dialogs(Path.Combine(root, "Killed.dcad")));
        await session.NewProjectCommand.ExecuteAsync(null);
        AddLamp(session, "E1");
        AddLamp(session, "E2");
        Assert.True(await session.AutosaveAsync());
        await File.WriteAllTextAsync(Path.Combine(root, "edited"), "ok", TestContext.Current.CancellationToken);

        Process.GetCurrentProcess().Kill(); // no save, no discard, no cleanup
    }

    [Fact]
    public async Task TheTimer_AutosavesUnsavedChanges_OnlyWhenThereIsSomethingNew()
    {
        var root = NewRoot();
        var project = Path.Combine(root, "P.dcad");
        var time = new ManualTimers();

        // Without a synchronization context the timer autosaves directly (in the app it posts to the UI thread).
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        ProjectSessionViewModel session;
        try
        {
            session = NewSession(root, new Dialogs(project), time, new AppSettings { AutosaveMinutes = 3 });
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }

        Assert.Equal([TimeSpan.FromMinutes(3)], time.Periods);
        await session.NewProjectCommand.ExecuteAsync(null);
        Assert.False(await session.AutosaveAsync()); // clean: nothing to autosave

        AddLamp(session, "E1");
        time.FireAll();
        await session.WaitForWritesAsync();

        Assert.Single(AutosaveStore.TryLoad(project)!.Document.Devices);
        Assert.False(await session.AutosaveAsync()); // same state: not written again
    }

    [Fact]
    public void AutosaveOff_CreatesNoTimer()
    {
        var time = new ManualTimers();
        var session = NewSession(NewRoot(), new Dialogs(NewRoot()), time, new AppSettings { AutosaveMinutes = 0 });

        Assert.Empty(time.Periods);
        Assert.Equal(Timeout.InfiniteTimeSpan, session.AutosaveInterval);
    }

    [Fact]
    public async Task SavingOrDiscarding_RemovesTheAutosave()
    {
        var root = NewRoot();
        var project = Path.Combine(root, "P.dcad");
        var dialogs = new Dialogs(project);
        var session = NewSession(root, dialogs);
        await session.NewProjectCommand.ExecuteAsync(null);
        AddLamp(session, "E1");
        await session.AutosaveAsync();
        Assert.NotNull(AutosaveStore.TryLoad(project));

        await session.SaveProjectCommand.ExecuteAsync(null);
        Assert.Null(AutosaveStore.TryLoad(project));

        AddLamp(session, "E2");
        await session.AutosaveAsync();
        dialogs.UnsavedChoice = UnsavedChangesChoice.Discard;
        Assert.True(await session.ResolveUnsavedChangesAsync()); // e.g. closing the app, discarding
        Assert.Null(AutosaveStore.TryLoad(project));
    }

    [Fact]
    public async Task OpeningAProjectWithAnAutosave_OffersIt_AndDiscardDeletesIt()
    {
        var root = NewRoot();
        var project = Path.Combine(root, "P.dcad");
        var first = NewSession(root, new Dialogs(project));
        await first.NewProjectCommand.ExecuteAsync(null);
        AddLamp(first, "E1");
        await first.AutosaveAsync(); // then "crash": first is abandoned

        var discarding = new Dialogs(project, RecoveryChoice.Discard) { OpenFolder = project };
        var second = NewSession(Path.Combine(root, "other"), discarding);
        await second.OpenProjectCommand.ExecuteAsync(null);

        Assert.Equal(1, discarding.RecoveryPrompts);
        Assert.Empty(second.Store!.Current.Devices);
        Assert.False(second.IsDirty);
        Assert.Null(AutosaveStore.TryLoad(project));
    }

    [Fact]
    public async Task OpeningAProjectWithAnAutosave_Recover_OpensItAsUnsavedChanges()
    {
        var root = NewRoot();
        var project = Path.Combine(root, "P.dcad");
        var first = NewSession(root, new Dialogs(project));
        await first.NewProjectCommand.ExecuteAsync(null);
        AddLamp(first, "E1");
        await first.AutosaveAsync();

        var recovering = new Dialogs(project) { OpenFolder = project };
        var second = NewSession(Path.Combine(root, "other"), recovering);
        await second.OpenProjectCommand.ExecuteAsync(null);

        Assert.Equal("E1", Assert.Single(second.Store!.Current.Devices.Values).Tag);
        Assert.True(second.IsDirty);
        Assert.Empty(ProjectStorage.Load(project).Document.Devices);
    }

    [Fact]
    public async Task TheUndoLimitSetting_CapsTheUndoHistory()
    {
        var root = NewRoot();
        var session = NewSession(root, new Dialogs(Path.Combine(root, "P.dcad")), settings: new AppSettings { UndoLimit = 2 });
        await session.NewProjectCommand.ExecuteAsync(null);
        AddLamp(session, "E1");
        AddLamp(session, "E2");
        AddLamp(session, "E3");

        Assert.Equal(2, session.Store!.UndoLimit);
        Assert.True(session.Store.Undo());
        Assert.True(session.Store.Undo());
        Assert.False(session.Store.Undo());
        Assert.Equal("E1", Assert.Single(session.Store.Current.Devices.Values).Tag);
    }
}
