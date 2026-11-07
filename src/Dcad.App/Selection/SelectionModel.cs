// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Model;
using Dcad.Sdk.Ui;

namespace Dcad.App.Selection;

/// <summary>
/// What is selected, by entity id (docs/07-ui-ux.md section 3). <see cref="Symbols"/> are the symbol
/// instances picked on a canvas (their devices are in <see cref="Devices"/> too); <see cref="Sheet"/> is the
/// sheet the selection was made on, or the sheet picked in the Project panel when nothing else is selected.
/// </summary>
public sealed class SelectionSet
{
    public SelectionSet(IEnumerable<EntityRef> items)
    {
        Items = [.. items];
        Devices = [.. Items.Where(i => i.Kind == EntityKind.Device).Select(i => new DeviceId(i.Id))];
        Wires = [.. Items.Where(i => i.Kind == EntityKind.Wire).Select(i => new WireId(i.Id))];
        Symbols = [.. Items.Where(i => i.Kind == EntityKind.Symbol).Select(i => new SymbolInstanceId(i.Id))];
        Sheet = Items.Where(i => i.Kind == EntityKind.Sheet).Select(i => (SheetId?)new SheetId(i.Id)).FirstOrDefault();
    }

    public static SelectionSet Empty { get; } = new([]);

    /// <summary>Everything selected (CORE-E1); the typed sets below are views of it.</summary>
    public ImmutableHashSet<EntityRef> Items { get; }

    public ImmutableHashSet<DeviceId> Devices { get; }

    public ImmutableHashSet<WireId> Wires { get; }

    public ImmutableHashSet<SymbolInstanceId> Symbols { get; }

    public SheetId? Sheet { get; }

    public bool IsEmpty => Items.IsEmpty;

    public static SelectionSet Of(
        IEnumerable<DeviceId>? devices = null,
        IEnumerable<WireId>? wires = null,
        IEnumerable<SymbolInstanceId>? symbols = null,
        SheetId? sheet = null,
        IEnumerable<EntityRef>? others = null) =>
        new([
            .. (devices ?? []).Select(EntityRef.Of),
            .. (wires ?? []).Select(EntityRef.Of),
            .. (symbols ?? []).Select(EntityRef.Of),
            .. sheet is { } page ? new[] { EntityRef.Of(page) } : [],
            .. others ?? [],
        ]);

    /// <summary>Drops what no longer exists in <paramref name="document"/> (deleted, or undone away).</summary>
    /// <param name="document">The document to check against.</param>
    /// <param name="pluginKinds">Finds the plugin that answers for an <c>ext:</c> kind; a kind nobody answers for is dropped.</param>
    public SelectionSet Prune(ProjectDocument document, Func<string, IEntityKindContribution?>? pluginKinds = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        var onPages = new Lazy<HashSet<EntityRef>>(() => PageItems(document));
        return new SelectionSet(Items.Where(item => item.Kind switch
        {
            EntityKind.Device => document.Devices.ContainsKey(new DeviceId(item.Id)),
            EntityKind.Wire => document.Wires.ContainsKey(new WireId(item.Id)),
            EntityKind.Cable => document.Cables.ContainsKey(new CableId(item.Id)),
            EntityKind.Harness => document.Harnesses.ContainsKey(new HarnessId(item.Id)),
            EntityKind.Network => document.Networks.ContainsKey(new NetworkId(item.Id)),
            EntityKind.Sheet => document.Sheets.ContainsKey(new SheetId(item.Id)),
            EntityKind.Node => document.Topologies.Values.Any(t => t.Nodes.ContainsKey(new NodeId(item.Id))),
            EntityKind.Segment => document.Topologies.Values.Any(t => t.Segments.ContainsKey(new SegmentId(item.Id))),
            EntityKind.HarnessConnector => HasConnector(document, item, item.Sub),
            EntityKind.Cavity => HasConnector(document, item, item.Sub?.Split('/')[0]),
            EntityKind.Symbol or EntityKind.Label or EntityKind.Text or EntityKind.WireGraphic or EntityKind.SheetGraphic => onPages.Value.Contains(item),
            _ => PluginEntityExists(item, document, pluginKinds),
        }));
    }

    public bool SameAs(SelectionSet other) => other is not null && Items.SetEquals(other.Items);

    private static bool HasConnector(ProjectDocument document, EntityRef item, string? port) =>
        port is not null && document.Devices.TryGetValue(new DeviceId(item.Id), out var device) && device.HarnessConnectors.ContainsKey(port);

    private static HashSet<EntityRef> PageItems(ProjectDocument document)
    {
        var items = new HashSet<EntityRef>();
        foreach (var sheet in document.Sheets.Values)
        {
            items.UnionWith(sheet.Symbols.Keys.Select(EntityRef.Of));
            items.UnionWith(sheet.Labels.Keys.Select(EntityRef.Of));
            items.UnionWith(sheet.Texts.Keys.Select(EntityRef.Of));
            items.UnionWith(sheet.WireGraphics.Keys.Select(EntityRef.Of));
            items.UnionWith(sheet.Graphics.Keys.Select(EntityRef.Of));
        }

        return items;
    }

    [SuppressMessage("Design", "CA1031", Justification = "Fault barrier: a prune runs inside every document change, and a plugin that throws must not stop it. Its entity is dropped.")]
    private static bool PluginEntityExists(EntityRef item, ProjectDocument document, Func<string, IEntityKindContribution?>? pluginKinds)
    {
        try
        {
            return pluginKinds?.Invoke(item.Kind)?.Exists(document, item.Sub ?? item.Id.ToString("D")) == true;
        }
        catch (Exception)
        {
            return false;
        }
    }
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

    /// <summary>Finds the plugin that answers for an <c>ext:</c> kind when the selection is pruned.</summary>
    public Func<string, IEntityKindContribution?>? PluginKinds { get; set; }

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
    public void Prune(ProjectDocument document) => Select(Current.Prune(document, PluginKinds), origin: null);
}

public sealed class SelectionChangedEventArgs(SelectionSet selection, object? origin) : EventArgs
{
    public SelectionSet Selection { get; } = selection;

    public object? Origin { get; } = origin;
}
