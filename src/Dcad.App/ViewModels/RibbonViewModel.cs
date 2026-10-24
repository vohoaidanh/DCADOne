// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.App.Localization;
using Dcad.App.Ribbon;

namespace Dcad.App.ViewModels;

/// <summary>
/// The ribbon (SH-05, plan step U2.A): tabs, groups and items built from a spec catalogue
/// (<see cref="RibbonCatalog"/>), with the items that already work bound to an action. Every other item is shown
/// disabled with its plan step, so the owner sees the whole specified ribbon from the first step. Contextual
/// tabs (SH-06) appear while their entity kind is selected; the item of the running tool is shown pressed.
/// </summary>
public sealed partial class RibbonViewModel : ObservableObject
{
    private readonly List<RibbonItemViewModel> _allItems = [];
    private readonly Dictionary<string, RibbonItemViewModel> _items = new(StringComparer.Ordinal);
    private RibbonTabViewModel? _lastNormalTab;

    [ObservableProperty]
    private RibbonTabViewModel? _selectedTab;

    /// <summary>Body hidden, only the tab row shows (SH-05 collapse: the ⌃ button, Ctrl+F1, double-click a tab).</summary>
    [ObservableProperty]
    private bool _isCollapsed;

    /// <summary>Captions of the visible contextual tabs, joined (shown above them, e.g. "WIRE · SYMBOL").</summary>
    [ObservableProperty]
    private string? _contextCaption;

    /// <summary>Builds the ribbon; every key of <paramref name="actions"/> must be an item id of
    /// <paramref name="tabs"/> or <paramref name="contextTabs"/> (a binding to an unknown id is a programming
    /// error, not a silent no-op).</summary>
    internal RibbonViewModel(
        IReadOnlyList<RibbonTabDefinition> tabs,
        IReadOnlyDictionary<string, RibbonAction> actions,
        INotifyPropertyChanged? stateSource = null,
        IReadOnlyList<RibbonTabDefinition>? contextTabs = null)
    {
        Tabs = [.. tabs.Select(CreateTab)];
        ContextTabs = [.. (contextTabs ?? []).Select(CreateTab)];

        var unknown = actions.Keys.Where(id => !_items.ContainsKey(id)).ToList();
        if (unknown.Count > 0)
        {
            throw new ArgumentException($"Ribbon actions bound to unknown item ids: {string.Join(", ", unknown)}", nameof(actions));
        }

        if (stateSource is not null)
        {
            stateSource.PropertyChanged += (_, e) =>
            {
                foreach (var item in _allItems)
                {
                    item.OnStateChanged(e.PropertyName);
                }
            };
        }

        SelectedTab = Tabs.Count > 0 ? Tabs[0] : null;
        SetActiveCommand(null);

        RibbonTabViewModel CreateTab(RibbonTabDefinition t) => new(
            t.Id,
            RibbonStrings.Get(t.LabelKey),
            [.. t.Groups.Select(g => new RibbonGroupViewModel(RibbonStrings.Get(g.LabelKey), [.. g.Items.Select(CreateItem)]))],
            t.CaptionKey is null ? null : RibbonStrings.Get(t.CaptionKey),
            t.ContextKinds);

        RibbonItemViewModel CreateItem(RibbonItemDefinition definition)
        {
            // The same command can appear on two tabs (Wire on Insert and Wiring): one view model per placement.
            var item = new RibbonItemViewModel(definition, actions.GetValueOrDefault(definition.Id));
            _allItems.Add(item);
            _items.TryAdd(definition.Id, item);
            return item;
        }
    }

    public IReadOnlyList<RibbonTabViewModel> Tabs { get; }

    /// <summary>Every contextual tab of the workspace (SH-06), shown or not.</summary>
    public IReadOnlyList<RibbonTabViewModel> ContextTabs { get; }

    /// <summary>The contextual tabs the current selection shows, after the normal tabs.</summary>
    public ObservableCollection<RibbonTabViewModel> VisibleContextTabs { get; } = [];

    /// <summary>The item with this spec id (first placement), or null.</summary>
    public RibbonItemViewModel? FindItem(string id) => _items.GetValueOrDefault(id);

    /// <summary>
    /// Shows the contextual tabs of the selected entity kinds (SH-06). A newly shown tab becomes the selected tab
    /// unless the user is already on a contextual tab; when the selected contextual tab disappears, the ribbon
    /// returns to the last normal tab.
    /// </summary>
    public void SetContext(IReadOnlySet<string> selectedKinds)
    {
        ArgumentNullException.ThrowIfNull(selectedKinds);
        var shown = ContextTabs.Where(t => t.ContextKinds.Any(selectedKinds.Contains)).ToList();
        var added = shown.Where(t => !VisibleContextTabs.Contains(t)).ToList();

        VisibleContextTabs.Clear();
        foreach (var tab in shown)
        {
            VisibleContextTabs.Add(tab);
        }

        ContextCaption = shown.Count == 0 ? null : string.Join(" · ", shown.Select(t => t.Caption));

        if (SelectedTab is { IsContextual: true } current && !shown.Contains(current))
        {
            SelectedTab = _lastNormalTab ?? (Tabs.Count > 0 ? Tabs[0] : null);
        }
        else if (added.Count > 0 && SelectedTab is not { IsContextual: true })
        {
            SelectedTab = added[0];
        }
    }

    /// <summary>Shows the item(s) of the running typed command pressed; with no command running, Select is the
    /// active tool (the default mode, SR-HOME-05).</summary>
    public void SetActiveCommand(string? commandName)
    {
        var running = commandName ?? "SELECT";
        foreach (var item in _allItems)
        {
            item.IsActive = item.CommandName is { } name && string.Equals(name, running, StringComparison.OrdinalIgnoreCase);
        }
    }

    [RelayCommand]
    private void SelectTab(RibbonTabViewModel tab) => SelectedTab = tab;

    [RelayCommand]
    private void ToggleCollapsed() => IsCollapsed = !IsCollapsed;

    partial void OnSelectedTabChanged(RibbonTabViewModel? oldValue, RibbonTabViewModel? newValue)
    {
        if (oldValue is not null)
        {
            oldValue.IsSelected = false;
        }

        if (newValue is not null)
        {
            newValue.IsSelected = true;
            if (!newValue.IsContextual)
            {
                _lastNormalTab = newValue;
            }
        }
    }
}
