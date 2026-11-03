// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.App.Localization;
using Dcad.Core;
using Dcad.Core.Library;

namespace Dcad.App.ViewModels;

/// <summary>
/// Part picker (M5-T6): parts embedded in the project, then the loaded library, then the built-in parts
/// (incl. the "temporary" generic placeholders, docs/04-domain-model.md section 6) - the same priority
/// <see cref="Core.Model.PartResolver"/> uses, so an id appears once with the copy that would win.
/// Free-text search matches id, MPN, manufacturer, description and category; every whitespace-separated
/// term must match. Parts that are never a device on their own (housings, terminals, seals, wire types,
/// cables) are not offered.
/// </summary>
public sealed partial class PartPickerViewModel : ObservableObject
{
    private static readonly HashSet<PartCategory> NonDeviceCategories =
    [
        PartCategory.ConnectorHousing,
        PartCategory.Terminal,
        PartCategory.Seal,
        PartCategory.WireType,
        PartCategory.Cable,
    ];

    private readonly List<PartChoice> _all = [];

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private CategoryOption? _selectedCategory;

    [ObservableProperty]
    private PartChoice? _selectedPart;

    public PartPickerViewModel(IEnumerable<Part> projectParts, IEnumerable<Part> libraryParts)
    {
        ArgumentNullException.ThrowIfNull(projectParts);
        ArgumentNullException.ThrowIfNull(libraryParts);
        var seen = new HashSet<PartId>();
        Add(projectParts, _ => Strings.PartSourceProject, seen);
        Add(libraryParts, p => p.SourceLibrary ?? Strings.PartSourceLibrary, seen);
        Add(BuiltInParts.All, _ => Strings.PartSourceBuiltIn, seen);

        Categories =
        [
            new CategoryOption(null, Strings.PartCategoryAll),
            .. _all.Select(c => c.Part.Category).Distinct()
                .Select(c => new CategoryOption(c, Strings.PartCategoryName(c)))
                .OrderBy(o => o.Label, StringComparer.Create(CultureInfo.CurrentUICulture, ignoreCase: false)),
        ];
        SelectedCategory = Categories[0];
    }

    public IReadOnlyList<CategoryOption> Categories { get; }

    public ObservableCollection<PartChoice> Results { get; } = [];

    public static bool IsDevicePart(Part part)
    {
        ArgumentNullException.ThrowIfNull(part);
        return !NonDeviceCategories.Contains(part.Category);
    }

    /// <summary>Clears the filters and selects <paramref name="id"/>; false if no offered part has that id.</summary>
    public bool Select(PartId id)
    {
        SearchText = string.Empty;
        SelectedCategory = Categories[0];
        SelectedPart = Results.FirstOrDefault(r => r.Part.Id == id);
        return SelectedPart is not null;
    }

    partial void OnSearchTextChanged(string value) => ApplyFilter();

    partial void OnSelectedCategoryChanged(CategoryOption? value) => ApplyFilter();

    private void Add(IEnumerable<Part> parts, Func<Part, string> source, HashSet<PartId> seen)
    {
        foreach (var part in parts.OrderBy(p => p.Id))
        {
            if (IsDevicePart(part) && seen.Add(part.Id))
            {
                _all.Add(new PartChoice(part, source(part)));
            }
        }
    }

    private void ApplyFilter()
    {
        var terms = SearchText.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var category = SelectedCategory?.Value;
        var selected = SelectedPart;
        Results.Clear();
        foreach (var choice in _all)
        {
            if ((category is null || choice.Part.Category == category) && terms.All(choice.Matches))
            {
                Results.Add(choice);
            }
        }

        SelectedPart = selected is not null && Results.Contains(selected) ? selected : null;
    }
}
