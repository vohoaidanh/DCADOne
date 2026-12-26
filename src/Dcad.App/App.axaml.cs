// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using Dcad.App.Services;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.App.Views;

namespace Dcad.App;

public sealed class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        // Applied before any resource lookup or window construction: a language change saved from
        // the running app (MainWindowViewModel) takes effect on the next start, per M5-T2.
        ApplyStartupCulture();

        // Independent of the UI language above: CAD coordinates/lengths typed on the command line
        // (e.g. "100,50") must parse the same way regardless of the OS region's decimal separator.
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var guard = new CrashGuard(CrashGuard.DefaultLogPath); // before the window: what fails while it is made is written down too (CR-57)
            guard.Attach(Dispatcher.UIThread);
            var shell = new MainWindowViewModel();
            guard.Watch(shell);
            desktop.MainWindow = new MainWindow { DataContext = shell };
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static void ApplyStartupCulture()
    {
        var settings = new AppSettingsStore().Load();
        try
        {
            var culture = CultureInfo.GetCultureInfo(settings.Language);
            CultureInfo.CurrentUICulture = culture;
            CultureInfo.DefaultThreadCurrentUICulture = culture;
        }
        catch (CultureNotFoundException)
        {
        }
    }
}
