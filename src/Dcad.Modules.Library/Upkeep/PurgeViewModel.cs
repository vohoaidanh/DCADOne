// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Parts;
using Dcad.Core.Model;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.Upkeep;

/// <summary>A project part or symbol nothing uses (LB-35), checked by default.</summary>
public sealed partial class PurgeRow(string id, bool isSymbol, Action changed) : ObservableObject
{
    [ObservableProperty]
    private bool _isChecked = true;

    public string Id { get; } = id;

    public bool IsSymbol { get; } = isSymbol;

    public string Kind => IsSymbol ? LibraryStrings.PurgeSymbol : LibraryStrings.PurgePart;

    partial void OnIsCheckedChanged(bool value) => changed();
}

/// <summary>
/// Purge unused (LB-35, <c>PURGEPARTS</c>): the project's own parts no device uses and symbols no part maps, all checked;
/// *Remove {n}* is one <see cref="Transaction"/> "Remove {n} unused library item(s)", parts first.
/// </summary>
public sealed partial class PurgeViewModel : ObservableObject
{
    private readonly IUiHost _host;

    [ObservableProperty]
    private string? _error;

    public PurgeViewModel(IUiHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;
        if (host.Store?.Current is { } document)
        {
            var (parts, symbols) = UsedParts.Unused(document);
            foreach (var part in parts)
            {
                Rows.Add(new PurgeRow(part.Value, isSymbol: false, Changed));
            }

            foreach (var symbol in symbols)
            {
                Rows.Add(new PurgeRow(symbol.Value, isSymbol: true, Changed));
            }
        }
    }

    public event EventHandler? Closed;

    public ObservableCollection<PurgeRow> Rows { get; } = [];

    public string RemoveLabel => LibraryStrings.Format(LibraryStrings.PurgeRemove, Rows.Count(r => r.IsChecked));

    private void Changed()
    {
        OnPropertyChanged(nameof(RemoveLabel));
        RemoveCommand.NotifyCanExecuteChanged();
    }

    private bool CanRemove() => _host.Store is not null && Rows.Any(r => r.IsChecked);

    [RelayCommand(CanExecute = nameof(CanRemove))]
    private void Remove()
    {
        if (_host.Store is not { } store || !CanRemove())
        {
            return;
        }

        var rows = Rows.Where(r => r.IsChecked).ToList();
        IDocumentCommand[] commands =
        [
            .. rows.Where(r => !r.IsSymbol).Select(r => (IDocumentCommand)new RemoveLocalPart(PartId.Parse(r.Id))),
            .. rows.Where(r => r.IsSymbol).Select(r => (IDocumentCommand)new RemoveLocalSymbol(SymbolRef.Parse(r.Id))),
        ];
        var result = store.Execute(new Transaction(LibraryStrings.Format(LibraryStrings.PurgeStep, rows.Count), commands));
        if (!result.Succeeded)
        {
            Error = string.Join("; ", result.Errors.Select(e => e.Message));
            return;
        }

        _host.Report(LibraryStrings.Format(LibraryStrings.PurgeDone, rows.Count), MessageSeverity.Success);
        Closed?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void Cancel() => Closed?.Invoke(this, EventArgs.Empty);

    /// <summary>PURGEPARTS: says when there is no project or nothing unused, else shows the dialog.</summary>
    public static async Task RunAsync(IUiHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (host.Store is null)
        {
            host.Report(LibraryStrings.NoProject, MessageSeverity.Warning);
            return;
        }

        var dialog = new PurgeViewModel(host);
        if (dialog.Rows.Count == 0)
        {
            host.Report(LibraryStrings.PurgeNothing, MessageSeverity.Info);
            return;
        }

        await host.ShowDialogAsync(new PurgeDialog { DataContext = dialog }).ConfigureAwait(true);
    }

    /// <summary>WHEREUSED &lt;part id&gt; (LB-34): selects every device of the part and shows the first; says how many.</summary>
    public static bool WhereUsed(IUiHost host, string text)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(text);
        if (!PartId.TryParse(text.Trim(), out var id) || host.Store?.Current is not { } document)
        {
            host.Report(LibraryStrings.Format(LibraryStrings.EditPartUnknown, text.Trim()), MessageSeverity.Warning);
            return false;
        }

        var devices = document.Devices.Values.Where(d => DeviceParts.Uses(d, id)).OrderBy(d => d.Tag, StringComparer.Ordinal).Select(d => d.Id).ToList();
        if (devices.Count == 0)
        {
            host.Report(LibraryStrings.Format(LibraryStrings.WhereUsedNone, id.Value), MessageSeverity.Info);
            return false;
        }

        host.Selection.SelectEntities(devices, []);
        host.RevealSelection();
        host.Report(LibraryStrings.Format(LibraryStrings.WhereUsedFound, id.Value, devices.Count), MessageSeverity.Info);
        return true;
    }
}
