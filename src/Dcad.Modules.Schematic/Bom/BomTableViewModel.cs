// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Immutable;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Engine.Reports;
using Dcad.Sdk.Library;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Bom;

/// <summary>A row of the bill of materials: one part, how many devices use it, which.</summary>
public sealed class BomRowViewModel
{
    public required int Item { get; init; }

    public required int Quantity { get; init; }

    public required string Maker { get; init; }

    public required string Mpn { get; init; }

    public required string Description { get; init; }

    /// <summary>The category in the UI's language.</summary>
    public required string Category { get; init; }

    public required string Value { get; init; }

    public required string Tags { get; init; }

    /// <summary>The devices of the row's tags, selected by a click.</summary>
    public required ImmutableHashSet<DeviceId> Devices { get; init; }
}

/// <summary>
/// RP-04 (SC-DOC-04): the open project's bill of materials (<see cref="ReportBuilder.Bom"/>) as a read-only table, rebuilt
/// on every document or library change while shown (a hidden table catches up once when shown again); a click on a row
/// selects its devices; *Export…* runs the shell's Export tables with only this table ticked. One per open tab, released
/// (<see cref="Dispose"/>) when the tab closes.
/// </summary>
public sealed partial class BomTableViewModel : ObservableObject, IDisposable, IVisibilityAware
{
    private readonly IUiHost _host;
    private DocumentStore? _attachedStore;
    private bool _isShown = true;
    private bool _stale;

    [ObservableProperty]
    private string _countText = string.Empty;

    public BomTableViewModel(IUiHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;
        _host.StoreChanged += OnStoreChanged;
        _host.Library.Changed += OnLibraryChanged;
        Attach(_host.Store);
    }

    public ObservableCollection<BomRowViewModel> Rows { get; } = [];

    public bool IsShown
    {
        get => _isShown;
        set
        {
            _isShown = value;
            if (value && _stale)
            {
                Refresh();
            }
        }
    }

    public void Dispose()
    {
        _host.StoreChanged -= OnStoreChanged;
        _host.Library.Changed -= OnLibraryChanged;
        Attach(null);
    }

    /// <summary>Cross-probing: the devices of <paramref name="row"/> become the selection.</summary>
    public void Select(BomRowViewModel row)
    {
        ArgumentNullException.ThrowIfNull(row);
        _host.Selection.SelectEntities(new SelectionTarget { Devices = row.Devices }, this);
    }

    /// <summary>RP-04 *Export…*: the shell's Export tables, this table ticked.</summary>
    public void Export() => _host.RunCommand($"EXPORTTABLES {ReportIds.Bom}");

    private void OnStoreChanged(object? sender, EventArgs e) => Attach(_host.Store);

    private void OnLibraryChanged(object? sender, EventArgs e) => Changed();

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

    private void OnDocumentChanged(object? sender, DocumentChangedEventArgs e) => Changed();

    private void Changed()
    {
        if (_isShown)
        {
            Refresh();
        }
        else
        {
            _stale = true;
        }
    }

    private void Refresh()
    {
        _stale = false;
        Rows.Clear();
        if (_attachedStore?.Current is not { } document)
        {
            CountText = string.Empty;
            return;
        }

        var byTag = document.Devices.Values.ToLookup(d => d.Tag, d => d.Id, StringComparer.Ordinal);
        var table = ReportBuilder.Bom(document, _host.Library.Catalog);
        int Column(string key) => table.ColumnIndex(key);
        var (item, qty, maker, mpn, description, category, value, tags) =
            (Column("item"), Column("qty"), Column("maker"), Column("mpn"), Column("description"), Column("category"), Column("value"), Column("tags"));
        var devices = 0;
        foreach (var row in table.Rows)
        {
            var tagText = row[tags] as string ?? string.Empty;
            var quantity = row[qty] is int q ? q : 0;
            devices += quantity;
            Rows.Add(new BomRowViewModel
            {
                Item = row[item] is int n ? n : 0,
                Quantity = quantity,
                Maker = row[maker] as string ?? string.Empty,
                Mpn = row[mpn] as string ?? string.Empty,
                Description = row[description] as string ?? string.Empty,
                Category = row[category] is string c && ProductGroupId.TryParse(c, out var parsed) ? CategoryNames.Of(_host.Library.Catalog, parsed) : row[category] as string ?? string.Empty,
                Value = row[value] as string ?? string.Empty,
                Tags = tagText,
                Devices = [.. tagText.Split(", ", StringSplitOptions.RemoveEmptyEntries).SelectMany(t => byTag[t])],
            });
        }

        CountText = SchematicStrings.Format(SchematicStrings.BomShownCount, Rows.Count, devices);
    }
}
