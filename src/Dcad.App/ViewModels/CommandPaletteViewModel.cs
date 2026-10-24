// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.App.Localization;

namespace Dcad.App.ViewModels;

/// <summary>
/// The command palette (SH-15): Ctrl+Shift+P or the title-bar search box opens a centred list of every ribbon item
/// that works in this build and every typed command, with shortcut and tab; typing filters by words of the English
/// and Vietnamese labels (so "trang mới" finds New page in either language); Enter runs the selected entry.
/// Items of later plan steps are left out - the palette lists what can be done now.
/// </summary>
public sealed partial class CommandPaletteViewModel : ObservableObject
{
    /// <summary>Most rows shown at once.</summary>
    public const int MaxResults = 12;

    private static readonly CultureInfo English = CultureInfo.InvariantCulture;
    private static readonly CultureInfo Vietnamese = new("vi");

    private readonly List<PaletteEntry> _all = [];

    [ObservableProperty]
    private bool _isOpen;

    [ObservableProperty]
    private string _query = string.Empty;

    [ObservableProperty]
    private PaletteEntry? _selectedEntry;

    /// <param name="ribbon">The working ribbon items.</param>
    /// <param name="commandLine">Typed commands without a ribbon item.</param>
    /// <param name="views">Registered single-instance views (Devices, Wires, plugin views): label and how to open it.</param>
    public CommandPaletteViewModel(RibbonViewModel ribbon, CommandLineViewModel commandLine, IEnumerable<(string Title, System.Windows.Input.ICommand Open)>? views = null)
    {
        ArgumentNullException.ThrowIfNull(ribbon);
        ArgumentNullException.ThrowIfNull(commandLine);
        var covered = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenItems = new HashSet<(string Label, object Action)>();
        foreach (var tab in ribbon.Tabs)
        {
            foreach (var item in tab.Groups.SelectMany(g => g.Items).Where(i => i.IsAvailable))
            {
                // The same command on two tabs (Wire on Insert and Wiring, New page on Insert and Page): list it once.
                // A typed command is the same by name; anything else by the command object it runs.
                if (!seenItems.Add((item.Label, (object?)item.CommandName ?? item.Command)))
                {
                    continue;
                }

                var key = RibbonStrings.ItemKey(item.Id);
                var search = string.Join(' ', RibbonStrings.Find(key, English), RibbonStrings.Find(key, Vietnamese), item.CommandName, item.Definition.Shortcut);
                if (item.Choices.Count > 0)
                {
                    // A choice combo's own command only opens its options: list each option instead (Theme: Dark).
                    foreach (var choice in item.Choices)
                    {
                        _all.Add(new PaletteEntry($"{item.Label}: {choice.Label}", null, tab.Label, Fold($"{search} {choice.Label}"), choice.Run));
                    }

                    continue;
                }

                _all.Add(new PaletteEntry(item.Label, item.Definition.Shortcut, tab.Label, Fold(search), item.Command));
                if (item.CommandName is { } name)
                {
                    covered.Add(name);
                }
            }
        }

        foreach (var command in commandLine.Registry.VisibleCommands.Where(c => !covered.Contains(c.Name)))
        {
            var name = command.Name;
            var aliases = string.Join(", ", command.Aliases);
            _all.Add(new PaletteEntry(
                name,
                aliases.Length == 0 ? null : aliases,
                Strings.PaletteGroupCommand,
                Fold($"{name} {aliases}"),
                new RelayCommand(() => commandLine.Invoke(name))));
        }

        // Views (M5-T13 contributions) have no ribbon item of their own: the palette is how a plugin's view opens.
        foreach (var (title, open) in views ?? [])
        {
            _all.Add(new PaletteEntry(title, null, Strings.PaletteGroupView, Fold(title), open));
        }
    }

    public ObservableCollection<PaletteEntry> Results { get; } = [];

    [RelayCommand]
    private void Open()
    {
        Query = string.Empty;
        Filter();
        IsOpen = true;
    }

    [RelayCommand]
    private void Close() => IsOpen = false;

    /// <summary>Enter: runs the selected entry (closing the palette first, so a dialog it opens gets the focus).</summary>
    [RelayCommand]
    private void RunSelected()
    {
        if (SelectedEntry is not { } entry)
        {
            return;
        }

        IsOpen = false;
        if (entry.Run.CanExecute(null))
        {
            entry.Run.Execute(null);
        }
    }

    /// <summary>A click on a row.</summary>
    [RelayCommand]
    private void RunEntry(PaletteEntry entry)
    {
        SelectedEntry = entry;
        RunSelected();
    }

    /// <summary>Up / Down.</summary>
    public void Move(int delta)
    {
        if (Results.Count == 0)
        {
            return;
        }

        var index = SelectedEntry is null ? -1 : Results.IndexOf(SelectedEntry);
        SelectedEntry = Results[Math.Clamp(index + delta, 0, Results.Count - 1)];
    }

    partial void OnQueryChanged(string value) => Filter();

    partial void OnSelectedEntryChanged(PaletteEntry? oldValue, PaletteEntry? newValue)
    {
        if (oldValue is not null)
        {
            oldValue.IsSelected = false;
        }

        if (newValue is not null)
        {
            newValue.IsSelected = true;
        }
    }

    /// <summary>Every word of the query must appear in the entry's search text (labels in both languages).</summary>
    private void Filter()
    {
        var words = Fold(Query).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        Results.Clear();
        foreach (var entry in _all.Where(e => words.All(w => e.SearchText.Contains(w, StringComparison.Ordinal))).Take(MaxResults))
        {
            Results.Add(entry);
        }

        SelectedEntry = Results.FirstOrDefault();
    }

    /// <summary>Lower case, composed (NFC) form: a Vietnamese IME may send "mới" as decomposed combining marks.</summary>
    private static string Fold(string text) => text.Normalize(NormalizationForm.FormC).ToLowerInvariant();
}
