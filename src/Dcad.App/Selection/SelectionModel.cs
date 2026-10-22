// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Immutable;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Model;

namespace Dcad.App.Selection;

/// <summary>
/// What is selected, by entity id (docs/07-ui-ux.md section 3). <see cref="Symbols"/> are the symbol
/// instances picked on a canvas (their devices are in <see cref="Devices"/> too); <see cref="Sheet"/> is the
/// sheet the selection was made on, or the sheet picked in the Project panel when nothing else is selected.
/// </summary>
public sealed record SelectionSet
{
    public static SelectionSet Empty { get; } = new();

    public ImmutableHashSet<DeviceId> Devices { get; init; } = [];

    public ImmutableHashSet<WireId> Wires { get; init; } = [];

    public ImmutableHashSet<SymbolInstanceId> Symbols { get; init; } = [];

    public SheetId? Sheet { get; init; }

    public bool IsEmpty => Devices.IsEmpty && Wires.IsEmpty && Symbols.IsEmpty && Sheet is null;

    /// <summary>Drops ids that no longer exist in <paramref name="document"/> (deleted, or undone away).</summary>
    public SelectionSet Prune(ProjectDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var symbols = document.Sheets.Values.SelectMany(s => s.Symbols.Keys).ToHashSet();
        return this with
        {
            Devices = Devices.Where(document.Devices.ContainsKey).ToImmutableHashSet(),
            Wires = Wires.Where(document.Wires.ContainsKey).ToImmutableHashSet(),
            Symbols = Symbols.Where(symbols.Contains).ToImmutableHashSet(),
            Sheet = Sheet is { } sheet && document.Sheets.ContainsKey(sheet) ? sheet : null,
        };
    }

    public bool SameAs(SelectionSet other) =>
        other is not null && Devices.SetEquals(other.Devices) && Wires.SetEquals(other.Wires) && Symbols.SetEquals(other.Symbols) && Sheet == other.Sheet;
}

/// <summary>
/// The selection shared by every view (M5-T9): the Project panel, the Devices grid, every open sheet canvas and
/// the Properties panel. A view publishes what the user picked with <see cref="Select"/>, naming itself as the
/// origin, and mirrors every other view's selection from <see cref="Changed"/> - ignoring changes it originated,
/// so mirroring never feeds back. It follows the open project's <see cref="DocumentStore"/> (<see cref="Attach"/>):
/// entities that disappear (deleted, undone away) are pruned here, once, rather than by each view.
/// </summary>
public sealed class SelectionModel
{
    private DocumentStore? _store;

    public SelectionSet Current { get; private set; } = SelectionSet.Empty;

    /// <summary>Follows <paramref name="store"/> (the open project, or null): clears the selection and prunes it on every document change.</summary>
    public void Attach(DocumentStore? store)
    {
        if (_store is { } previous)
        {
            previous.DocumentChanged -= OnDocumentChanged;
        }

        _store = store;
        if (store is not null)
        {
            store.DocumentChanged += OnDocumentChanged;
        }

        Clear();
    }

    private void OnDocumentChanged(object? sender, DocumentChangedEventArgs e) => Prune(e.After);

    /// <summary>The origin passed to <see cref="Select"/> (null for a programmatic change such as a prune).</summary>
    public event EventHandler<SelectionChangedEventArgs>? Changed;

    public void Select(SelectionSet selection, object? origin)
    {
        ArgumentNullException.ThrowIfNull(selection);
        if (selection.SameAs(Current))
        {
            return;
        }

        Current = selection;
        Changed?.Invoke(this, new SelectionChangedEventArgs(selection, origin));
    }

    public void Clear() => Select(SelectionSet.Empty, origin: null);

    /// <summary>Keeps the selection to entities that still exist, after a document change.</summary>
    public void Prune(ProjectDocument document) => Select(Current.Prune(document), origin: null);
}

public sealed class SelectionChangedEventArgs(SelectionSet selection, object? origin) : EventArgs
{
    public SelectionSet Selection { get; } = selection;

    public object? Origin { get; } = origin;
}
