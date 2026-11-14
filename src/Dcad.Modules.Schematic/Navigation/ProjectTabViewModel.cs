// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Immutable;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Modules.Schematic.Devices;
using Dcad.Modules.Schematic.Pages;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Navigation;

/// <summary>
/// The Project tab of the Schematic workspace (M5-T7, SC-NAV-01): the open project's sheets (by number) and devices (by
/// tag), kept in step with the document. Double-clicking a sheet opens its page, a device arms PLACEDEVICE on the
/// active page (<see cref="SchematicPages"/>). Picking a sheet or a device here is published to the shared selection
/// (M5-T9), and a single device or sheet selected elsewhere is shown here. Everything goes through <see cref="IUiHost"/>.
/// </summary>
public sealed partial class ProjectTabViewModel : ObservableObject
{
    private readonly IUiHost _host;
    private readonly Action<SheetId> _openSheet;
    private DocumentStore? _attachedStore;
    private bool _mirroring;

    [ObservableProperty]
    private SheetItem? _selectedSheet;

    /// <param name="host">The host whose project and selection the tab shows.</param>
    /// <param name="openSheet">Opens a page (default: the module's pages).</param>
    public ProjectTabViewModel(IUiHost host, Action<SheetId>? openSheet = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;
        _openSheet = openSheet ?? (id => SchematicPages.For(host).Open(id));
        host.StoreChanged += (_, _) => Attach(host.Store);
        Attach(host.Store);
        host.Selection.Changed += (_, _) =>
        {
            if (!ReferenceEquals(host.Selection.ChangeOrigin, this))
            {
                Mirror(host.Selection.Devices, host.Selection.Sheet);
            }
        };
    }

    partial void OnSelectedSheetChanged(SheetItem? value)
    {
        if (_mirroring || value is null)
        {
            return;
        }

        Mirror(ImmutableHashSet<DeviceId>.Empty, value.Id);
        _host.Selection.SelectEntities(new SelectionTarget { Sheet = value.Id }, origin: this);
    }

    /// <summary>Shows a selection: its page when no device is picked (devices are the Devices navigator's, CR-10).</summary>
    private void Mirror(IReadOnlySet<DeviceId> devices, SheetId? sheet)
    {
        _mirroring = true;
        try
        {
            SelectedSheet = devices.Count == 0 && sheet is { } page ? Sheets.FirstOrDefault(s => s.Id == page) : null;
        }
        finally
        {
            _mirroring = false;
        }
    }

    public ObservableCollection<SheetItem> Sheets { get; } = [];

    /// <summary>Something the tab's view could not do, for the messages panel.</summary>
    public void ReportProblem(string message) => _host.Report(message, MessageSeverity.Warning);

    [RelayCommand]
    private void OpenSheet(SheetItem? sheet)
    {
        if (sheet is not null)
        {
            _openSheet(sheet.Id);
        }
    }

    [RelayCommand]
    private async Task NewPageAsync()
    {
        await SchematicPages.For(_host).ShowNewPageDialogAsync();
    }

    [RelayCommand]
    private void DuplicateSelectedSheet(SheetItem? sheet)
    {
        var target = sheet ?? SelectedSheet;
        if (target is not null)
        {
            SchematicPages.For(_host).DuplicatePage(target.Id);
        }
    }

    [RelayCommand]
    private void DeleteSelectedSheet(SheetItem? sheet)
    {
        var target = sheet ?? SelectedSheet;
        if (target is not null)
        {
            SchematicPages.For(_host).DeletePage(target.Id);
        }
    }

    [RelayCommand]
    private void RenumberPages()
    {
        SchematicPages.For(_host).RenumberPages();
    }

    [RelayCommand]
    private async Task PagePropertiesAsync(SheetItem? sheet)
    {
        var target = sheet ?? SelectedSheet;
        if (target is not null)
        {
            await SchematicPages.For(_host).ShowPagePropertiesAsync(target.Id);
        }
    }

    private void Attach(DocumentStore? store)
    {
        if (_attachedStore is { } previous)
        {
            previous.DocumentChanged -= OnDocumentChanged;
        }

        _attachedStore = store;
        if (store is not null)
        {
            store.DocumentChanged += OnDocumentChanged;
        }

        Refresh();
    }

    /// <summary>The list shows a sheet's number and title, so an edit that changes neither leaves it alone.</summary>
    private void OnDocumentChanged(object? sender, DocumentChangedEventArgs e)
    {
        if (Lists(e.Changes.Sheets, id => e.Before.Sheets[id] is var b && e.After.Sheets[id] is var a && (b.Number != a.Number || b.Title != a.Title)))
        {
            Refresh();
        }
    }

    /// <summary>Whether a change to one collection reaches its list: an entity added or removed, or a shown field modified.</summary>
    private static bool Lists<TId>(EntityChanges<TId> changes, Func<TId, bool> shownFieldChanged)
        where TId : notnull =>
        changes.Added.Count > 0 || changes.Removed.Count > 0 || changes.Modified.Any(shownFieldChanged);

    private void Refresh()
    {
        var document = _attachedStore?.Current;
        Replace(Sheets, document?.Sheets.Values
            .OrderBy(s => s.Number)
            .Select(s => new SheetItem(s.Id, string.IsNullOrWhiteSpace(s.Title) ? $"{s.Number}" : $"{s.Number}  {s.Title}")) ?? []);

        // Replacing the items drops the list box's selection; show the shared one again.
        Mirror(_host.Selection.Devices, _host.Selection.Sheet);
    }

    /// <summary>Touches only the rows that differ: a status changing with an edit must not scroll the list back to its top.</summary>
    private static void Replace<T>(ObservableCollection<T> target, IEnumerable<T> items)
    {
        var list = items.ToList();
        if (target.Count == list.Count)
        {
            for (var i = 0; i < list.Count; i++)
            {
                if (!EqualityComparer<T>.Default.Equals(target[i], list[i]))
                {
                    target[i] = list[i];
                }
            }

            return;
        }

        target.Clear();
        foreach (var item in list)
        {
            target.Add(item);
        }
    }
}
