// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Controls;
using Dcad.App.Settings;

namespace Dcad.App.Services;

/// <summary>
/// Remembers a dialog's size and position (docs/ui SH-20) in <see cref="AppSettings.Dialogs"/>, per dialog type. Only a
/// resizable dialog laid out by hand is remembered: a message box sized to its text keeps opening centred on its owner.
/// A remembered position no screen shows any more (a monitor unplugged) is not used - the dialog opens centred.
/// </summary>
public static class DialogPlacement
{
    /// <summary>How much of the dialog's top-left corner (screen pixels) must be on one screen for its position to be reused.</summary>
    private const int TitleBarSpan = 32;

    /// <summary>Applies the remembered bounds to <paramref name="dialog"/> before it is shown, and saves its bounds when
    /// it closes.</summary>
    public static void Remember(Window dialog, AppSettingsStore settingsStore)
    {
        ArgumentNullException.ThrowIfNull(dialog);
        ArgumentNullException.ThrowIfNull(settingsStore);
        if (!dialog.CanResize || dialog.SizeToContent != SizeToContent.Manual)
        {
            return;
        }

        var key = dialog.GetType().FullName ?? dialog.GetType().Name;
        if (settingsStore.Load().Dialogs.GetValueOrDefault(key) is { } saved)
        {
            Apply(dialog, saved);
        }

        void OnClosing(object? sender, WindowClosingEventArgs e)
        {
            // A handler that cancels after this one runs again on the next close; a maximized or minimized dialog's
            // bounds are not the ones to reopen at (Windows reports a minimized window at -32000,-32000).
            if (e.Cancel || dialog.WindowState != WindowState.Normal)
            {
                return;
            }

            var size = dialog.ClientSize;
            var bounds = new DialogBounds(dialog.Position.X, dialog.Position.Y, size.Width, size.Height);
            try
            {
                var settings = settingsStore.Load();
                settingsStore.Save(settings with { Dialogs = new Dictionary<string, DialogBounds>(settings.Dialogs, StringComparer.Ordinal) { [key] = bounds } });
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A convenience only: a settings file that cannot be written must never keep the dialog open or crash.
            }
        }

        void OnClosed(object? sender, EventArgs e)
        {
            dialog.Closing -= OnClosing;
            dialog.Closed -= OnClosed;
        }

        dialog.Closing += OnClosing;
        dialog.Closed += OnClosed;
    }

    /// <summary>Applies saved bounds to a window not yet shown; a position no screen shows any more is not used.</summary>
    internal static void Apply(Window dialog, DialogBounds saved)
    {
        dialog.Width = Math.Max(saved.Width, double.IsNaN(dialog.MinWidth) ? 0 : dialog.MinWidth);
        dialog.Height = Math.Max(saved.Height, double.IsNaN(dialog.MinHeight) ? 0 : dialog.MinHeight);
        // The title bar must be on a screen to drag the dialog back: its top-left corner alone may be the last pixel of
        // a screen edge with the rest of the dialog off it.
        var topLeft = new PixelPoint(saved.X, saved.Y);
        var titleBar = new PixelPoint(saved.X + TitleBarSpan, saved.Y + TitleBarSpan);
        if (dialog.Screens.All.Any(s => s.WorkingArea.Contains(topLeft) && s.WorkingArea.Contains(titleBar)))
        {
            dialog.WindowStartupLocation = WindowStartupLocation.Manual;
            dialog.Position = topLeft;
        }
    }
}
