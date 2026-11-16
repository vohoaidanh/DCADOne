// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Dcad.Modules.Schematic.Settings;

/// <summary>One row of a settings page (DP-G2): what it is called and whether it can be changed now.</summary>
public abstract class SettingRow(string label) : ObservableObject
{
    public string Label { get; } = label;

    /// <summary>False when the row edits the open project and none is open (ST-05).</summary>
    public bool IsEnabled { get; init; } = true;

    /// <summary>A short line under the row ("applies at restart"); null for none.</summary>
    public string? Note { get; init; }

    public bool HasNote => Note is not null;
}

/// <summary>An on / off setting.</summary>
public sealed class CheckRow(string label, Func<bool> get, Action<bool> set) : SettingRow(label)
{
    public bool Value
    {
        get => get();
        set
        {
            if (get() != value)
            {
                set(value);
                OnPropertyChanged();
            }
        }
    }
}

/// <summary>A setting with a few named options (a drop-down).</summary>
public sealed class ChoiceRow(string label, IReadOnlyList<string> options, Func<int> get, Action<int> set) : SettingRow(label)
{
    public IReadOnlyList<string> Options { get; } = options;

    public int SelectedIndex
    {
        get => get();
        set
        {
            if (value >= 0 && value < Options.Count && get() != value)
            {
                set(value);
                OnPropertyChanged();
            }
        }
    }
}

/// <summary>A whole number in a range.</summary>
public sealed class NumberRow(string label, int minimum, int maximum, int increment, Func<int> get, Action<int> set) : SettingRow(label)
{
    public int Minimum { get; } = minimum;

    public int Maximum { get; } = maximum;

    public int Increment { get; } = increment;

    public decimal? Value
    {
        get => get();
        set
        {
            if (value is { } number && (int)number != get())
            {
                set((int)Math.Clamp(number, Minimum, Maximum));
                OnPropertyChanged();
            }
        }
    }
}

/// <summary>A button that opens what the setting lives in (Project settings…).</summary>
public sealed class ButtonRow(string label, Action run) : SettingRow(label)
{
    public ICommand Run { get; } = new RelayCommand(run);
}

/// <summary>A settings page as rows, drawn by <see cref="SettingsFormView"/>.</summary>
public sealed class SettingsForm(IReadOnlyList<SettingRow> rows)
{
    public IReadOnlyList<SettingRow> Rows { get; } = rows;

    /// <summary>The row called <paramref name="label"/> (tests).</summary>
    public T Row<T>(string label)
        where T : SettingRow => Rows.OfType<T>().Single(r => r.Label == label);
}
