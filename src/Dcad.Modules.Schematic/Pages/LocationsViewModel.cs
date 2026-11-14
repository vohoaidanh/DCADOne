// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Project;
using Dcad.Core.Model;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>One location entry in the Locations manager dialog (PR-04).</summary>
public sealed partial class LocationRow : ObservableObject
{
    [ObservableProperty]
    private string _code;

    [ObservableProperty]
    private string _name;

    public string OriginalCode { get; set; }

    public LocationRow(string code, string name)
    {
        _code = code;
        _name = name;
        OriginalCode = code;
    }
}

/// <summary>
/// View model for the Locations manager dialog (PR-04, SR-DEV-13).
/// Allows managing project locations (add, rename, remove) with usage verification.
/// </summary>
public sealed partial class LocationsViewModel : ObservableObject
{
    private readonly DocumentStore _store;

    [ObservableProperty]
    private LocationRow? _selectedLocation;

    [ObservableProperty]
    private string _newCode = string.Empty;

    [ObservableProperty]
    private string _newName = string.Empty;

    [ObservableProperty]
    private string? _errorMessage;

    public ObservableCollection<LocationRow> Locations { get; } = [];

    public LocationsViewModel(DocumentStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
        LoadLocations();
    }

    private void LoadLocations()
    {
        Locations.Clear();
        foreach (var loc in _store.Current.Locations.Values.OrderBy(l => l.Code, StringComparer.OrdinalIgnoreCase))
        {
            Locations.Add(new LocationRow(loc.Code, loc.Name));
        }
    }

    [RelayCommand]
    private void Add()
    {
        ErrorMessage = null;
        var code = NewCode.Trim();
        var name = NewName.Trim();

        if (string.IsNullOrWhiteSpace(code))
        {
            ErrorMessage = SchematicStrings.ErrLocationCodeEmpty;
            return;
        }

        if (_store.Current.Locations.ContainsKey(code))
        {
            ErrorMessage = SchematicStrings.Format(SchematicStrings.ErrLocationExists, code);
            return;
        }

        var result = _store.Execute(new AddLocation(new Location(code, name)));
        if (!result.Succeeded)
        {
            ErrorMessage = string.Join("; ", result.Errors.Select(e => e.Message));
            return;
        }

        Locations.Add(new LocationRow(code, name));
        NewCode = string.Empty;
        NewName = string.Empty;
    }

    [RelayCommand]
    private void Remove(LocationRow? row)
    {
        ErrorMessage = null;
        var target = row ?? SelectedLocation;
        if (target is null)
        {
            return;
        }

        var devicesUsing = _store.Current.Devices.Values
            .Where(d => string.Equals(d.Location, target.Code, StringComparison.OrdinalIgnoreCase))
            .Select(d => d.Tag)
            .ToList();

        if (devicesUsing.Count > 0)
        {
            ErrorMessage = SchematicStrings.Format(SchematicStrings.ErrLocationInUse, target.Code, string.Join(", ", devicesUsing));
            return;
        }

        var result = _store.Execute(new RemoveLocation(target.Code));
        if (!result.Succeeded)
        {
            ErrorMessage = string.Join("; ", result.Errors.Select(e => e.Message));
            return;
        }

        Locations.Remove(target);
    }
}

