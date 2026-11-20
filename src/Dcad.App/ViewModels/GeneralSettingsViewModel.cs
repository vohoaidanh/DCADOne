// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.App.Settings;

namespace Dcad.App.ViewModels;

/// <summary>
/// The General settings page (docs/07-ui-ux.md section 9): autosave interval and undo limit. Each change is saved at
/// once (load-then-<c>with</c>, so other settings are kept); the autosave interval applies from the next start, the
/// undo limit from the next project opened.
/// </summary>
public sealed partial class GeneralSettingsViewModel : ObservableObject
{
    public const int MaxAutosaveMinutes = 120;
    public const int MaxUndoLimit = 10_000;

    private readonly AppSettingsStore _settingsStore;

    [ObservableProperty]
    private decimal? _autosaveMinutes;

    [ObservableProperty]
    private decimal? _undoLimit;

    [ObservableProperty]
    private bool _cadCommandTyping;

    [ObservableProperty]
    private bool _commandLine;

    private readonly MainWindowViewModel? _shell;

    /// <summary>ST-01: the UI languages (applied at the next start).</summary>
    public IReadOnlyList<string> Languages { get; } = [Localization.Strings.LanguageNameEnglish, Localization.Strings.LanguageNameVietnamese];

    /// <param name="shell">The shell whose language this page changes; null = the page shows no language (tests).</param>
    public GeneralSettingsViewModel(AppSettingsStore settingsStore, MainWindowViewModel? shell = null)
    {
        ArgumentNullException.ThrowIfNull(settingsStore);
        _settingsStore = settingsStore;
        _shell = shell;
        var settings = settingsStore.Load();
        _autosaveMinutes = settings.AutosaveMinutes;
        _undoLimit = settings.UndoLimit;
        _cadCommandTyping = settings.CadCommandTyping;
        _commandLine = settings.CommandLine;
    }

    /// <summary>0 English, 1 Vietnamese (ST-01).</summary>
    public int LanguageIndex
    {
        get => _shell?.Language == "vi" ? 1 : 0;
        set
        {
            if (_shell is not null && value is 0 or 1 && value != LanguageIndex)
            {
                _shell.ChooseLanguage(value == 1 ? "vi" : "en");
                OnPropertyChanged();
            }
        }
    }

    public bool HasLanguage => _shell is not null;

    /// <summary>Reset this page (SH-21): the autosave interval and undo limit back to their defaults, saved.</summary>
    public static void Reset(AppSettingsStore settingsStore)
    {
        ArgumentNullException.ThrowIfNull(settingsStore);
        var defaults = new AppSettings();
        settingsStore.Save(settingsStore.Load() with
        {
            AutosaveMinutes = defaults.AutosaveMinutes,
            UndoLimit = defaults.UndoLimit,
            CadCommandTyping = defaults.CadCommandTyping,
            CommandLine = defaults.CommandLine,
        });
    }

    partial void OnAutosaveMinutesChanged(decimal? value)
    {
        if (value is { } minutes)
        {
            var clamped = (int)Math.Clamp(minutes, 0, MaxAutosaveMinutes);
            _settingsStore.Save(_settingsStore.Load() with { AutosaveMinutes = clamped });
        }
    }

    partial void OnCadCommandTypingChanged(bool value) =>
        _settingsStore.Save(_settingsStore.Load() with { CadCommandTyping = value });

    partial void OnCommandLineChanged(bool value) =>
        _settingsStore.Save(_settingsStore.Load() with { CommandLine = value });

    partial void OnUndoLimitChanged(decimal? value)
    {
        if (value is { } steps)
        {
            var clamped = (int)Math.Clamp(steps, 1, MaxUndoLimit);
            _settingsStore.Save(_settingsStore.Load() with { UndoLimit = clamped });
        }
    }
}
