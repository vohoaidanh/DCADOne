// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Dcad.App.Localization;
using Dcad.App.Services;
using Dcad.Core;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Model;
using Dcad.IO.Project;

namespace Dcad.App.Tests;

/// <summary>CR-57: what nothing else caught does not end the application, loses no work and leaves a trace.</summary>
[Collection(nameof(AppLanguage))]
public sealed class CrashGuardTests
{
    [AvaloniaFact]
    public void AClick_AndATaskNobodyWaitedFor_ThatThrow_AreSaid_WrittenDown_AndTheWorkIsAutosaved()
    {
        using var app = new WholeAppRun("en", "crash");
        app.NewProjectFolder = Path.Combine(app.Folder, "Work.dcad");
        WholeAppRun.Wait(app.Shell.Session.NewProjectCommand.ExecuteAsync(null));
        Assert.True(app.Shell.Session.Store!.Execute(new AddDevice(new Device { Id = DeviceId.New(), Tag = "X9" })).Succeeded);
        var guard = new CrashGuard(Path.Combine(app.Folder, "logs", "errors.log"));
        guard.Watch(app.Shell);
        void Caught(object sender, DispatcherUnhandledExceptionEventArgs e) => e.Handled = guard.Handle(e.Exception);
        Dispatcher.UIThread.UnhandledException += Caught;
        try
        {
            var button = new Button();
            button.Click += (_, _) => throw new InvalidOperationException("the button broke");
            Dispatcher.UIThread.Post(() => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)));
            WholeAppRun.Settle();
            BackgroundTask.Run(Later());
            WholeAppRun.Wait(Task.Delay(50));
            WholeAppRun.Wait(app.Shell.Session.WaitForWritesAsync());
            WholeAppRun.Settle();
        }
        finally
        {
            Dispatcher.UIThread.UnhandledException -= Caught;
        }

        var said = app.Shell.CommandLine.Log.Lines.Where(l => l.IsError).Select(l => string.Concat(l.Parts.Select(p => p.Text))).ToList();
        Assert.Contains(said, l => l.Contains("the button broke", StringComparison.Ordinal) && l.Contains(Strings.CrashSaved, StringComparison.Ordinal) && l.Contains(guard.LogPath, StringComparison.Ordinal));
        Assert.Contains(said, l => l.Contains("the task broke", StringComparison.Ordinal));
        var log = File.ReadAllText(guard.LogPath);
        Assert.Contains("the button broke", log, StringComparison.Ordinal);
        Assert.Contains(nameof(Later), log, StringComparison.Ordinal); // with where it came from
        Assert.Contains(AutosaveStore.TryLoad(app.NewProjectFolder)!.Document.Devices.Values, d => d.Tag == "X9");
        app.Run("DEVICES"); // and it goes on
        Assert.Equal("schematic.devices", app.Shell.Host.ActiveDocument?.Kind);

        static async Task Later()
        {
            await Task.Yield();
            throw new InvalidOperationException("the task broke");
        }
    }

    [AvaloniaFact]
    public void TheSameFailureOverAndOver_IsSaidOnce_AndTheLogStaysSmall()
    {
        using var app = new WholeAppRun("en", "crash again");
        var guard = new CrashGuard(Path.Combine(app.Folder, "logs", "errors.log"));
        guard.Watch(app.Shell);
        var before = app.Shell.CommandLine.Log.Lines.Count;
        var failure = new InvalidOperationException("on every movement");
        for (var i = 0; i < 50; i++)
        {
            Assert.True(guard.Handle(failure));
        }

        WholeAppRun.Settle();
        Assert.Equal(before + 1, app.Shell.CommandLine.Log.Lines.Count);
        File.WriteAllText(guard.LogPath, new string('x', (int)CrashGuard.MostBytes + 1));
        Assert.True(guard.Handle(new InvalidOperationException("another")));
        Assert.True(new FileInfo(guard.LogPath).Length < 100_000);
        Assert.True(File.Exists(guard.LogPath + ".old"));
    }

    [Fact]
    public void WhatCannotBeGoneOnFrom_EndsTheApplication_AndIsWrittenDown()
    {
        var folder = Directory.CreateTempSubdirectory("dcad-crash").FullName;
        var guard = new CrashGuard(Path.Combine(folder, "errors.log"));
        Assert.False(guard.Handle(new InvalidOperationException("no window yet")));
        Assert.Contains("no window yet", File.ReadAllText(guard.LogPath), StringComparison.Ordinal);
        new CrashGuard(Path.Combine(folder, "errors.log", "not a folder", "x.log")).End(null); // a log that cannot be written is no failure of its own
    }
}
