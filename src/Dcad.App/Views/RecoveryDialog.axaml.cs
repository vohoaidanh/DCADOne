// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Text;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Dcad.App.Localization;
using Dcad.App.Services;

namespace Dcad.App.Views;

/// <summary>Recover / Discard / Later prompt for an autosave left by a crash (M5-T12), shown by <see cref="AvaloniaProjectDialogService"/>.</summary>
public sealed partial class RecoveryDialog : Window
{
    private static readonly CompositeFormat MessageFormat = CompositeFormat.Parse(Strings.RecoveryMessage);

    public RecoveryDialog()
        : this(string.Empty, DateTimeOffset.Now)
    {
    }

    public RecoveryDialog(string projectName, DateTimeOffset savedAt)
    {
        InitializeComponent();
        MessageText.Text = string.Format(CultureInfo.CurrentCulture, MessageFormat, projectName, savedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
    }

    private void OnRecover(object? sender, RoutedEventArgs e) => Close(RecoveryChoice.Recover);

    private void OnDiscard(object? sender, RoutedEventArgs e) => Close(RecoveryChoice.Discard);

    private void OnLater(object? sender, RoutedEventArgs e) => Close(RecoveryChoice.Later);
}
