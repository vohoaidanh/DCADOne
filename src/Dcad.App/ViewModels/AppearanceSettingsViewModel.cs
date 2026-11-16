// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.App.Localization;
using Dcad.App.Settings;

namespace Dcad.App.ViewModels;

/// <summary>
/// ST-02 Appearance (DP-G2), the shell's settings: theme, interface size, the grid shown and the prompt near the cursor
/// (D-105: what the shell draws is on the shell's pages). Every value goes through the shell, so it applies at once
/// and is saved with the rest of its state.
/// </summary>
public sealed partial class AppearanceSettingsViewModel(MainWindowViewModel shell) : ObservableObject
{
    public const string PageId = "dcad.appearance";

    private static readonly AppTheme[] ThemeOrder = [AppTheme.System, AppTheme.Light, AppTheme.Dark];

    public IReadOnlyList<string> Themes { get; } = [Strings.MenuViewThemeSystem, Strings.MenuViewThemeLight, Strings.MenuViewThemeDark];

    /// <summary>90 to 150 % in steps of 10.</summary>
    public IReadOnlyList<string> Scales { get; } = [.. Enumerable.Range(0, 7).Select(i => $"{90 + (i * 10)} %")];

    public int ThemeIndex
    {
        get => Array.IndexOf(ThemeOrder, shell.Theme);
        set
        {
            if (value >= 0 && value < ThemeOrder.Length && ThemeOrder[value] != shell.Theme)
            {
                shell.Theme = ThemeOrder[value];
                OnPropertyChanged();
            }
        }
    }

    public int ScaleIndex
    {
        get => (shell.UiScale - 90) / 10;
        set
        {
            if (value >= 0 && value < Scales.Count && 90 + (value * 10) != shell.UiScale)
            {
                shell.UiScale = 90 + (value * 10);
                OnPropertyChanged();
            }
        }
    }

    public bool ShowGrid
    {
        get => shell.IsGridVisible;
        set
        {
            if (shell.IsGridVisible != value)
            {
                shell.IsGridVisible = value;
                OnPropertyChanged();
            }
        }
    }

    public bool PromptNearCursor
    {
        get => shell.PromptNearCursor;
        set
        {
            if (shell.PromptNearCursor != value)
            {
                shell.PromptNearCursor = value;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>Reset this page: the defaults of <see cref="AppSettings"/>.</summary>
    public static void Reset(MainWindowViewModel shell)
    {
        ArgumentNullException.ThrowIfNull(shell);
        var defaults = new AppSettings();
        shell.Theme = defaults.Theme;
        shell.UiScale = defaults.UiScale;
        shell.IsGridVisible = defaults.ShowGrid;
        shell.PromptNearCursor = defaults.PromptNearCursor;
    }
}
