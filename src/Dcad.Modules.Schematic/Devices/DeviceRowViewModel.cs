// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.Core;
using Dcad.Core.Model;

namespace Dcad.Modules.Schematic.Devices;

/// <summary>
/// One row of the device manager grid (M5-T5). A cell edit calls back into the owning
/// <see cref="DeviceGridViewModel"/>, which turns it into an <c>UpdateDevice</c> command - the grid
/// itself never touches the document (docs/11-agent-guide.md rule 2). <see cref="Error"/> holds the
/// reason the last edit was rejected (invalid part id, unknown parent tag, an invariant violation...);
/// the row's value is left as typed rather than silently reverted, so the user can see and fix it.
/// </summary>
public sealed partial class DeviceRowViewModel : ObservableObject
{
    private readonly DeviceGridViewModel _owner;
    private bool _loading;

    internal DeviceRowViewModel(DeviceGridViewModel owner, DeviceId id)
    {
        _owner = owner;
        Id = id;
    }

    public DeviceId Id { get; }

    [ObservableProperty]
    private string _tag = string.Empty;

    [ObservableProperty]
    private string _description = string.Empty;

    [ObservableProperty]
    private string _part = string.Empty;

    [ObservableProperty]
    private string _location = string.Empty;

    [ObservableProperty]
    private string _parent = string.Empty;

    [ObservableProperty]
    private string? _error;

    [ObservableProperty]
    private string _statusGlyph = string.Empty;

    [ObservableProperty]
    private string? _statusDetail;

    /// <summary>"◇" when the device's part stands in for a real one (SF-07); empty otherwise.</summary>
    [ObservableProperty]
    private string _genericMark = string.Empty;

    [ObservableProperty]
    private string? _genericTip;

    /// <summary>Resets the row's displayed values from the model without re-triggering a commit.</summary>
    internal void LoadFrom(string tag, string description, string part, string location, string parent)
    {
        _loading = true;
        try
        {
            Tag = tag;
            Description = description;
            Part = part;
            Location = location;
            Parent = parent;
            Error = null;
        }
        finally
        {
            _loading = false;
        }
    }

    partial void OnTagChanged(string value) => Commit(d => DeviceGridViewModel.ApplyTag(d, value));

    partial void OnDescriptionChanged(string value) => Commit(d => DeviceGridViewModel.ApplyDescription(d, value));

    partial void OnPartChanged(string value) => Commit(d => DeviceGridViewModel.ApplyPart(d, value));

    partial void OnLocationChanged(string value) => Commit(d => DeviceGridViewModel.ApplyLocation(d, value));

    partial void OnParentChanged(string value) => Commit(d => _owner.ApplyParent(d, value));

    private void Commit(Func<Device, (Device? Updated, string? Error)> mutate)
    {
        if (_loading)
        {
            return;
        }

        Error = _owner.TryCommit(Id, mutate, out var error) ? null : error;
    }
}
