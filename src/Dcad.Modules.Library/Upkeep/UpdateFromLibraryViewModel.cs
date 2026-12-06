// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Parts;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Library.PartEditor.Editor;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.Upkeep;

/// <summary>A removed pin that is used (wires, cavities, I/O): the user maps it to a pin of the new part or deletes its
/// wires (LB-30); none chosen = the row cannot be updated.</summary>
public sealed partial class RemovedPinChoice : ObservableObject
{
    public const string DeleteWires = "";

    [ObservableProperty]
    private FieldChoice? _choice;

    public RemovedPinChoice(LocalPinRef pin, int uses, IReadOnlyList<FieldChoice> targets, Action changed)
    {
        Pin = pin;
        Uses = uses;
        Targets = targets;
        _changed = changed;
    }

    private readonly Action _changed;

    public LocalPinRef Pin { get; }

    public int Uses { get; }

    public string Label => LibraryStrings.Format(LibraryStrings.UpdatePinRemoved, Pin.Pin, Uses);

    /// <summary>The new part's pins, then *Delete these wires*.</summary>
    public IReadOnlyList<FieldChoice> Targets { get; }

    partial void OnChoiceChanged(FieldChoice? value) => _changed();
}

/// <summary>A row of the dialog: an outdated part or symbol, its revisions and what changed.</summary>
public sealed partial class UpdateRowViewModel : ObservableObject
{
    [ObservableProperty]
    private bool _isChecked = true;

    public UpdateRowViewModel(LibraryUpdate update, ProjectDocument document, Action changed)
    {
        ArgumentNullException.ThrowIfNull(update);
        ArgumentNullException.ThrowIfNull(document);
        Update = update;
        _changed = changed;
        if (update.Diff is { } diff && update.New is { } next)
        {
            IReadOnlyList<FieldChoice> targets =
            [
                .. PartPins.Fixed(next).Select(p => new FieldChoice(p.Pin.ToString(), $"{p.Pin}  {p.Definition.Name}".TrimEnd())),
                new FieldChoice(RemovedPinChoice.DeleteWires, LibraryStrings.UpdateDeleteWires),
            ];
            foreach (var pin in diff.Removed)
            {
                var uses = LibraryUpdates.PinUses(document, update.Old!.Id, pin);
                if (uses > 0)
                {
                    Choices.Add(new RemovedPinChoice(pin, uses, targets, () =>
                    {
                        OnPropertyChanged(nameof(NeedsChoice));
                        changed();
                    }));
                }
            }
        }
    }

    private readonly Action _changed;

    public LibraryUpdate Update { get; }

    public string Id => Update.Id;

    public string Source => Update.Source ?? string.Empty;

    public string Revisions => $"{Update.OldRevision} → {Update.NewRevision}";

    /// <summary>LB-30's changes column: pins added / removed / renamed, links, maps, data; a symbol's drawing.</summary>
    public string Changes
    {
        get
        {
            if (Update.Diff is not { } diff)
            {
                return LibraryStrings.UpdateDrawingChanged;
            }

            var parts = new List<string>();
            parts.AddRange(diff.Added.Select(p => "+ " + p.Pin));
            parts.AddRange(diff.Removed.Select(p => "− " + p.Pin + (Choices.FirstOrDefault(c => c.Pin == p) is { } c ? $" ({c.Uses})" : string.Empty)));
            parts.AddRange(diff.Renamed.Select(r => $"{r.From.Pin} → {r.To.Pin}"));
            if (diff.LinksChanged)
            {
                parts.Add(LibraryStrings.UpdateLinks);
            }

            if (diff.SymbolsChanged)
            {
                parts.Add(LibraryStrings.UpdateSymbols);
            }

            if (diff.FieldsChanged)
            {
                parts.Add(LibraryStrings.UpdateData);
            }

            return parts.Count == 0 ? LibraryStrings.UpdateRevisionOnly : string.Join(" · ", parts);
        }
    }

    public ObservableCollection<RemovedPinChoice> Choices { get; } = [];

    /// <summary>A used pin goes and no choice was made (⚠).</summary>
    public bool NeedsChoice => Choices.Any(c => c.Choice is null);

    /// <summary>The command of this row (null for nothing to do).</summary>
    public IDocumentCommand Command()
    {
        if (Update.NewSymbol is { } symbol)
        {
            return new UpdateLocalSymbol(symbol);
        }

        var map = Update.Diff!.PinMap;
        var drop = false;
        foreach (var choice in Choices)
        {
            if (choice.Choice?.Value is { Length: > 0 } target && target.IndexOf('.', StringComparison.Ordinal) is var dot and > 0)
            {
                map = map.SetItem(choice.Pin, new LocalPinRef(target[..dot], target[(dot + 1)..]));
            }
            else
            {
                drop = true;
            }
        }

        return new UpdateLocalPart(Update.New!) { PinMap = map, DropWires = drop };
    }

    partial void OnIsCheckedChanged(bool value) => _changed();
}

/// <summary>
/// Update from library (LB-30, <c>UPDATEPARTS</c>): every project part and symbol older than its source, checked; a used
/// removed pin asks for a target pin or *Delete these wires*; *Update selected* is one project step.
/// </summary>
public sealed partial class UpdateFromLibraryViewModel : ObservableObject
{
    private readonly IUiHost _host;

    [ObservableProperty]
    private UpdateRowViewModel? _selected;

    [ObservableProperty]
    private string? _error;

    public UpdateFromLibraryViewModel(IUiHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;
        if (host.Store?.Current is { } document)
        {
            foreach (var update in LibraryUpdates.Find(document, host.Library.Catalog))
            {
                Rows.Add(new UpdateRowViewModel(update, document, Changed));
            }
        }

        Selected = Rows.FirstOrDefault();
    }

    public event EventHandler? Closed;

    public ObservableCollection<UpdateRowViewModel> Rows { get; } = [];

    public bool HasRows => Rows.Count > 0;

    private void Changed() => UpdateCommand.NotifyCanExecuteChanged();

    private bool CanUpdate() => _host.Store is not null && Rows.Any(r => r.IsChecked) && Rows.Where(r => r.IsChecked).All(r => !r.NeedsChoice);

    /// <summary>One <see cref="Transaction"/> "Update {n} item(s) from library"; rejected as a whole, naming the item.</summary>
    [RelayCommand(CanExecute = nameof(CanUpdate))]
    private void Update()
    {
        if (_host.Store is not { } store || !CanUpdate())
        {
            return;
        }

        var rows = Rows.Where(r => r.IsChecked).ToList();
        var commands = rows.Select(r => r.Command()).ToList();
        var result = store.Execute(new Transaction(LibraryStrings.Format(LibraryStrings.UpdateStep, rows.Count), commands));
        if (!result.Succeeded)
        {
            Error = string.Join("; ", result.Errors.Select(e => e.Message));
            return;
        }

        _host.Report(LibraryStrings.Format(LibraryStrings.UpdateDone, rows.Count), MessageSeverity.Success);
        Closed?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void Cancel() => Closed?.Invoke(this, EventArgs.Empty);

    /// <summary>UPDATEPARTS: says when there is no project or nothing to update, else shows the dialog.</summary>
    public static async Task RunAsync(IUiHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (host.Store is null)
        {
            host.Report(LibraryStrings.NoProject, MessageSeverity.Warning);
            return;
        }

        var dialog = new UpdateFromLibraryViewModel(host);
        if (!dialog.HasRows)
        {
            host.Report(LibraryStrings.UpdateNothing, MessageSeverity.Info);
            return;
        }

        await host.ShowDialogAsync(new UpdateFromLibraryDialog { DataContext = dialog }).ConfigureAwait(true);
    }
}
