// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Model;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>
/// DP-G3 *Find results* (an Output tab, SH-12 placement Bottom): one row per match of the last FIND - its kind, its text
/// and its page; a click selects it and shows it on its page, whatever it is (device, wire, label, text). One per host.
/// </summary>
public sealed partial class FindResultsViewModel(IUiHost host) : ObservableObject
{
    public const string PanelId = "schematic.find";

    [ObservableProperty]
    private string _summary = SchematicStrings.FindResultsEmpty;

    public ObservableCollection<FindResultRow> Rows { get; } = [];

    /// <summary>Shows the hits of <paramref name="query"/> (FIND).</summary>
    public void Show(string query, IReadOnlyList<SearchHit> hits)
    {
        ArgumentNullException.ThrowIfNull(hits);
        Rows.Clear();
        foreach (var hit in hits)
        {
            Rows.Add(new FindResultRow(hit, new RelayCommand(() => Reveal(hit))));
        }

        Summary = SchematicStrings.Format(SchematicStrings.FindResultsSummary, hits.Count, query);
    }

    /// <summary>Selects <paramref name="hit"/> and shows it on its page.</summary>
    public void Reveal(SearchHit hit)
    {
        ArgumentNullException.ThrowIfNull(hit);
        var target = hit.Kind switch
        {
            EntityKind.Device => new SelectionTarget { Devices = ImmutableHashSet.Create(new DeviceId(hit.Item.Id)) },
            EntityKind.Wire => new SelectionTarget { Wires = ImmutableHashSet.Create(new WireId(hit.Item.Id)) },
            _ => new SelectionTarget { Sheet = hit.Sheet, Entities = ImmutableHashSet.Create(hit.Item) },
        };
        host.Selection.SelectEntities(target, this);
        host.RevealSelection();
    }
}

/// <summary>A row of the Find results: the kind's glyph, the line, the page.</summary>
public sealed record FindResultRow(SearchHit Hit, IRelayCommand Show)
{
    public string Glyph => Hit.Kind switch
    {
        EntityKind.Device => "▣",
        EntityKind.Wire => "─",
        EntityKind.Label => "⌂",
        _ => "T",
    };

    public string Text => Hit.Text;

    public string Page => Hit.Page?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
}

/// <summary>A change of the Find and replace dialog, ticked or not.</summary>
public sealed partial class ReplaceRow(ReplaceMatch match) : ObservableObject
{
    public ReplaceMatch Match { get; } = match;

    public string Where => Match.Hit.Text;

    public string Change => $"{Match.Before}  →  {Match.After}";

    [ObservableProperty]
    private bool _isChecked = true;
}

/// <summary>
/// DP-G3 *Find and replace*: Find, Replace with, This page or the whole project, Match case; the changes it would make
/// listed with check boxes; *Replace selected* applies the ticked ones as one undo step. The typed REPLACE stays.
/// </summary>
public sealed partial class ReplaceViewModel : ObservableObject
{
    private readonly IUiHost _host;
    private readonly SheetId? _page;

    [ObservableProperty]
    private string _find = string.Empty;

    [ObservableProperty]
    private string _replaceWith = string.Empty;

    [ObservableProperty]
    private bool _matchCase;

    [ObservableProperty]
    private bool _onThisPage;

    [ObservableProperty]
    private string? _message;

    public ReplaceViewModel(IUiHost host, SheetId? page, string? find = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;
        _page = page;
        _find = find ?? string.Empty;
        Refresh();
    }

    /// <summary>The dialog is done (it closes).</summary>
    public event EventHandler? Done;

    public ObservableCollection<ReplaceRow> Rows { get; } = [];

    public bool HasPage => _page is not null;

    partial void OnFindChanged(string value) => Refresh();

    partial void OnReplaceWithChanged(string value) => Refresh();

    partial void OnMatchCaseChanged(bool value) => Refresh();

    partial void OnOnThisPageChanged(bool value) => Refresh();

    private void Refresh()
    {
        Rows.Clear();
        if (_host.Store?.Current is not { } document || string.IsNullOrWhiteSpace(Find))
        {
            Message = null;
            return;
        }

        foreach (var match in ProjectSearch.Matches(document, Find, ReplaceWith, MatchCase, OnThisPage ? _page : null))
        {
            Rows.Add(new ReplaceRow(match));
        }

        Message = SchematicStrings.Format(SchematicStrings.ReplaceMatchCount, Rows.Count);
    }

    [RelayCommand]
    private void ReplaceSelected()
    {
        if (_host.Store is not { } store)
        {
            return;
        }

        var ticked = Rows.Where(r => r.IsChecked).Select(r => r.Match).ToList();
        if (ProjectSearch.Apply(store.Current, ticked, Find) is not { } command)
        {
            Message = SchematicStrings.ReplaceNothingTicked;
            return;
        }

        var result = store.Execute(command);
        if (!result.Succeeded)
        {
            Message = string.Join("; ", result.Errors.Select(e => e.Message));
            return;
        }

        _host.Report(SchematicStrings.Format(SchematicStrings.ReplaceDone, ticked.Count));
        Done?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>
/// DP-G3 *Paste multiple*: Count (2 to 100) copies of the clipboard, each ΔX / ΔY mm further than the one before, one undo
/// step. The typed form (PASTEMULTIPLE N dx,dy) stays.
/// </summary>
public sealed partial class PasteMultipleViewModel(SheetEditorViewModel page, SheetClipboard clipboard) : ObservableObject
{
    public const int MinCount = 2;
    public const int MaxCount = 100;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Preview))]
    private decimal? _count = 2;

    [ObservableProperty]
    private decimal? _deltaX = 20;

    [ObservableProperty]
    private decimal? _deltaY;

    public event EventHandler? Done;

    public string Preview => SchematicStrings.Format(SchematicStrings.PasteMultiplePreview, (int)(Count ?? MinCount));

    [RelayCommand]
    private void Paste()
    {
        var count = (int)Math.Clamp(Count ?? MinCount, MinCount, MaxCount);
        var (dx, dy) = ((double)(DeltaX ?? 0), (double)(DeltaY ?? 0));
        if (page.PasteNow(clipboard, [.. Enumerable.Range(1, count).Select(k => new Point2(k * dx, k * dy))]))
        {
            Done?.Invoke(this, EventArgs.Empty);
        }
    }
}

/// <summary>The Find results tab of the Output panel (DP-G3).</summary>
internal sealed class FindResultsPanel : IPanelContribution
{
    public string Id => FindResultsViewModel.PanelId;

    public string Title => SchematicStrings.FindResultsTitle;

    public PanelPlacement Placement => PanelPlacement.Bottom;

    public object CreateContent(IUiHost host) => new FindResultsView { DataContext = SchematicPages.For(host).FindResults };
}
