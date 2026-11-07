// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Pages;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Navigation;

/// <summary>A category of the Parts tab's filter; no value = all.</summary>
public sealed record PartCategoryChoice(PartCategory? Value, string Label)
{
    public override string ToString() => Label;
}

/// <summary>
/// SC-NAV-03: the parts a device can be made of, from the project, the library and the built-in generic parts, the same
/// priority as <see cref="PartResolver"/>. Parts with a dynamic port are left out: they need a pin count, which the New
/// device dialog asks for. "Compatible only" keeps the parts with as many pins as the one selected device.
/// </summary>
public sealed partial class PartsTabViewModel : ObservableObject
{
    private readonly IUiHost _host;
    private readonly Action<PartId> _placePart;
    private readonly List<PartItem> _all = [];
    private DocumentStore? _attachedStore;

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private PartCategoryChoice? _selectedCategory;

    [ObservableProperty]
    private bool _compatibleOnly;

    [ObservableProperty]
    private PartItem? _selectedPart;

    public PartsTabViewModel(IUiHost host, Action<PartId>? placePart = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;
        _placePart = placePart ?? new Action<PartId>(id => SchematicPages.For(host).PlacePart(id));
        host.StoreChanged += (_, _) => Attach(host.Store);
        host.Selection.Changed += (_, _) =>
        {
            if (CompatibleOnly)
            {
                ApplyFilter();
            }
        };
        Attach(host.Store);
    }

    public ObservableCollection<PartCategoryChoice> Categories { get; } = [];

    public ObservableCollection<PartItem> Parts { get; } = [];

    /// <summary>Something the tab's view could not do, for the messages panel.</summary>
    public void ReportProblem(string message) => _host.Report(message, MessageSeverity.Warning);

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    public void PlacePart(PartItem? part)
    {
        var target = part ?? SelectedPart;
        if (target is not null)
        {
            _placePart(target.Id);
        }
    }

    [CommunityToolkit.Mvvm.Input.RelayCommand]
    public void NewDevice(PartItem? part)
    {
        var target = part ?? SelectedPart;
        if (target is not null)
        {
            _host.NewDevice(target.Id);
        }
    }

    partial void OnSearchTextChanged(string value) => ApplyFilter();

    partial void OnSelectedCategoryChanged(PartCategoryChoice? value) => ApplyFilter();

    partial void OnCompatibleOnlyChanged(bool value) => ApplyFilter();

    private void Attach(DocumentStore? store)
    {
        if (_attachedStore is not null)
        {
            _attachedStore.DocumentChanged -= OnDocumentChanged;
        }

        _attachedStore = store;
        if (store is not null)
        {
            store.DocumentChanged += OnDocumentChanged;
        }

        Reload();
    }

    private void OnDocumentChanged(object? sender, DocumentChangedEventArgs e)
    {
        if (!e.Changes.LocalParts.IsEmpty || !e.Changes.LocalSymbols.IsEmpty)
        {
            Reload();
        }
        else if (CompatibleOnly)
        {
            ApplyFilter();
        }
    }

    private void Reload()
    {
        _all.Clear();
        if (_attachedStore is { } store)
        {
            var seen = new HashSet<PartId>();
            var document = store.Current;
            var catalog = store.Context.Parts;
            foreach (var part in document.LocalParts.Values.OrderBy(p => p.Id)
                         .Concat(catalog.Parts.OrderBy(p => p.Id))
                         .Concat(BuiltInParts.All.OrderBy(p => p.Id)))
            {
                if (part.Category.IsDevice && !part.Ports.Any(p => p.IsDynamic) && seen.Add(part.Id))
                {
                    _all.Add(new PartItem(part, document, catalog));
                }
            }
        }

        var chosen = SelectedCategory?.Value;
        Categories.Clear();
        Categories.Add(new PartCategoryChoice(null, SchematicStrings.PartCategoryAll));
        var culture = StringComparer.Create(CultureInfo.CurrentUICulture, ignoreCase: false);
        foreach (var category in _all.Select(p => p.Part.Category).Distinct().OrderBy(SchematicStrings.PartCategoryName, culture))
        {
            Categories.Add(new PartCategoryChoice(category, SchematicStrings.PartCategoryName(category)));
        }

        SelectedCategory = Categories.FirstOrDefault(c => c.Value == chosen) ?? Categories[0];
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        var terms = SearchText.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var category = SelectedCategory?.Value;
        var pins = CompatibleOnly ? SelectedDevicePinCount() : null;
        var selected = SelectedPart?.Id; // by id: a reload makes new rows of the same parts
        Parts.Clear();
        foreach (var item in _all)
        {
            if ((category is null || item.Part.Category == category)
                && terms.All(item.Matches)
                && (pins is null || PartPins.Enumerate(item.Part, 0).Count() == pins))
            {
                Parts.Add(item);
            }
        }

        SelectedPart = Parts.FirstOrDefault(p => p.Id == selected);
    }

    private int? SelectedDevicePinCount()
    {
        if (_attachedStore is not { } store || _host.Selection.Devices.Count != 1)
        {
            return null;
        }

        var document = store.Current;
        return document.Devices.TryGetValue(_host.Selection.Devices.First(), out var device)
               && PartResolver.TryResolve(document, store.Context.Parts, device.PartId, out var part)
            ? PartPins.Enumerate(part, device.DynamicPinCount).Count()
            : null;
    }
}
