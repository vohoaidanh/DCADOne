// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;
using System.Text;
using Avalonia.Threading;
using Dcad.App.Localization;
using Dcad.App.ViewModels;
using Dcad.Core;
using Dcad.Sdk.Ui;

namespace Dcad.App.Services;

/// <summary>
/// CR-57: the last barrier. What nothing else caught - a click, a binding, a task nobody waited for - would end the application and take the
/// unsaved work with it. Here it is written to a log, the work is autosaved, the user is told, and the application goes on. The document is
/// immutable and changes by whole commands, so what is on the screen afterwards is a state that was valid.
/// </summary>
/// <param name="log">The log file; its folder is made when needed.</param>
[SuppressMessage("Design", "CA1031", Justification = "The barrier itself must not throw.")]
public sealed class CrashGuard(string log, TimeProvider? timeProvider = null)
{
    /// <summary>A log that grew past this is put aside, one old one is kept.</summary>
    public const long MostBytes = 1_000_000;

    /// <summary>The same failure again within this time (one that comes with every movement of the mouse) is not said or written again.</summary>
    public static readonly TimeSpan Quiet = TimeSpan.FromSeconds(10);

    private readonly TimeProvider _time = timeProvider ?? TimeProvider.System;
    private readonly Lock _gate = new();
    private readonly Dictionary<string, DateTimeOffset> _said = new(StringComparer.Ordinal);
    private MainWindowViewModel? _shell;

    public string LogPath { get; } = log;

    /// <summary>Beside the settings: <c>…/dcad/logs/errors.log</c>.</summary>
    public static string DefaultLogPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "dcad", "logs", "errors.log");

    /// <summary>From here on nothing on the window's thread ends the application, and what is thrown elsewhere is at least written down.</summary>
    public void Attach(Dispatcher dispatcher)
    {
        ArgumentNullException.ThrowIfNull(dispatcher);
        dispatcher.UnhandledException += (_, e) => e.Handled = Handle(e.Exception);
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            e.SetObserved();
            Write("task", e.Exception);
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) => End(e.ExceptionObject as Exception);
    }

    /// <summary>Whose work is saved and who tells the user; until then a failure is only written down.</summary>
    public void Watch(MainWindowViewModel shell) => _shell = shell;

    /// <summary>What to do with an exception that came up to the window's thread. True: the application goes on.</summary>
    public bool Handle(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        if (exception is OutOfMemoryException or AccessViolationException || _shell is not { } shell)
        {
            End(exception); // the process itself is not sound, or there is no window yet to go on with
            return false;
        }

        if (!IsNew(exception))
        {
            return true;
        }

        Write("window", exception);
        BackgroundTask.Run(SaveAndSayAsync(shell, exception.Message));
        return true;
    }

    private async Task SaveAndSayAsync(MainWindowViewModel shell, string message)
    {
        try
        {
            var saved = await shell.Session.AutosaveAsync().ConfigureAwait(true); // reports its own failure; nothing to do when nothing is unsaved
            shell.CommandLine.ReportFromApp(Strings.Format(Strings.CrashCaught, message, saved ? Strings.CrashSaved : string.Empty, LogPath).Replace("  ", " ", StringComparison.Ordinal), MessageSeverity.Error);
        }
        catch (Exception ex)
        {
            Write("saying it", ex);
        }
    }

    /// <summary>The process ends: written down, and the work saved while there is time.</summary>
    public void End(Exception? exception)
    {
        Write("the end", exception);
        try
        {
            if (_shell is { } shell)
            {
                Task.Run(shell.Session.AutosaveAsync).Wait(TimeSpan.FromSeconds(5)); // on no context, so nothing waits for the thread that is ending
            }
        }
        catch (Exception ex)
        {
            Write("autosave", ex);
        }
    }

    private bool IsNew(Exception exception)
    {
        var key = exception.GetType().FullName + exception.Message + exception.StackTrace;
        var now = _time.GetUtcNow();
        lock (_gate)
        {
            var again = _said.TryGetValue(key, out var last) && now - last < Quiet;
            if (_said.Count > 100)
            {
                _said.Clear();
            }

            _said[key] = now; // counted from the last time, so a failure that goes on is said once
            return !again;
        }
    }

    private void Write(string where, Exception? exception)
    {
        lock (_gate)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
                if (File.Exists(LogPath) && new FileInfo(LogPath).Length > MostBytes)
                {
                    File.Move(LogPath, LogPath + ".old", overwrite: true);
                }

                var version = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
                File.AppendAllText(
                    LogPath,
                    string.Create(CultureInfo.InvariantCulture, $"{_time.GetLocalNow():yyyy-MM-dd HH:mm:ss zzz}  {where}  dcad {version}  {Environment.OSVersion}\n{exception}\n\n"),
                    Encoding.UTF8);
            }
            catch (Exception)
            {
                // a disk that is full or a folder that is closed: there is nowhere left to say it
            }
        }
    }
}
