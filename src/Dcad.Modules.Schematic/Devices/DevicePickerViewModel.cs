// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.Modules.Schematic.Devices;

/// <summary>One device in the device picker: its tag, description, part and how much of it is drawn.</summary>
public sealed record DeviceChoice(DeviceId Device, string Tag, string Description, string Part, string Placed, bool FullyPlaced)
{
    public override string ToString() => Tag;
}

/// <summary>
/// CR-20: Place device (SR-INS-01, PLACEDEVICE with nothing typed) picks the device in a list instead of asking for its tag:
/// every device of the project, those with pieces still to draw first, then by tag; <see cref="Filter"/> keeps the devices
/// matching all its terms (tag, description, part). <see cref="Accept"/> sets <see cref="Result"/>.
/// </summary>
public sealed partial class DevicePickerViewModel : ObservableObject
{
    private readonly List<(DeviceChoice Choice, string Haystack)> _all = [];

    [ObservableProperty]
    private string _filter = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AcceptCommand))]
    private DeviceChoice? _selectedDevice;

    public DevicePickerViewModel(ProjectDocument document, IPartCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(catalog);
        var symbols = document.Sheets.Values.SelectMany(s => s.Symbols.Values).ToLookup(s => s.DeviceId);
        foreach (var device in document.Devices.Values)
        {
            var drawn = symbols[device.Id].ToList();
            var roles = DeviceParts.TryMain(document, catalog, device, out var part) ? SymbolResolver.Roles(document, catalog, part) : [];
            var placed = roles.Count(r => drawn.Any(s => s.Function == r));
            var full = roles.Count > 0 ? placed == roles.Count : drawn.Count > 0;
            var status = drawn.Count == 0 ? SchematicStrings.DevicePickerNotPlaced
                : roles.Count > 1 ? SchematicStrings.Format(SchematicStrings.DevicePickerPlacedOf, placed, roles.Count)
                : SchematicStrings.DevicePickerPlaced;
            var choice = new DeviceChoice(device.Id, device.Tag, device.Description, DeviceParts.MainText(device), status, full);
            _all.Add((choice, $"{device.Tag} {device.Description} {DeviceParts.MainText(device)}"));
        }

        _all.Sort((a, b) => a.Choice.FullyPlaced != b.Choice.FullyPlaced
            ? a.Choice.FullyPlaced.CompareTo(b.Choice.FullyPlaced)
            : StringComparer.OrdinalIgnoreCase.Compare(a.Choice.Tag, b.Choice.Tag));
        ApplyFilter();
    }

    public ObservableCollection<DeviceChoice> Devices { get; } = [];

    /// <summary>The accepted device; null until <see cref="Accept"/> (or when cancelled).</summary>
    public DeviceId? Result { get; private set; }

    /// <summary>Raised by <see cref="Accept"/>; the dialog closes on it.</summary>
    public event EventHandler? Accepted;

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void Accept()
    {
        if (SelectedDevice is null)
        {
            return;
        }

        Result = SelectedDevice.Device;
        Accepted?.Invoke(this, EventArgs.Empty);
    }

    private bool HasSelection() => SelectedDevice is not null;

    partial void OnFilterChanged(string value) => ApplyFilter();

    private void ApplyFilter()
    {
        var terms = Filter.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        Devices.Clear();
        foreach (var (choice, haystack) in _all)
        {
            if (terms.All(t => haystack.Contains(t, StringComparison.OrdinalIgnoreCase)))
            {
                Devices.Add(choice);
            }
        }

        if (SelectedDevice is null || !Devices.Contains(SelectedDevice))
        {
            SelectedDevice = Devices.FirstOrDefault(); // Enter places the first: the next device still to draw
        }
    }
}
