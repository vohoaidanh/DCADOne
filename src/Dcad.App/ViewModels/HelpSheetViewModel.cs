// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.App.Commands;
using Dcad.App.Localization;

namespace Dcad.App.ViewModels;

/// <summary>
/// The Help sheets (SH-17, SH-HELP-02…04): Keyboard shortcuts (the global keys that work in this build plus every
/// working ribbon item with a shortcut), Command reference (the typed commands of the active workspace and the global
/// ones, with aliases) and About. A searchable overlay; Esc closes it and gives the canvas its focus back.
/// </summary>
public sealed partial class HelpSheetViewModel : ObservableObject
{
    private readonly RibbonViewModel _ribbon;
    private readonly CommandLineViewModel _commandLine;
    private readonly Func<string, string?> _workspaceTitle;
    private List<HelpRow> _all = [];

    [ObservableProperty]
    private bool _isOpen;

    [ObservableProperty]
    private string _title = string.Empty;

    [ObservableProperty]
    private string _query = string.Empty;

    [ObservableProperty]
    private bool _isAbout;

    /// <param name="workspaceTitle">The name of a registered workspace by id (a command scope), or null.</param>
    public HelpSheetViewModel(RibbonViewModel ribbon, CommandLineViewModel commandLine, Func<string, string?> workspaceTitle)
    {
        _ribbon = ribbon;
        _commandLine = commandLine;
        _workspaceTitle = workspaceTitle ?? throw new ArgumentNullException(nameof(workspaceTitle));
    }

    public ObservableCollection<HelpRow> Rows { get; } = [];

    /// <summary>"dcad 0.1.0" - the version line of the About sheet.</summary>
    public string Version { get; } =
        "dcad " + (typeof(HelpSheetViewModel).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                   ?? typeof(HelpSheetViewModel).Assembly.GetName().Version?.ToString() ?? string.Empty);

    /// <summary>Help ▸ Keyboard shortcuts (SH-HELP-02).</summary>
    [RelayCommand]
    private void ShowShortcuts() => Show(Strings.HelpShortcutsTitle, ShortcutRows(), about: false);

    /// <summary>Help ▸ Command reference (SH-HELP-03).</summary>
    [RelayCommand]
    private void ShowCommands() => Show(Strings.HelpCommandsTitle, CommandRows(), about: false);

    /// <summary>Help ▸ About DCAD One (SH-HELP-04).</summary>
    [RelayCommand]
    private void ShowAbout() => Show(Strings.HelpAboutTitle, [], about: true);

    [RelayCommand]
    private void Close() => IsOpen = false;

    partial void OnQueryChanged(string value) => Filter();

    private void Show(string title, List<HelpRow> rows, bool about)
    {
        Title = title;
        IsAbout = about;
        _all = rows;
        Query = string.Empty;
        Filter();
        IsOpen = true;
    }

    private void Filter()
    {
        var words = Query.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        Rows.Clear();
        foreach (var row in _all.Where(r => words.All(w => r.SearchText.Contains(w, StringComparison.Ordinal))))
        {
            Rows.Add(row);
        }
    }

    /// <summary>The keys of SH-17 that work in this build (others arrive with their plan step), then the working ribbon
    /// items that have a shortcut, each listed once.</summary>
    private List<HelpRow> ShortcutRows()
    {
        // A ribbon item's label (the module's), else a shell label (the File backstage's items).
        string Item(string id) => _ribbon.FindItem(id)?.Label ?? RibbonStrings.Get(id.Replace('-', '_'));
        var project = Strings.HelpGroupProject;
        var edit = Strings.HelpGroupEdit;
        var view = Strings.HelpGroupView;
        var layout = Strings.HelpGroupLayout;
        var commands = Strings.HelpGroupCommands;
        var rows = new List<HelpRow>
        {
            new(project, "Ctrl+N", Item("SH-FILE-02")),
            new(project, "Ctrl+O", Item("SH-FILE-03")),
            new(project, "Ctrl+S", Item("SH-FILE-05")),
            new(project, "Ctrl+Shift+S", Item("SH-FILE-06")),
            new(project, "Ctrl+P", Item("SH-FILE-10")),
            new(project, "Ctrl+,", Item("SH-FILE-11")),
            new(edit, "Ctrl+Z", Strings.HelpUndo),
            new(edit, "Ctrl+Y", Strings.HelpRedo),
            new(edit, "Del", Item("SR-HOME-13")),
            new(edit, "Ctrl+E", Item("SR-HOME-14")),
            new(view, "Ctrl+8", Item("SR-VIEW-02")),
            new(view, "F3", Item("SR-HOME-18")),
            new(view, "F7", Item("SR-HOME-17")),
            new(view, "F8", Item("SR-HOME-19")),
            new(view, "Ctrl+PgUp / Ctrl+PgDn", $"{Item("SR-PAGE-05")} / {Item("SR-PAGE-06")}"),
            new(layout, "Ctrl+F1", Strings.HelpCollapseRibbon),
            new(layout, "Ctrl+B", Item("SH-VIEW-01")),
            new(layout, "Ctrl+J", Item("SH-VIEW-03")),
            new(commands, "/", Strings.HelpTypeOnCanvas),
            new(commands, "Enter", Strings.HelpRepeat),
            new(commands, "Esc", Strings.HelpCancel),
            new(commands, "Ctrl+Shift+P", Strings.SearchCommands),
            new(commands, "F9", Item("SR-CHECK-01")),
            new(commands, "Alt", Strings.HelpKeyTips),
        };

        // A ribbon item's shortcut is listed only where it works now: a typed alias (letters, run on the canvas) or a key
        // bound above. Keys of later steps (Ctrl+T new page, Space rotate) are left out until they are bound.
        var boundKeys = rows.SelectMany(r => r.Keys.Split(" / ")).ToHashSet(StringComparer.Ordinal);
        var seen = new HashSet<string>(rows.Select(r => r.Label), StringComparer.Ordinal);
        foreach (var tab in _ribbon.Tabs)
        {
            foreach (var item in tab.Groups.SelectMany(g => g.Items))
            {
                if (!item.IsAvailable || item.Shortcut is not { Length: > 0 } shortcut)
                {
                    continue;
                }

                var keys = string.Join(" / ", shortcut.Split(" / ")
                    .Where(k => boundKeys.Contains(k) || k.All(char.IsAsciiLetterUpper)));
                if (keys.Length > 0 && seen.Add(item.Label))
                {
                    rows.Add(new HelpRow(tab.Label, keys, item.Label));
                }
            }
        }

        return rows;
    }

    /// <summary>The display name of a command scope: its workspace, or "global".</summary>
    private string ScopeLabel(string? scope) => scope is null ? Strings.HelpScopeGlobal : _workspaceTitle(scope) ?? scope;

    /// <summary>Typed commands of the active workspace and the global ones: name · aliases · ribbon label.</summary>
    private List<HelpRow> CommandRows()
    {
        var labels = _ribbon.Tabs.SelectMany(t => t.Groups).SelectMany(g => g.Items)
            .Where(i => i.CommandName is not null)
            .GroupBy(i => i.CommandName!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().Label, StringComparer.OrdinalIgnoreCase);
        return
        [
            .. _commandLine.Registry.VisibleCommands
                .OrderBy(c => c.Name, StringComparer.Ordinal)
                .Select(c => new HelpRow(
                    ScopeLabel(c.Scope),
                    c.Aliases.Count == 0 ? c.Name : $"{c.Name} · {string.Join(", ", c.Aliases)}",
                    labels.GetValueOrDefault(c.Name) ?? string.Empty)),
        ];
    }
}
