// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.App.Localization;
using Dcad.App.Ribbon;

namespace Dcad.App.ViewModels;

/// <summary>
/// The ribbon (SH-05, plan step U2.A): tabs, groups and items built from a spec catalogue
/// (<see cref="RibbonCatalog"/>), with the items that already work bound to an action. Every other item is shown
/// disabled with its plan step, so the owner sees the whole specified ribbon from the first step.
/// </summary>
public sealed partial class RibbonViewModel : ObservableObject
{
    private readonly Dictionary<string, RibbonItemViewModel> _items = new(StringComparer.Ordinal);

    [ObservableProperty]
    private RibbonTabViewModel? _selectedTab;

    /// <summary>Body hidden, only the tab row shows (SH-05 collapse: the ⌃ button, Ctrl+F1, double-click a tab).</summary>
    [ObservableProperty]
    private bool _isCollapsed;

    /// <summary>Builds the ribbon; every key of <paramref name="actions"/> must be an item id of
    /// <paramref name="tabs"/> (a binding to an unknown id is a programming error, not a silent no-op).</summary>
    internal RibbonViewModel(
        IReadOnlyList<RibbonTabDefinition> tabs,
        IReadOnlyDictionary<string, RibbonAction> actions,
        INotifyPropertyChanged? stateSource = null)
    {
        Tabs =
        [
            .. tabs.Select(t => new RibbonTabViewModel(
                t.Id,
                RibbonStrings.Get(t.LabelKey),
                [.. t.Groups.Select(g => new RibbonGroupViewModel(
                    RibbonStrings.Get(g.LabelKey),
                    [.. g.Items.Select(CreateItem)]))])),
        ];

        var unknown = actions.Keys.Where(id => !_items.ContainsKey(id)).ToList();
        if (unknown.Count > 0)
        {
            throw new ArgumentException($"Ribbon actions bound to unknown item ids: {string.Join(", ", unknown)}", nameof(actions));
        }

        if (stateSource is not null)
        {
            stateSource.PropertyChanged += (_, e) =>
            {
                foreach (var item in _items.Values)
                {
                    item.OnStateChanged(e.PropertyName);
                }
            };
        }

        SelectedTab = Tabs.Count > 0 ? Tabs[0] : null;

        RibbonItemViewModel CreateItem(RibbonItemDefinition definition)
        {
            // The same command can appear on two tabs (Wire on Insert and Wiring): one view model per placement.
            var item = new RibbonItemViewModel(definition, actions.GetValueOrDefault(definition.Id));
            _items.TryAdd(definition.Id, item);
            return item;
        }
    }

    public IReadOnlyList<RibbonTabViewModel> Tabs { get; }

    /// <summary>The item with this spec id (first placement), or null.</summary>
    public RibbonItemViewModel? FindItem(string id) => _items.GetValueOrDefault(id);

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
        }
    }
}
