// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.App.Ribbon;
using Dcad.Sdk.Ui;

namespace Dcad.App.ViewModels;

/// <summary>
/// The ribbon (SH-05): tabs, groups and items built from the ribbon contributions of the workspace's modules, plugins
/// and the shell (REP-12), with the items that already work bound to an action. Every other item is shown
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

    /// <summary>
    /// Builds the ribbon of <paramref name="workspace"/> from the contributions (REP-12): their tabs of that workspace
    /// and of every workspace by <see cref="RibbonTabSpec.Order"/>, each with its own groups and then the groups others
    /// add to it, every label from the contribution that declares it. <paramref name="actionFor"/> says what an item
    /// of a contribution does (null = disabled, naming its plan step).
    /// </summary>
    internal RibbonViewModel(
        IEnumerable<IRibbonContribution> ribbons,
        string? workspace,
        Func<IRibbonContribution, RibbonItemSpec, RibbonAction?> actionFor,
        INotifyPropertyChanged? stateSource = null)
    {
        ArgumentNullException.ThrowIfNull(ribbons);
        ArgumentNullException.ThrowIfNull(actionFor);
        var list = ribbons.ToList();
        var additions = list.SelectMany(r => r.GroupAdditions.Select(a => (Owner: r, a.TabId, a.Group))).ToList();
        var shown = list.SelectMany(r => r.Tabs.Select(t => (Owner: r, Tab: t)))
            .Where(x => x.Tab.Workspace == UiScopes.AllWorkspaces || string.Equals(x.Tab.Workspace, workspace, StringComparison.OrdinalIgnoreCase))
            .OrderBy(x => x.Tab.Order)
            .ToList();
        Tabs = [.. shown.Where(x => x.Tab.ContextKinds is not { Count: > 0 }).Select(CreateTab)];
        ContextTabs = [.. shown.Where(x => x.Tab.ContextKinds is { Count: > 0 }).Select(CreateTab)];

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

        foreach (var tab in Tabs)
        {
            VisibleTabs.Add(tab);
        }

        SelectedTab = Tabs.Count > 0 ? Tabs[0] : null;
        SetActiveCommand(null);
        AssignKeyTips();

        RibbonTabViewModel CreateTab((IRibbonContribution Owner, RibbonTabSpec Tab) x)
        {
            var groups = x.Tab.Groups.OrderBy(g => g.Order).Select(g => (x.Owner, Group: g))
                .Concat(additions.Where(a => a.TabId == x.Tab.Id).OrderBy(a => a.Group.Order).Select(a => (a.Owner, a.Group)));
            return new(
                x.Tab.Id,
                Label(x.Owner, x.Tab.LabelKey),
                [.. groups.Select(g => new RibbonGroupViewModel(Label(g.Owner, g.Group.LabelKey), [.. g.Group.Items.Select(i => CreateItem(g.Owner, i))]))],
                x.Tab.ContextKinds is { Count: > 0 } ? Label(x.Owner, x.Tab.CaptionKey ?? x.Tab.LabelKey) : null,
                x.Tab.ContextKinds);
        }

        RibbonItemViewModel CreateItem(IRibbonContribution owner, RibbonItemSpec spec)
        {
            var search = string.Join(' ', Languages.Select(l => FindLabel(owner, spec.LabelKey, l)).OfType<string>());
            // The same command can appear on two tabs (Wire on Insert and Wiring): one view model per placement.
            var item = new RibbonItemViewModel(spec, Label(owner, spec.LabelKey), search, actionFor(owner, spec), Help(owner, spec.LabelKey));
            _allItems.Add(item);
            _items.TryAdd(spec.Id, item);
            return item;
        }
    }

    /// <summary>The UI languages (en, the neutral resources, and vi): every ribbon label exists in each (REP-12).</summary>
    public static IReadOnlyList<CultureInfo> Languages { get; } = [CultureInfo.InvariantCulture, new CultureInfo("vi")];

    /// <summary>A label in the UI language, else the English one, else its key (never empty on screen).</summary>
    private static string Label(IRibbonContribution owner, string key) =>
        FindLabel(owner, key, CultureInfo.CurrentUICulture) is { Length: > 0 } label ? label
        : FindLabel(owner, key, CultureInfo.InvariantCulture) is { Length: > 0 } english ? english
        : key;

    /// <summary>CR-29: an item's help text (<c>&lt;label key&gt;_Help</c>) in the UI language, else the English one, else null.</summary>
    private static string? Help(IRibbonContribution owner, string key) =>
        FindLabel(owner, key + "_Help", CultureInfo.CurrentUICulture) is { Length: > 0 } help ? help
        : FindLabel(owner, key + "_Help", CultureInfo.InvariantCulture) is { Length: > 0 } english ? english
        : null;

    /// <summary>A contribution's label behind a fault barrier: a plugin whose lookup throws shows the key instead.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031", Justification = "Fault barrier around a plugin's label lookup.")]
    private static string? FindLabel(IRibbonContribution owner, string key, CultureInfo culture)
    {
        try
        {
            return owner.Label(key, culture);
        }
        catch (Exception ex) when (ex is not (OutOfMemoryException or StackOverflowException))
        {
            return null;
        }
    }

    public IReadOnlyList<RibbonTabViewModel> Tabs { get; }

    /// <summary>The normal tabs shown: all of <see cref="Tabs"/>, or those the active document keeps (D-91).</summary>
    public ObservableCollection<RibbonTabViewModel> VisibleTabs { get; } = [];

    /// <summary>
    /// D-91: shows only the normal tabs with these ids (null = every tab), for a document that has its own ribbon
    /// (the Library Manager, the component editor). A hidden selected tab gives way to the first one shown; the
    /// contextual tabs (<see cref="SetContext"/>) are not touched.
    /// </summary>
    public void KeepTabs(IReadOnlyCollection<string>? ids)
    {
        var shown = ids is null ? Tabs : [.. Tabs.Where(t => ids.Contains(t.Id))];
        if (shown.SequenceEqual(VisibleTabs))
        {
            return;
        }

        VisibleTabs.Clear();
        foreach (var tab in shown)
        {
            VisibleTabs.Add(tab);
        }

        if (SelectedTab is { IsContextual: false } current && !VisibleTabs.Contains(current))
        {
            _tabLeft = current;
            SelectedTab = FirstNormalTab();
        }
        else if (_tabLeft is { } left && VisibleTabs.Contains(left))
        {
            // CR-55: back on a document with every tab, the ribbon is as it was left; not on the tab the editor in between had to show.
            _tabLeft = null;
            _lastNormalTab = left;
            if (SelectedTab is not { IsContextual: true })
            {
                SelectedTab = left;
            }
        }
    }

    /// <summary>The normal tab a document with its own ribbon hid.</summary>
    private RibbonTabViewModel? _tabLeft;

    /// <summary>The last normal tab the user was on, while it shows, else the first shown.</summary>
    private RibbonTabViewModel? FirstNormalTab() =>
        _lastNormalTab is { } last && VisibleTabs.Contains(last) ? last : VisibleTabs.Count > 0 ? VisibleTabs[0] : null;

    /// <summary>Every contextual tab of the workspace (SH-06), shown or not.</summary>
    public IReadOnlyList<RibbonTabViewModel> ContextTabs { get; }

    /// <summary>The contextual tabs the current selection shows, after the normal tabs.</summary>
    public ObservableCollection<RibbonTabViewModel> VisibleContextTabs { get; } = [];

    /// <summary>The item with this spec id (first placement), or null.</summary>
    public RibbonItemViewModel? FindItem(string id) => _items.GetValueOrDefault(id);

    /// <summary>
    /// Shows the contextual tabs of the selected entity kinds (SH-06). The tab of a document's own editor becomes the selected
    /// tab; those of a selection only show (CR-55: picking a wire must not take the tools away); when the selected contextual tab disappears, the ribbon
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

        // One caption per contribution's set of tabs: the Component and Draw tabs of the editor share one (D-91).
        ContextCaption = shown.Count == 0 ? null : string.Join(" · ", shown.Select(t => t.Caption).Distinct(StringComparer.Ordinal));

        if (SelectedTab is { IsContextual: true } current && !shown.Contains(current))
        {
            SelectedTab = FirstNormalTab();
        }
        else if (added.FirstOrDefault(t => t.ContextKinds.Any(RibbonContexts.IsDocument)) is { } own && SelectedTab is not { IsContextual: true })
        {
            SelectedTab = own; // an editor's own tab; those of a selection wait to be asked (CR-55)
        }
    }

    /// <summary>Shows the item(s) of the running typed command pressed; with no command running, Select is the
    /// active tool (the default mode, SR-HOME-05).</summary>
    public void SetActiveCommand(string? commandName)
    {
        var running = commandName ?? "SELECT";
        foreach (var item in _allItems)
        {
            // An item with an option (ZOOM W) is the tool "ZOOM W" only; the others of its command are one-shot and never pressed.
            item.IsActive = item.OptionLine is { } line
                ? string.Equals(line, running, StringComparison.OrdinalIgnoreCase)
                : item.CommandName is { } name && string.Equals(name, running, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>KeyTip of the File tab (opens the backstage).</summary>
    public const string FileKeyTip = "F";

    /// <summary>Which KeyTips show (SH-05): none, the tab letters (after Alt), or the selected tab's item letters.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowTabKeyTips), nameof(ShowItemKeyTips))]
    private RibbonKeyTipLevel _keyTipLevel;

    public bool ShowTabKeyTips => KeyTipLevel == RibbonKeyTipLevel.Tabs;

    public bool ShowItemKeyTips => KeyTipLevel == RibbonKeyTipLevel.Items;

    /// <summary>Alt, then F: the shell opens the File backstage.</summary>
    public event EventHandler? FileRequested;

    /// <summary>Alt pressed and released alone: show the tab letters, or hide KeyTips when they show.</summary>
    public void ToggleKeyTips() =>
        KeyTipLevel = KeyTipLevel == RibbonKeyTipLevel.None ? RibbonKeyTipLevel.Tabs : RibbonKeyTipLevel.None;

    /// <summary>Esc while KeyTips show: from the item letters back to the tab letters, then off.</summary>
    public void BackKeyTips() =>
        KeyTipLevel = KeyTipLevel == RibbonKeyTipLevel.Items ? RibbonKeyTipLevel.Tabs : RibbonKeyTipLevel.None;

    /// <summary>
    /// A letter typed while KeyTips show: at the tab level it selects the tab (F opens File) and shows its item
    /// letters; at the item level it runs the item and hides KeyTips. Returns false for a letter that matches
    /// nothing (KeyTips stay).
    /// </summary>
    public bool TypeKeyTip(string letter)
    {
        ArgumentNullException.ThrowIfNull(letter);
        if (KeyTipLevel == RibbonKeyTipLevel.Tabs)
        {
            if (string.Equals(letter, FileKeyTip, StringComparison.OrdinalIgnoreCase))
            {
                KeyTipLevel = RibbonKeyTipLevel.None;
                FileRequested?.Invoke(this, EventArgs.Empty);
                return true;
            }

            var tab = VisibleTabs.Concat(VisibleContextTabs).FirstOrDefault(t => string.Equals(t.KeyTip, letter, StringComparison.OrdinalIgnoreCase));
            if (tab is null)
            {
                return false;
            }

            SelectedTab = tab;
            IsCollapsed = false;
            KeyTipLevel = RibbonKeyTipLevel.Items;
            return true;
        }

        if (KeyTipLevel == RibbonKeyTipLevel.Items && SelectedTab is { } selected)
        {
            var item = selected.Groups.SelectMany(g => g.Items).FirstOrDefault(i => string.Equals(i.KeyTip, letter, StringComparison.OrdinalIgnoreCase));
            if (item is null)
            {
                return false;
            }

            KeyTipLevel = RibbonKeyTipLevel.None;
            if (item.Command.CanExecute(null))
            {
                item.Command.Execute(null);
            }

            return true;
        }

        return false;
    }

    /// <summary>
    /// One letter per tab, unique across tabs and never F (File); one letter per item, unique within its tab (an item's
    /// own <see cref="RibbonItemSpec.KeyTip"/> first).
    /// Each takes the first free letter of its label (Insert ▸ Wire = I, W), then the label's other letters, then
    /// a free letter or digit - deterministic, so the same build always shows the same KeyTips.
    /// </summary>
    private void AssignKeyTips()
    {
        var tabLetters = new HashSet<char> { FileKeyTip[0] };
        foreach (var tab in Tabs.Concat(ContextTabs))
        {
            tab.KeyTip = Pick(tab.Label, tabLetters);
            // A KeyTip the contribution chose is kept; the others take free letters.
            var items = tab.Groups.SelectMany(g => g.Items).ToList();
            var itemLetters = items.Select(i => i.Spec.KeyTip).OfType<string>().Where(k => k.Length == 1)
                .Select(k => char.ToUpperInvariant(k[0])).ToHashSet();
            foreach (var item in items)
            {
                item.KeyTip = item.Spec.KeyTip is { Length: 1 } chosen ? chosen.ToUpperInvariant() : Pick(item.Label, itemLetters);
            }
        }

        static string Pick(string label, HashSet<char> used)
        {
            var candidates = label.ToUpperInvariant().Where(char.IsAsciiLetterOrDigit)
                .Concat("ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789");
            foreach (var c in candidates)
            {
                if (used.Add(c))
                {
                    return c.ToString();
                }
            }

            return string.Empty; // more than 36 items in one tab: the rest have no KeyTip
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
