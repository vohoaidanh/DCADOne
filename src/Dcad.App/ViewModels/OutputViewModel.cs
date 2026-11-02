// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Specialized;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Dcad.App.ViewModels;

/// <summary>
/// The Output panel (SH-12): one 26 px line by default with its tabs, the last message and the DRC count; opened
/// (about 140 px) by clicking a tab, Ctrl+J, or automatically when DRC runs. Replaces the M5 Command and
/// Messages panes. The Output tab hosts the command line (typed commands and their messages) until the on-canvas
/// command input (SH-14, U2.4) takes over the typing.
/// </summary>
public sealed partial class OutputViewModel : ObservableObject
{
    public const string OutputTabId = "output";
    public const string DrcTabId = "drc";

    private readonly CommandLineViewModel _commandLine;

    [ObservableProperty]
    private bool _isOpen;

    [ObservableProperty]
    private PanelTabViewModel _selectedTab;

    public OutputViewModel(CommandLineViewModel commandLine, DrcPanelViewModel drc, IEnumerable<PanelTabViewModel> extraTabs)
    {
        _commandLine = commandLine;
        var drcTab = new PanelTabViewModel(DrcTabId, "DRC", "fact_check", drc);
        Tabs =
        [
            new PanelTabViewModel(OutputTabId, Localization.Strings.OutputTabOutput, "terminal", commandLine),
            drcTab,
            new PanelTabViewModel("find", Localization.Strings.OutputTabFind, "search",
                new PlaceholderViewModel(Localization.Strings.OutputTabFind, Localization.Strings.PlaceholderLater.Replace("{0}", "U3.5", StringComparison.Ordinal))),
            new PanelTabViewModel("history", Localization.Strings.OutputTabHistory, "history",
                new PlaceholderViewModel(Localization.Strings.OutputTabHistory, Localization.Strings.PlaceholderLater.Replace("{0}", "U2.4", StringComparison.Ordinal))),
            .. extraTabs,
        ];
        _selectedTab = Tabs[0];
        _selectedTab.IsSelected = true;

        ((INotifyCollectionChanged)commandLine.History).CollectionChanged += (_, _) => OnPropertyChanged(nameof(LastMessage));
        drc.Issues.CollectionChanged += (_, _) => drcTab.Badge = drc.Issues.Count == 0 ? null : drc.Issues.Count;
    }

    public IReadOnlyList<PanelTabViewModel> Tabs { get; }

    /// <summary>The newest line of the command line / message log, shown on the collapsed line.</summary>
    public string? LastMessage => _commandLine.History.Count == 0 ? null : _commandLine.History[^1];

    /// <summary>SH-12: pinned, the panel stays open when the drawing is clicked.</summary>
    [ObservableProperty]
    private bool _isPinned;

    private bool _openedByItself;
    private bool _openingByItself;

    /// <summary>Open, and not just for the moment: what the settings keep. A panel that opened by itself and is not
    /// pinned is not.</summary>
    public bool StaysOpen => IsOpen && (!_openedByItself || IsPinned);

    /// <summary>Opens the panel by itself on <paramref name="tabId"/> (DRC after a run, an error): if it was collapsed, the
    /// next click on the drawing collapses it again unless it is pinned.</summary>
    public void Show(string tabId)
    {
        SelectTabOf(tabId);
        _openingByItself = true;
        IsOpen = true;
        _openingByItself = false;
    }

    /// <summary>Whoever opened or closed it last owns it: only <see cref="Show"/> opens it "by itself". Runs before
    /// <see cref="IsOpen"/>'s change is announced, so a listener already reads the right <see cref="StaysOpen"/>.</summary>
    partial void OnIsOpenChanged(bool value) => _openedByItself = value && _openingByItself;

    /// <summary>Opens the panel on <paramref name="tabId"/> because the user asked (the status bar's DRC field): it stays.</summary>
    public void ShowForUser(string tabId)
    {
        _openedByItself = false;
        SelectTabOf(tabId);
        IsOpen = true;
    }

    /// <summary>The drawing was clicked: a panel that opened by itself goes back to its line, unless pinned.</summary>
    public void CollapseIfOpenedByItself()
    {
        if (!StaysOpen)
        {
            IsOpen = false;
        }
    }

    private void SelectTabOf(string tabId)
    {
        if (Tabs.FirstOrDefault(t => t.Id == tabId) is { } tab)
        {
            SelectedTab = tab;
        }
    }

    /// <summary>Clicking a tab: opens the panel on it; clicking the open panel's own tab collapses it again.</summary>
    [RelayCommand]
    private void SelectTab(PanelTabViewModel tab)
    {
        _openedByItself = false;
        if (IsOpen && SelectedTab == tab)
        {
            IsOpen = false;
            return;
        }

        SelectedTab = tab;
        IsOpen = true;
    }

    [RelayCommand]
    private void ToggleOpen() => IsOpen = !IsOpen;

    partial void OnSelectedTabChanged(PanelTabViewModel? oldValue, PanelTabViewModel newValue)
    {
        if (oldValue is not null)
        {
            oldValue.IsSelected = false;
        }

        newValue.IsSelected = true;
    }
}
