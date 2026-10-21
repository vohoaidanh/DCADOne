// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Model;

namespace Dcad.App.ViewModels;

/// <summary>
/// Device manager grid (M5-T5): a thin adapter over whatever grid control renders <see cref="Rows"/>
/// (ADR 0008 - ProDataGrid, with an Avalonia DataGrid fallback if ever needed), kept independent of
/// that control so it is testable without a UI (docs/11-agent-guide.md section 3). Every cell edit and
/// every pasted cell becomes an <see cref="UpdateDevice"/> command run on the open project's
/// <see cref="DocumentStore"/>, so undo/redo already works for free (the M5-T5 "done when").
/// </summary>
public sealed partial class DeviceGridViewModel : ObservableObject
{
    private readonly ProjectSessionViewModel _session;
    private DocumentStore? _attachedStore;

    public DeviceGridViewModel(ProjectSessionViewModel session)
    {
        _session = session;
        _session.PropertyChanged += OnSessionPropertyChanged;
        AttachStore(_session.Store);
    }

    public ObservableCollection<DeviceRowViewModel> Rows { get; } = [];

    [ObservableProperty]
    private string? _lastError;

    /// <summary>
    /// Applies TSV text (one line per row, columns in grid order: Tag, Description, Part, Location,
    /// Parent) starting at <paramref name="startRowIndex"/>, one <see cref="UpdateDevice"/> command per
    /// changed cell. Pasted lines beyond the last existing row are ignored: this grid only edits
    /// devices that already exist (creating one is M5-T6's job).
    /// </summary>
    public IReadOnlyList<string> PasteRows(int startRowIndex, string clipboardText)
    {
        ArgumentNullException.ThrowIfNull(clipboardText);
        var errors = new List<string>();
        if (_attachedStore is null)
        {
            errors.Add("No open project.");
            return errors;
        }

        // Snapshot the target rows before editing: committing a cell fires DocumentChanged, which
        // rebuilds Rows (possibly reordering it, since rows are sorted by tag) - indexing the live
        // Rows collection again for the next pasted line would then hit the wrong row.
        var targetRows = Rows.ToList();
        var lines = clipboardText.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            if (lines[i].Length == 0 && i == lines.Length - 1)
            {
                break; // trailing newline from the clipboard, not an empty row to apply
            }

            var rowIndex = startRowIndex + i;
            if (rowIndex < 0 || rowIndex >= targetRows.Count)
            {
                break;
            }

            var cells = lines[i].Split('\t');
            var row = targetRows[rowIndex];
            var cellErrors = new List<string>();

            // Each cell set below commits independently (its own UpdateDevice command, clearing
            // row.Error on success); a later column's success would otherwise erase an earlier
            // column's failure before it's observed, so each column's error is captured immediately.
            // Tag and Part are required fields with no sensible "set to empty" meaning, so (unlike
            // Description/Location/Parent) a blank pasted cell leaves them unchanged rather than
            // being rejected as invalid - the common spreadsheet convention for a blank cell.
            SetCell(row, cells, 0, "Tag", (r, v) => r.Tag = v, cellErrors, skipIfEmpty: true);
            SetCell(row, cells, 1, "Description", (r, v) => r.Description = v, cellErrors, skipIfEmpty: false);
            SetCell(row, cells, 2, "Part", (r, v) => r.Part = v, cellErrors, skipIfEmpty: true);
            SetCell(row, cells, 3, "Location", (r, v) => r.Location = v, cellErrors, skipIfEmpty: false);
            SetCell(row, cells, 4, "Parent", (r, v) => r.Parent = v, cellErrors, skipIfEmpty: false);

            if (cellErrors.Count > 0)
            {
                errors.Add($"Row {rowIndex + 1} ({row.Tag}): {string.Join(", ", cellErrors)}");
            }
        }

        return errors;
    }

    private static void SetCell(DeviceRowViewModel row, string[] cells, int columnIndex, string columnLabel, Action<DeviceRowViewModel, string> setter, List<string> errors, bool skipIfEmpty)
    {
        if (cells.Length <= columnIndex || (skipIfEmpty && cells[columnIndex].Length == 0))
        {
            return;
        }

        setter(row, cells[columnIndex]);
        if (row.Error is { } error)
        {
            errors.Add($"{columnLabel}: {error}");
        }
    }

    /// <summary>Resolves a parent column's typed tag text to a device id (empty text clears the parent).</summary>
    internal bool TryResolveParentTag(string tagText, DeviceId selfId, out DeviceId? parentId, out string? error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(tagText))
        {
            parentId = null;
            return true;
        }

        if (_attachedStore is not { } store)
        {
            parentId = null;
            error = "No open project.";
            return false;
        }

        var trimmed = tagText.Trim();
        Device? match = null;
        foreach (var candidate in store.Current.Devices.Values)
        {
            if (string.Equals(candidate.Tag, trimmed, StringComparison.Ordinal))
            {
                match = candidate;
                break;
            }
        }

        if (match is null)
        {
            parentId = null;
            error = $"No device with tag '{trimmed}'.";
            return false;
        }

        if (match.Id == selfId)
        {
            parentId = null;
            error = "A device cannot be its own parent.";
            return false;
        }

        parentId = match.Id;
        return true;
    }

    /// <summary>Applies <paramref name="mutate"/> to the current <see cref="Device"/> and runs the result as an <see cref="UpdateDevice"/> command.</summary>
    internal bool TryCommit(DeviceId id, Func<Device, (Device? Updated, string? Error)> mutate, out string? error)
    {
        if (_attachedStore is not { } store)
        {
            error = "No open project.";
            return false;
        }

        if (!store.Current.Devices.TryGetValue(id, out var device))
        {
            error = "Device not found.";
            return false;
        }

        var (updated, mutateError) = mutate(device);
        if (updated is null)
        {
            error = mutateError ?? "Invalid value.";
            return false;
        }

        var result = store.Execute(new UpdateDevice(updated));
        if (!result.Succeeded)
        {
            error = string.Join("; ", result.Errors.Select(e => e.Message));
            return false;
        }

        error = null;
        return true;
    }

    private void OnSessionPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ProjectSessionViewModel.Store))
        {
            AttachStore(_session.Store);
        }
    }

    private void AttachStore(DocumentStore? store)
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
        Rows.Clear();
        LastError = null;
        if (_attachedStore is not { } store)
        {
            return;
        }

        foreach (var device in store.Current.Devices.Values.OrderBy(d => d.Tag, StringComparer.Ordinal))
        {
            var parentTag = device.ParentId is { } parentId && store.Current.Devices.TryGetValue(parentId, out var parent)
                ? parent.Tag
                : string.Empty;
            var row = new DeviceRowViewModel(this, device.Id);
            row.LoadFrom(device.Tag, device.Description, device.PartId.Value, device.Location ?? string.Empty, parentTag);
            Rows.Add(row);
        }
    }
}
