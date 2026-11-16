// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Devices;

/// <summary>Which devices RETAG renumbers.</summary>
public enum RetagScope
{
    Selected,
    Page,
    Project,
}

/// <summary>
/// DP-08 Renumber tags (RETAG, SR-DEV-18): the selected devices (the default when some are), those on the active page,
/// or the whole project; the reading order; the start; *Keep gaps closed*; a preview of the first eight changes, then
/// "+ n more". Renumber runs one step.
/// </summary>
public sealed partial class RetagViewModel : ObservableObject
{
    private const int PreviewCount = 8;

    private readonly DocumentStore _store;
    private readonly HashSet<DeviceId> _selected;
    private readonly HashSet<DeviceId> _onPage;
    private readonly Action<string, MessageSeverity> _report;

    [ObservableProperty]
    private RetagScope _scope;

    [ObservableProperty]
    private int _orderIndex;

    [ObservableProperty]
    private string _startText = "1";

    [ObservableProperty]
    private bool _closeGaps = true;

    [ObservableProperty]
    private string _preview = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    [NotifyCanExecuteChangedFor(nameof(RenumberCommand))]
    private string? _error;

    public RetagViewModel(DocumentStore store, IEnumerable<DeviceId> selected, SheetId? page, Action<string, MessageSeverity> report)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(selected);
        _store = store;
        _report = report ?? throw new ArgumentNullException(nameof(report));
        _selected = selected.Where(store.Current.Devices.ContainsKey).ToHashSet();
        _onPage = page is { } sheet && store.Current.Sheets.TryGetValue(sheet, out var onPage) ? onPage.Symbols.Values.Select(s => s.DeviceId).ToHashSet() : [];
        _scope = _selected.Count > 0 ? RetagScope.Selected : _onPage.Count > 0 ? RetagScope.Page : RetagScope.Project;
        SelectedText = SchematicStrings.Format(SchematicStrings.RetagSelected, _selected.Count);
        Refresh();
    }

    public event EventHandler? Done;

    public string SelectedText { get; }

    public IReadOnlyList<string> Orders { get; } = [SchematicStrings.RetagLeftToRight, SchematicStrings.RetagTopToBottom];

    public bool HasSelection => _selected.Count > 0;

    public bool HasPage => _onPage.Count > 0;

    public bool HasError => Error is not null;

    public bool IsSelected { get => Scope == RetagScope.Selected; set { if (value) { Scope = RetagScope.Selected; } } }

    public bool IsPage { get => Scope == RetagScope.Page; set { if (value) { Scope = RetagScope.Page; } } }

    public bool IsProject { get => Scope == RetagScope.Project; set { if (value) { Scope = RetagScope.Project; } } }

    /// <summary>The changes as set now; null when the start is not a number.</summary>
    public IReadOnlyList<RetagChange>? Plan()
    {
        if (!int.TryParse(StartText.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var start) || start < 1)
        {
            return null;
        }

        IReadOnlyCollection<DeviceId> devices = Scope switch
        {
            RetagScope.Selected => [.. _selected],
            RetagScope.Page => [.. _onPage],
            _ => [.. _store.Current.Devices.Keys],
        };
        return Retag.Plan(_store.Current, devices, OrderIndex == 1 ? RetagOrder.TopToBottom : RetagOrder.LeftToRight, start, CloseGaps);
    }

    partial void OnScopeChanged(RetagScope value)
    {
        OnPropertyChanged(nameof(IsSelected));
        OnPropertyChanged(nameof(IsPage));
        OnPropertyChanged(nameof(IsProject));
        Refresh();
    }

    partial void OnOrderIndexChanged(int value) => Refresh();

    partial void OnStartTextChanged(string value) => Refresh();

    partial void OnCloseGapsChanged(bool value) => Refresh();

    private bool CanRenumber => Error is null;

    [RelayCommand(CanExecute = nameof(CanRenumber))]
    private void Renumber()
    {
        if (Plan() is not { } changes)
        {
            return;
        }

        if (changes.Count > 0)
        {
            var result = _store.Execute(Retag.Command(changes, SchematicStrings.Format(SchematicStrings.UndoRetag, changes.Count)));
            if (!result.Succeeded)
            {
                Error = string.Join("; ", result.Errors.Select(e => e.Message));
                return;
            }
        }

        _report(SchematicStrings.Format(SchematicStrings.RetagDone, changes.Count), MessageSeverity.Success);
        Done?.Invoke(this, EventArgs.Empty);
    }

    private void Refresh()
    {
        if (Plan() is not { } changes)
        {
            Error = SchematicStrings.RetagBadStart;
            Preview = string.Empty;
            return;
        }

        Error = null;
        var shown = string.Join(" · ", changes.Take(PreviewCount).Select(c => $"{c.From} → {c.To}"));
        Preview = changes.Count == 0 ? SchematicStrings.RetagNothing
            : changes.Count > PreviewCount ? shown + " " + SchematicStrings.Format(SchematicStrings.RenumberMore, changes.Count - PreviewCount)
            : shown;
    }
}
