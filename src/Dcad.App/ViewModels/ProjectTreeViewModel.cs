// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Commands;

namespace Dcad.App.ViewModels;

/// <summary>
/// The Project panel (M5-T7): the open project's sheets (by number) and devices (by tag), kept in step
/// with the document. Opening a sheet and placing a device are delegated to the shell, which owns the
/// sheet tabs and the active sheet.
/// </summary>
public sealed partial class ProjectTreeViewModel : ObservableObject
{
    private readonly ProjectSessionViewModel _session;
    private readonly Action<SheetId> _openSheet;
    private readonly Action<DeviceId> _placeDevice;
    private DocumentStore? _attachedStore;

    public ProjectTreeViewModel(ProjectSessionViewModel session, Action<SheetId> openSheet, Action<DeviceId> placeDevice)
    {
        ArgumentNullException.ThrowIfNull(session);
        _session = session;
        _openSheet = openSheet;
        _placeDevice = placeDevice;
        _session.PropertyChanged += OnSessionPropertyChanged;
        Attach(_session.Store);
    }

    public ObservableCollection<SheetItem> Sheets { get; } = [];

    public ObservableCollection<DeviceItem> Devices { get; } = [];

    [RelayCommand]
    private void OpenSheet(SheetItem? sheet)
    {
        if (sheet is not null)
        {
            _openSheet(sheet.Id);
        }
    }

    [RelayCommand]
    private void PlaceDevice(DeviceItem? device)
    {
        if (device is not null)
        {
            _placeDevice(device.Id);
        }
    }

    private void OnSessionPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ProjectSessionViewModel.Store))
        {
            Attach(_session.Store);
        }
    }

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

    private void OnDocumentChanged(object? sender, DocumentChangedEventArgs e) => Refresh();

    private void Refresh()
    {
        var document = _attachedStore?.Current;
        Replace(Sheets, document?.Sheets.Values
            .OrderBy(s => s.Number)
            .Select(s => new SheetItem(s.Id, string.IsNullOrWhiteSpace(s.Title) ? $"{s.Number}" : $"{s.Number}  {s.Title}")) ?? []);
        Replace(Devices, document?.Devices.Values
            .OrderBy(d => d.Tag, StringComparer.Ordinal)
            .Select(d => new DeviceItem(d.Id, string.IsNullOrWhiteSpace(d.Description) ? d.Tag : $"{d.Tag}  {d.Description}")) ?? []);
    }

    private static void Replace<T>(ObservableCollection<T> target, IEnumerable<T> items)
    {
        var list = items.ToList();
        if (target.SequenceEqual(list))
        {
            return;
        }

        target.Clear();
        foreach (var item in list)
        {
            target.Add(item);
        }
    }
}
