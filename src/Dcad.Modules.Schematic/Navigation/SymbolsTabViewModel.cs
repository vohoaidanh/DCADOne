// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Parts;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Schematic.Pages;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Navigation;

/// <summary>A category of the Symbols tab's filter; no value = all.</summary>
public sealed record SymbolCategoryChoice(PartCategory? Value, string Label)
{
    public override string ToString() => Label;
}

/// <summary>
/// Dedicated Symbols tab of the left column (CR-07, Step S2): browse standard IEC & local symbols,
/// specify optional parameters/ratings (e.g. 20A, 4.7k), and place directly onto schematic sheets.
/// </summary>
public sealed partial class SymbolsTabViewModel : ObservableObject
{
    private readonly IUiHost _host;
    private readonly Action<SymbolRef> _placeSymbol;
    private readonly List<SymbolItem> _all = [];
    private DocumentStore? _attachedStore;

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private SymbolCategoryChoice? _selectedCategory;

    [ObservableProperty]
    private SymbolItem? _selectedSymbol;

    public SymbolsTabViewModel(IUiHost host, Action<SymbolRef>? placeSymbol = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;
        _placeSymbol = placeSymbol ?? (id => SchematicPages.For(host).PlaceSymbol(id));
        host.StoreChanged += (_, _) => Attach(host.Store);
        Attach(host.Store);
    }

    public ObservableCollection<SymbolCategoryChoice> Categories { get; } = [];

    public ObservableCollection<SymbolItem> Symbols { get; } = [];

    /// <summary>No symbol matches the search and the category.</summary>
    public bool IsEmpty => Symbols.Count == 0;

    public void ReportProblem(string message) => _host.Report(message, MessageSeverity.Warning);

    [RelayCommand]
    public void PlaceSymbol(SymbolItem? item)
    {
        var target = item ?? SelectedSymbol;
        if (target is not null)
        {
            _placeSymbol(target.Id);
        }
    }

    /// <summary>The New device dialog with the symbol's template part (its plain part when no template claims it).</summary>
    [RelayCommand]
    public void NewDevice(SymbolItem? item)
    {
        var target = item ?? SelectedSymbol;
        if (target is not null && _attachedStore is { } store
            && SymbolPlacement.TryCreate(store.Current, store.Context.Parts, target.Id, null, out var placement, out _))
        {
            foreach (var command in placement.SetupCommands(store.Current, store.Context.Parts))
            {
                store.Execute(command);
            }

            _host.NewDevice(placement.Part.Id);
        }
    }

    partial void OnSearchTextChanged(string value) => ApplyFilter();

    partial void OnSelectedCategoryChanged(SymbolCategoryChoice? value) => ApplyFilter();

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
        if (!e.Changes.LocalSymbols.IsEmpty)
        {
            Reload();
        }
    }

    private void Reload()
    {
        _all.Clear();
        if (_attachedStore is { } store)
        {
            var seen = new HashSet<SymbolRef>();
            var catalogSymbols = store.Context.Parts.Symbols;
            var localSymbols = store.Current.LocalSymbols.Values;

            // The project's copy comes first so it wins over the catalog's; a symbol outside the palette is never listed.
            foreach (var symbol in localSymbols.Concat(catalogSymbols))
            {
                if (seen.Add(symbol.Id) && symbol.Palette)
                {
                    var part = PartTemplates.DefaultFor(symbol.Id, store.Current, store.Context.Parts);
                    var label = part is null ? null : $"{part.Mpn} · {part.Manufacturer}{(PartTemplates.IsGeneric(part) ? " ◇" : string.Empty)}";
                    _all.Add(new SymbolItem(symbol, label));
                }
            }

            var order = StringComparer.Create(CultureInfo.CurrentUICulture, ignoreCase: false);
            _all.Sort((a, b) =>
            {
                var byName = order.Compare(a.Name, b.Name);
                return byName != 0 ? byName : a.Id.CompareTo(b.Id);
            });
        }

        var chosen = SelectedCategory?.Value;
        Categories.Clear();
        Categories.Add(new SymbolCategoryChoice(null, SchematicStrings.PartCategoryAll));
        var culture = StringComparer.Create(CultureInfo.CurrentUICulture, ignoreCase: false);
        foreach (var category in _all.Select(s => s.Category).Distinct().OrderBy(SchematicStrings.PartCategoryName, culture))
        {
            Categories.Add(new SymbolCategoryChoice(category, SchematicStrings.PartCategoryName(category)));
        }

        SelectedCategory = Categories.FirstOrDefault(c => c.Value == chosen) ?? Categories[0];
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        var terms = SearchText.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var category = SelectedCategory?.Value;
        var selected = SelectedSymbol?.Id;
        Symbols.Clear();
        foreach (var item in _all)
        {
            if ((category is null || item.Category == category) && terms.All(item.Matches))
            {
                Symbols.Add(item);
            }
        }

        SelectedSymbol = Symbols.FirstOrDefault(s => s.Id == selected);
        OnPropertyChanged(nameof(IsEmpty));
    }
}

