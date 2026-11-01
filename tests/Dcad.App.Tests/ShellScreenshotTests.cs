// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using Avalonia.Threading;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.App.Views;

namespace Dcad.App.Tests;

/// <summary>
/// The U2 gate's screenshots (docs/ui/PLAN.md step template 5, acceptance.md U2): the real main window rendered by Skia
/// at 1920 × 1080 and 1366 × 768, light and dark, with no project (Welcome page) and with the headlamp sample open, for
/// the owner to compare with docs/ui/shell/shell.html. <c>DCAD_UI_SCREENSHOTS=1</c> writes them to docs/ui/shots/U2/ (where
/// acceptance.md keeps the screenshots of our own app);
/// otherwise a run renders them into a temporary folder and never writes into the repository.
/// </summary>
public sealed class ShellScreenshotTests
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

        throw new InvalidOperationException("Could not find the repository root.");
    }

    private static void CopyFolder(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var file in Directory.GetFiles(from))
        {
            File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
        }

        foreach (var folder in Directory.GetDirectories(from))
        {
            CopyFolder(folder, Path.Combine(to, Path.GetFileName(folder)));
        }
    }

    [AvaloniaTheory]
    [InlineData(1920, 1080, false)]
    [InlineData(1920, 1080, true)]
    [InlineData(1366, 768, false)]
    [InlineData(1366, 768, true)]
    public void TheShell_IsCaptured_WithAndWithoutAProject(int width, int height, bool dark)
    {
        var root = RepoRoot();
        var output = Environment.GetEnvironmentVariable("DCAD_UI_SCREENSHOTS") == "1"
            ? Path.Combine(root, "docs", "ui", "shots", "U2")
            : Path.Combine(Path.GetTempPath(), "dcad-screenshots-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(output);
        var temp = Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString());
        var project = Path.Combine(temp, "headlamp.dcad");
        CopyFolder(Path.Combine(root, "samples", "headlamp.dcad"), project); // never opened from the repository itself

        var shell = new MainWindowViewModel(new AppSettingsStore(Path.Combine(temp, "settings.json")));
        var application = Avalonia.Application.Current!;
        var window = new MainWindow { DataContext = shell, Width = width, Height = height };
        var theme = dark ? "dark" : "light";
        try
        {
            (dark ? shell.SetThemeDarkCommand : shell.SetThemeLightCommand).Execute(null);
            window.Show();

            Save(window, Path.Combine(output, $"shell-welcome-{width}-{theme}.png"));

            shell.Session.OpenRecentCommand.Execute(project);
            Assert.NotNull(shell.Session.Store);
            Save(window, Path.Combine(output, $"shell-headlamp-{width}-{theme}.png"));
        }
        finally
        {
            window.Close();
            application.RequestedThemeVariant = ThemeVariant.Default; // the theme is app-wide: leave it as other tests expect
        }
    }

    private static void Save(MainWindow window, string path)
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        using var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        Assert.Equal((int)window.Width, frame.PixelSize.Width);
        frame.Save(path, new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
        Assert.True(new FileInfo(path).Length > 0);
    }
}
