// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using System.Text;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Dcad.App.Localization;

namespace Dcad.App.Views;

/// <summary>Replace / Cancel prompt before New Project or Save As writes into a folder that already holds a project,
/// shown by <see cref="Services.AvaloniaProjectDialogService"/>. Closes with true only for Replace.</summary>
public sealed partial class ReplaceProjectDialog : Window
{
    private static readonly CompositeFormat MessageFormat = CompositeFormat.Parse(Strings.ReplaceProjectMessage);

    public ReplaceProjectDialog()
        : this(string.Empty, string.Empty)
    {
    }

    public ReplaceProjectDialog(string folder, string projectName)
    {
        InitializeComponent();
        Message.Text = string.Format(CultureInfo.CurrentCulture, MessageFormat, folder, projectName);
    }

    private void OnReplace(object? sender, RoutedEventArgs e) => Close(true);

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(false);
}
