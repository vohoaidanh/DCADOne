// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Project;
using Dcad.Core.Model;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>One location of the Locations dialog (PR-04, CR-23): its code and name, edited in place, and how many devices use it.</summary>
public sealed partial class LocationRow : ObservableObject
{
    [ObservableProperty]
    private string _code;

    [ObservableProperty]
    private string _name;

    public LocationRow(string code, string name, int devices)
    {
        _code = code;
        _name = name;
        OriginalCode = code;
        Devices = devices;
    }

    /// <summary>The code the project has (the row's code may be being edited).</summary>
    public string OriginalCode { get; }

    public int Devices { get; }
}

/// <summary>
/// The Locations dialog (PR-04, SR-DEV-13, CR-23): the project's locations - add, edit a code (its devices follow) or a name in
/// place, see how many devices use each, remove one (the devices that use it move to another or to none, one step), and keep
/// the list as the one every new project starts with (<see cref="IUiHost.NewProjectDefaults"/>) or add that list's missing ones.
/// </summary>
public sealed partial class LocationsViewModel : ObservableObject
{
    private readonly DocumentStore _store;
    private readonly IUiHost? _host;
    private bool _loading;

    [ObservableProperty]
    private LocationRow? _selectedLocation;

    [ObservableProperty]
    private string _newCode = string.Empty;

    [ObservableProperty]
    private string _newName = string.Empty;

    [ObservableProperty]
    private string? _errorMessage;

    [ObservableProperty]
    private string? _notice;

    /// <summary>A location in use being removed: the question "move its devices to…" shows until it is answered.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRemoving), nameof(RemovingText))]
    private LocationRow? _removing;

    [ObservableProperty]
    private int _moveToIndex;

    public LocationsViewModel(DocumentStore store, IUiHost? host = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
        _host = host;
        LoadLocations();
    }

    public ObservableCollection<LocationRow> Locations { get; } = [];

    public bool IsRemoving => Removing is not null;

    public string RemovingText => Removing is { } row ? SchematicStrings.Format(SchematicStrings.LocationsMoveTo, UsersOf(row.OriginalCode), row.OriginalCode) : string.Empty;

    /// <summary>Where the devices of the removed location go: none, or another location.</summary>
    public IReadOnlyList<string> MoveToChoices { get; private set; } = [];

    /// <summary>Whether the app keeps a company list (the "Use for new projects" button).</summary>
    public bool CanUseDefaults => _host is not null;

    private void LoadLocations()
    {
        _loading = true;
        foreach (var row in Locations)
        {
            row.PropertyChanged -= OnRowChanged;
        }

        Locations.Clear();
        var used = _store.Current.Devices.Values.Where(d => d.Location is not null).GroupBy(d => d.Location!, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
        foreach (var location in _store.Current.Locations.Values.OrderBy(l => l.Code, StringComparer.OrdinalIgnoreCase))
        {
            var row = new LocationRow(location.Code, location.Name, used.GetValueOrDefault(location.Code));
            row.PropertyChanged += OnRowChanged;
            Locations.Add(row);
        }

        _loading = false;
    }

    /// <summary>A code or a name edited in place: one step each; a code its devices follow (<see cref="RenameLocation"/>).</summary>
    private void OnRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_loading || sender is not LocationRow row || !_store.Current.Locations.TryGetValue(row.OriginalCode, out var location))
        {
            return;
        }

        ErrorMessage = null;
        if (e.PropertyName == nameof(LocationRow.Code))
        {
            var code = row.Code.Trim();
            if (code.Length == 0)
            {
                ErrorMessage = SchematicStrings.ErrLocationCodeEmpty;
            }
            else if (code != row.OriginalCode && _store.Current.Locations.ContainsKey(code))
            {
                ErrorMessage = SchematicStrings.Format(SchematicStrings.ErrLocationExists, code);
            }
            else if (code != row.OriginalCode)
            {
                Report(_store.Execute(new RenameLocation(row.OriginalCode, code)));
            }
        }
        else if (e.PropertyName == nameof(LocationRow.Name) && row.Name.Trim() != location.Name)
        {
            Report(_store.Execute(new UpdateLocation(location with { Name = row.Name.Trim() })));
        }

        LoadLocations(); // the project's values again (a refused edit shows what is kept)
    }

    [RelayCommand]
    private void Add()
    {
        ErrorMessage = null;
        var code = NewCode.Trim();
        if (code.Length == 0)
        {
            ErrorMessage = SchematicStrings.ErrLocationCodeEmpty;
            return;
        }

        if (_store.Current.Locations.ContainsKey(code))
        {
            ErrorMessage = SchematicStrings.Format(SchematicStrings.ErrLocationExists, code);
            return;
        }

        if (Report(_store.Execute(new AddLocation(new Location(code, NewName.Trim())))))
        {
            NewCode = string.Empty;
            NewName = string.Empty;
            LoadLocations();
        }
    }

    /// <summary>A location no device uses goes at once; one in use asks where its devices go (<see cref="ConfirmRemove"/>).</summary>
    [RelayCommand]
    private void Remove(LocationRow? row)
    {
        ErrorMessage = null;
        if ((row ?? SelectedLocation) is not { } target)
        {
            return;
        }

        if (UsersOf(target.OriginalCode) == 0) // counted now: the project may have changed since the list was read
        {
            Report(_store.Execute(new RemoveLocation(target.OriginalCode)));
            LoadLocations();
            return;
        }

        MoveToChoices = [SchematicStrings.DesignNoLocation, .. Locations.Where(l => l != target).Select(l => l.OriginalCode)];
        OnPropertyChanged(nameof(MoveToChoices));
        MoveToIndex = 0;
        Removing = target;
    }

    /// <summary>The location in use goes, its devices to the chosen one (or none) - one step.</summary>
    [RelayCommand]
    private void ConfirmRemove()
    {
        if (Removing is not { } target)
        {
            return;
        }

        var to = MoveToIndex > 0 && MoveToIndex < MoveToChoices.Count ? MoveToChoices[MoveToIndex] : null;
        var commands = _store.Current.Devices.Values
            .Where(d => d.Location == target.OriginalCode)
            .Select(IDocumentCommand (d) => new UpdateDevice(d with { Location = to }))
            .Append(new RemoveLocation(target.OriginalCode))
            .ToList();
        Removing = null;
        Report(_store.Execute(new Transaction(SchematicStrings.Format(SchematicStrings.UndoRemoveLocation, target.OriginalCode), commands)));
        LoadLocations();
    }

    [RelayCommand]
    private void CancelRemove() => Removing = null;

    /// <summary>CR-23: this list is the one every new project starts with.</summary>
    [RelayCommand]
    private void UseForNewProjects()
    {
        if (_host is null)
        {
            return;
        }

        var list = ValueList.From(_store.Current.Locations.Values.OrderBy(l => l.Code, StringComparer.OrdinalIgnoreCase));
        _host.NewProjectDefaults = _host.NewProjectDefaults with { Locations = list };
        Notice = SchematicStrings.Format(SchematicStrings.LocationsSavedDefault, list.Count);
    }

    /// <summary>CR-23: the default list's locations the project lacks are added - one step; the project's own stay.</summary>
    [RelayCommand]
    private void AddDefaults()
    {
        ErrorMessage = null;
        var defaults = _host?.NewProjectDefaults.Locations ?? ValueList.From(DefaultLocations.All.Values);
        var missing = defaults.Where(l => !_store.Current.Locations.ContainsKey(l.Code)).Select(IDocumentCommand (l) => new AddLocation(l)).ToList();
        if (missing.Count == 0)
        {
            Notice = SchematicStrings.LocationsNothingMissing;
            return;
        }

        Report(_store.Execute(new Transaction(SchematicStrings.UndoAddDefaultLocations, missing)));
        LoadLocations();
    }

    private int UsersOf(string code) => _store.Current.Devices.Values.Count(d => d.Location == code);

    private bool Report(CommandResult result)
    {
        if (!result.Succeeded)
        {
            ErrorMessage = string.Join("; ", result.Errors.Select(e => e.Message));
        }

        return result.Succeeded;
    }
}
