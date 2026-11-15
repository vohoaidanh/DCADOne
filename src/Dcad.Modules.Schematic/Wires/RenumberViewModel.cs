// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Immutable;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Library;
using Dcad.Engine;
using Dcad.Engine.Numbering;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Wires;

/// <summary>Which wires RENUMBER takes.</summary>
public enum RenumberScope
{
    All,
    Selected,
    Page,
}

/// <summary>
/// RP-07 Renumber wires (SR-WIRE-17): all wires, the selected ones or those drawn on the page shown; start, step and
/// order; a preview of the first changes. Runs <see cref="WireNumberer.Renumber"/> and applies it as one step (one
/// undo); locked wires keep their numbers and their numbers are never given to another wire.
/// </summary>
public sealed partial class RenumberViewModel : ObservableObject
{
    private const int PreviewCount = 8;

    private readonly DocumentStore _store;
    private readonly IPartCatalog _catalog;
    private readonly Action<string, MessageSeverity> _report;
    private readonly ImmutableHashSet<WireId> _selected;
    private readonly ImmutableHashSet<WireId> _onPage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAll), nameof(IsSelected), nameof(IsPage))]
    private RenumberScope _scope;

    [ObservableProperty]
    private string _startText;

    [ObservableProperty]
    private string _stepText = "1";

    [ObservableProperty]
    private string _prefix;

    [ObservableProperty]
    private bool _bySignal;

    [ObservableProperty]
    private string _preview = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    [NotifyCanExecuteChangedFor(nameof(RenumberCommand))]
    private string? _error;

    /// <param name="selected">The wires selected when the dialog opened.</param>
    /// <param name="page">The page shown, if a page is.</param>
    public RenumberViewModel(DocumentStore store, IPartCatalog catalog, IEnumerable<WireId> selected, SheetId? page, Action<string, MessageSeverity> report)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(selected);
        ArgumentNullException.ThrowIfNull(report);
        _store = store;
        _catalog = catalog;
        _report = report;
        var document = store.Current;
        _selected = [.. selected.Where(document.Wires.ContainsKey)];
        _onPage = page is { } id && document.Sheets.TryGetValue(id, out var sheet) ? [.. sheet.WireGraphics.Values.Select(g => g.WireId)] : [];
        var settings = document.Settings.WireNumbering;
        _startText = settings.Start.ToString(CultureInfo.InvariantCulture);
        _prefix = settings.Prefix;
        _scope = _selected.Count > 0 ? RenumberScope.Selected : RenumberScope.All;
        AllText = SchematicStrings.Format(SchematicStrings.RenumberAll, document.Wires.Count);
        SelectedText = SchematicStrings.Format(SchematicStrings.RenumberSelected, _selected.Count);
        PageText = SchematicStrings.Format(SchematicStrings.RenumberPage, _onPage.Count);
        Refresh();
    }

    /// <summary>The wires were renumbered (or there was nothing to do): the dialog closes.</summary>
    public event EventHandler? Done;

    public string AllText { get; }

    public string SelectedText { get; }

    public string PageText { get; }

    public bool HasSelection => _selected.Count > 0;

    public bool HasPage => _onPage.Count > 0;

    public bool HasError => Error is not null;

    public bool IsAll
    {
        get => Scope == RenumberScope.All;
        set
        {
            if (value)
            {
                Scope = RenumberScope.All;
            }
        }
    }

    public bool IsSelected
    {
        get => Scope == RenumberScope.Selected;
        set
        {
            if (value)
            {
                Scope = RenumberScope.Selected;
            }
        }
    }

    public bool IsPage
    {
        get => Scope == RenumberScope.Page;
        set
        {
            if (value)
            {
                Scope = RenumberScope.Page;
            }
        }
    }

    private bool CanRenumber => !HasError;

    /// <summary>The changes the current choices make, in numbering order; null when the start or step is wrong.</summary>
    public IReadOnlyList<WireRenumber>? Plan()
    {
        if (Request() is not { } request)
        {
            return null;
        }

        var document = _store.Current;
        return WireNumberer.Renumber(document, DerivedModel.For(document, _catalog).Nets, request);
    }

    partial void OnScopeChanged(RenumberScope value) => Refresh();

    partial void OnStartTextChanged(string value) => Refresh();

    partial void OnStepTextChanged(string value) => Refresh();

    partial void OnPrefixChanged(string value) => Refresh();

    partial void OnBySignalChanged(bool value) => Refresh();

    [RelayCommand(CanExecute = nameof(CanRenumber))]
    private void Renumber()
    {
        if (Plan() is not { } plan)
        {
            return;
        }

        if (plan.Count > 0)
        {
            var result = _store.Execute(new RenumberWires(ValueDictionary.Create(plan.Select(r => KeyValuePair.Create(r.Wire, r.To)))));
            if (!result.Succeeded)
            {
                Error = SchematicStrings.Format(SchematicStrings.RenumberFailed, string.Join("; ", result.Errors.Select(e => e.Message)));
                return;
            }
        }

        _report(SchematicStrings.Format(SchematicStrings.RenumberDone, plan.Count), plan.Count > 0 ? MessageSeverity.Success : MessageSeverity.Info);
        Done?.Invoke(this, EventArgs.Empty);
    }

    private RenumberRequest? Request()
    {
        if (!int.TryParse(StartText.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var start)
            || !int.TryParse(StepText.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var step) || step < 1)
        {
            return null;
        }

        return new RenumberRequest
        {
            Wires = Scope switch
            {
                RenumberScope.Selected => _selected,
                RenumberScope.Page => _onPage,
                _ => null,
            },
            Start = start,
            Step = step,
            Prefix = Prefix.Trim(),
            Order = BySignal ? WireOrder.BySignal : WireOrder.ByPosition,
        };
    }

    private void Refresh()
    {
        var plan = Plan();
        if (plan is null)
        {
            Error = SchematicStrings.RenumberInvalid;
            Preview = string.Empty;
            return;
        }

        Error = null;
        var document = _store.Current;
        IEnumerable<WireId> scope = Scope switch
        {
            RenumberScope.Selected => _selected,
            RenumberScope.Page => _onPage,
            _ => document.Wires.Keys,
        };
        var locked = scope.Count(id => document.Wires.TryGetValue(id, out var w) && w.NumberLocked);
        var lines = new List<string>();
        if (plan.Count == 0)
        {
            lines.Add(SchematicStrings.RenumberNothing);
        }
        else
        {
            var shown = string.Join(" · ", plan.Take(PreviewCount).Select(r => $"{r.From} → {r.To}"));
            lines.Add(plan.Count > PreviewCount ? shown + " " + SchematicStrings.Format(SchematicStrings.RenumberMore, plan.Count - PreviewCount) : shown);
        }

        if (locked > 0)
        {
            lines.Add(SchematicStrings.Format(SchematicStrings.RenumberLockedKept, locked));
        }

        Preview = string.Join(Environment.NewLine, lines);
    }
}
