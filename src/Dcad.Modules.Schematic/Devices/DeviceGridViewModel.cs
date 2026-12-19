// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Devices;

/// <summary>
/// Device manager grid (M5-T5): a thin adapter over whatever grid control renders <see cref="Rows"/>
/// (ADR 0008 - ProDataGrid, with an Avalonia DataGrid fallback if ever needed), kept independent of
/// that control so it is testable without a UI (docs/11-agent-guide.md section 3). A cell edit becomes
/// an <see cref="UpdateDevice"/> command; a paste becomes one <see cref="Transaction"/> (one undo step,
/// all or nothing), so undo/redo already works (the M5-T5 "done when"). The Schematic module's Devices table
/// (SC-DOC-02): one per open tab, following the host's open project and shared selection, released when the tab
/// closes (<see cref="Dispose"/>); a hidden tab catches up once when shown again (<see cref="IsShown"/>).
/// </summary>
public sealed partial class DeviceGridViewModel : ObservableObject, IDisposable, IVisibilityAware
{
    private const int TagColumn = 0;
    private const int DescriptionColumn = 1;
    private const int PartColumn = 2;
    private const int LocationColumn = 3;
    private const int ParentColumn = 4;

    private readonly IUiHost _host;
    // Tags are unique case-insensitively (DocumentValidator), so a parent typed as "k1" finds "K1".
    private readonly Dictionary<string, DeviceId> _idByTag = new(StringComparer.OrdinalIgnoreCase);
    private DocumentStore? _attachedStore;
    private bool _isShown = true;
    private bool _stale;

    /// <param name="host">The open project and the shared selection (M5-T9) the grid's row selection publishes to and mirrors.</param>
    /// <summary>The module's settings (the table's column layout, CR-31 <see cref="Electrical.TableLayout"/>).</summary>
    public IModuleSettings Settings => _host.Settings;

    public DeviceGridViewModel(IUiHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;
        _host.StoreChanged += OnStoreChanged;
        _host.Selection.Changed += OnSharedSelectionChanged;
        AttachStore(_host.Store);
        Mirror(_host.Selection.Devices);
    }

    /// <summary>Whether the table's tab is on screen (<see cref="IVisibilityAware"/>, said by the shell; true without a
    /// tab). A hidden table does not follow edits; shown again, it catches up and re-mirrors the shared selection.</summary>
    public bool IsShown
    {
        get => _isShown;
        set
        {
            _isShown = value;
            if (!value)
            {
                return;
            }

            if (_stale)
            {
                Refresh();
            }

            // A hidden grid does not mirror (no row scan, no grid control update per click elsewhere): catch up once.
            Mirror(_host.Selection.Devices);
        }
    }

    /// <summary>RP-04 *Export…*: the shell's Export tables with the device list ticked.</summary>
    public void Export() => _host.RunCommand($"EXPORTTABLES {Engine.Reports.ReportIds.Devices}");

    public void Dispose()
    {
        _host.StoreChanged -= OnStoreChanged;
        _host.Selection.Changed -= OnSharedSelectionChanged;
        AttachStore(null);
    }

    /// <summary>The rows selected in the grid: picked by the user (<see cref="SelectRows"/>) or mirrored from another view.</summary>
    public IReadOnlyList<DeviceRowViewModel> SelectedRows { get; private set; } = [];

    /// <summary>Another view changed the selection; the view re-selects <see cref="SelectedRows"/> in the grid control.</summary>
    public event EventHandler? SelectionMirrored;

    /// <summary>The user selected <paramref name="rows"/> in the grid: they become the shared selection.</summary>
    public void SelectRows(IEnumerable<DeviceRowViewModel> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);
        SelectedRows = rows.ToList();
        _host.Selection.SelectEntities(SelectedRows.Select(r => r.Id), [], origin: this);
    }

    private void OnSharedSelectionChanged(object? sender, EventArgs e)
    {
        if (_isShown && !ReferenceEquals(_host.Selection.ChangeOrigin, this))
        {
            Mirror(_host.Selection.Devices);
        }
    }

    private void Mirror(IReadOnlySet<DeviceId> devices)
    {
        var rows = Rows.Where(r => devices.Contains(r.Id)).ToList();
        if (rows.SequenceEqual(SelectedRows))
        {
            return;
        }

        SelectedRows = rows;
        SelectionMirrored?.Invoke(this, EventArgs.Empty);
    }

    public ObservableCollection<DeviceRowViewModel> Rows { get; } = [];

    [ObservableProperty]
    private string? _lastError;

    /// <summary>CR-25: the filter box - a row shows when any of its texts contains it (case ignored); empty = all.</summary>
    [ObservableProperty]
    private string _filterText = string.Empty;

    /// <summary>CR-25: rows grouped by their location.</summary>
    [ObservableProperty]
    private bool _groupByLocation;

    /// <summary>Whether <paramref name="row"/> passes <see cref="FilterText"/>.</summary>
    public bool Matches(DeviceRowViewModel row)
    {
        ArgumentNullException.ThrowIfNull(row);
        var text = FilterText.Trim();
        return text.Length == 0
            || new[] { row.Tag, row.Description, row.Part, row.Location, row.Parent }.Any(v => v.Contains(text, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Applies TSV text (one line per row, columns in grid order: Tag, Description, Part, Location,
    /// Parent) starting at <paramref name="startRowIndex"/>. Every cell is validated first; if any is
    /// invalid nothing is applied and the errors are returned (and shown in <see cref="LastError"/>).
    /// Otherwise all changes run as a single <see cref="Transaction"/>, so one undo reverts the paste.
    /// Lines beyond the last existing row are ignored: this grid only edits existing devices (creating
    /// one is M5-T6's job). A blank (or whitespace-only) Tag/Part cell leaves that field unchanged - a
    /// required field has no "set to empty" meaning; a blank Description/Location/Parent cell clears it.
    /// </summary>
    public IReadOnlyList<string> PasteRows(int startRowIndex, string clipboardText)
    {
        ArgumentNullException.ThrowIfNull(clipboardText);
        if (_attachedStore is not { } store)
        {
            return Report([SchematicStrings.TableNoProject]);
        }

        var errors = new List<string>();
        var commands = new List<IDocumentCommand>();
        var changedDevices = 0;
        var lines = clipboardText.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            if (lines[i].Length == 0 && i == lines.Length - 1)
            {
                break; // trailing newline from the clipboard, not an empty row to apply
            }

            var rowIndex = startRowIndex + i;
            if (rowIndex < 0 || rowIndex >= Rows.Count)
            {
                break;
            }

            var id = Rows[rowIndex].Id;
            if (!store.Current.Devices.TryGetValue(id, out var original))
            {
                continue;
            }

            var cells = lines[i].Split('\t');
            var cellErrors = new List<string>();
            var draft = original;
            draft = ApplyCell(draft, cells, TagColumn, SchematicStrings.DeviceColumnTag, skipIfBlank: true, cellErrors, ApplyTag);
            draft = ApplyCell(draft, cells, DescriptionColumn, SchematicStrings.DeviceColumnDescription, skipIfBlank: false, cellErrors, ApplyDescription);
            draft = ApplyCell(draft, cells, PartColumn, SchematicStrings.DeviceColumnPart, skipIfBlank: true, cellErrors, ApplyPart);
            draft = ApplyCell(draft, cells, LocationColumn, SchematicStrings.DeviceColumnLocation, skipIfBlank: false, cellErrors, ApplyLocation);
            draft = ApplyCell(draft, cells, ParentColumn, SchematicStrings.DeviceColumnParent, skipIfBlank: false, cellErrors, (d, v) => ApplyParent(d, v));

            if (cellErrors.Count > 0)
            {
                errors.Add(SchematicStrings.Format(SchematicStrings.TableRowErrors, rowIndex + 1, original.Tag, string.Join(", ", cellErrors)));
            }
            else if (draft != original)
            {
                commands.AddRange(UpdateCommands(original, draft));
                changedDevices++;
            }
        }

        if (errors.Count > 0)
        {
            return Report(errors);
        }

        if (commands.Count == 0)
        {
            return Report([]);
        }

        var result = store.Execute(new Transaction(SchematicStrings.Format(SchematicStrings.UndoPasteDevices, changedDevices), commands));
        return Report(result.Succeeded ? [] : result.Errors.Select(e => e.Message).ToList());
    }

    /// <summary>CR-06: deletes the selected devices from the project - their symbols on every page and their wires with
    /// them - as one undo step. False when nothing is selected or the edit was refused (said in <see cref="LastError"/>).</summary>
    public bool DeleteSelected()
    {
        if (_attachedStore is not { } store)
        {
            return false;
        }

        var commands = SelectedRows.Select(r => r.Id).Distinct().Where(store.Current.Devices.ContainsKey)
            .Select(IDocumentCommand (id) => new DeleteDevice(id)).ToList();
        if (commands.Count == 0)
        {
            return false;
        }

        var result = store.Execute(new Transaction(SchematicStrings.Format(SchematicStrings.UndoDeleteDevices, commands.Count), commands));
        LastError = result.Succeeded ? null : string.Join("; ", result.Errors.Select(e => e.Message));
        return result.Succeeded;
    }

    internal static (Device? Updated, string? Error) ApplyTag(Device device, string value) =>
        (device with { Tag = value.Trim() }, null);

    internal static (Device? Updated, string? Error) ApplyDescription(Device device, string value) =>
        (device with { Description = value }, null);

    internal static (Device? Updated, string? Error) ApplyPart(Device device, string value) =>
        PartId.TryParse(value, out var partId)
            ? (device with { Parts = DeviceParts.Only(partId) }, null)
            : (null, $"'{value}' is not a valid part id (expected 'manufacturer/mpn').");

    internal static (Device? Updated, string? Error) ApplyLocation(Device device, string value) =>
        (device with { Location = string.IsNullOrWhiteSpace(value) ? null : value.Trim() }, null);

    /// <summary>Sets the parent from the typed tag text (blank clears it), resolved against the open project's devices.</summary>
    internal (Device? Updated, string? Error) ApplyParent(Device device, string tagText)
    {
        if (string.IsNullOrWhiteSpace(tagText))
        {
            return (device with { ParentId = null }, null);
        }

        var trimmed = tagText.Trim();
        if (!_idByTag.TryGetValue(trimmed, out var parentId))
        {
            return (null, SchematicStrings.Format(SchematicStrings.TableNoDeviceTagged, trimmed));
        }

        return parentId == device.Id
            ? (null, "A device cannot be its own parent.")
            : (device with { ParentId = parentId }, null);
    }

    /// <summary>Applies <paramref name="mutate"/> to the current <see cref="Device"/> and runs the result as an <see cref="UpdateDevice"/> command.</summary>
    internal bool TryCommit(DeviceId id, Func<Device, (Device? Updated, string? Error)> mutate, out string? error)
    {
        if (_attachedStore is not { } store)
        {
            error = SchematicStrings.TableNoProject;
            return false;
        }

        if (!store.Current.Devices.TryGetValue(id, out var device))
        {
            error = SchematicStrings.TableNoDevice;
            return false;
        }

        var (updated, mutateError) = mutate(device);
        if (updated is null)
        {
            error = mutateError ?? SchematicStrings.TableInvalidValue;
            return false;
        }

        var commands = UpdateCommands(device, updated).ToList();
        var result = store.Execute(commands.Count == 1 ? commands[0] : new Transaction(SchematicStrings.Format(SchematicStrings.UndoEdit, device.Tag), commands));
        if (!result.Succeeded)
        {
            error = string.Join("; ", result.Errors.Select(e => e.Message));
            return false;
        }

        error = null;
        return true;
    }

    /// <summary>
    /// An edited device as commands: a tag change runs as <see cref="RenameDeviceTag"/> (which also renames the
    /// connector tags that follow the default "TAG.PORT" pattern), every other change as <see cref="UpdateDevice"/>.
    /// </summary>
    internal static IEnumerable<IDocumentCommand> UpdateCommands(Device original, Device updated)
    {
        if (updated.Tag == original.Tag)
        {
            yield return new UpdateDevice(updated);
            yield break;
        }

        if (updated with { Tag = original.Tag } is var rest && rest != original)
        {
            yield return new UpdateDevice(rest);
        }

        yield return new RenameDeviceTag(original.Id, updated.Tag);
    }

    private static Device ApplyCell(
        Device draft,
        string[] cells,
        int column,
        string label,
        bool skipIfBlank,
        List<string> errors,
        Func<Device, string, (Device? Updated, string? Error)> apply)
    {
        if (cells.Length <= column || (skipIfBlank && string.IsNullOrWhiteSpace(cells[column])))
        {
            return draft;
        }

        var (updated, error) = apply(draft, cells[column]);
        if (updated is null)
        {
            errors.Add($"{label}: {error}");
            return draft;
        }

        return updated;
    }

    private List<string> Report(List<string> errors)
    {
        LastError = errors.Count switch
        {
            0 => null,
            1 => SchematicStrings.Format(SchematicStrings.MsgPasteFailed, errors[0]),
            _ => SchematicStrings.Format(SchematicStrings.MsgPasteFailedMore, errors[0], errors.Count - 1),
        };
        return errors;
    }

    private void OnStoreChanged(object? sender, EventArgs e) => AttachStore(_host.Store);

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

        LastError = null;
        Refresh();
    }

    /// <summary>Rows show device fields (tag, description, part, location, parent tag) and the status, so an edit that changes
    /// no device leaves the fields alone and only one that can change a status (SY-21) reads it again.</summary>
    private void OnDocumentChanged(object? sender, DocumentChangedEventArgs e)
    {
        if (e.Changes.Devices.IsEmpty)
        {
            if (DeviceStatus.MayChange(e))
            {
                if (_isShown)
                {
                    UpdateStatuses();
                }
                else
                {
                    _stale = true;
                }
            }

            return;
        }

        if (!_isShown)
        {
            _stale = true;
            return;
        }

        RefreshRows();
        if (DeviceStatus.MayChange(e)) // a text typed into a cell changes none, and they cost a walk over every wire and symbol
        {
            UpdateStatuses();
        }
    }

    private void UpdateStatuses()
    {
        if (_attachedStore is not { } store)
        {
            return;
        }

        var statuses = DeviceStatus.Of(store.Current, store.Context.Parts);
        foreach (var row in Rows)
        {
            if (statuses.TryGetValue(row.Id, out var status))
            {
                row.StatusGlyph = status.Glyph;
                row.StatusDetail = status.Detail;
            }

            var generic = store.Current.Devices.TryGetValue(row.Id, out var device) && DeviceParts.LacksPart(device);
            row.GenericMark = generic ? "◇" : string.Empty;
            row.GenericTip = generic ? SchematicStrings.DeviceNoRealPart : null;
        }
    }

    private void Refresh()
    {
        RefreshRows();
        UpdateStatuses();
    }

    /// <summary>
    /// Reconciles <see cref="Rows"/> with the document in place: an existing row object is updated
    /// (not recreated) and moved only if its sort position changed, so the grid keeps its selection and
    /// scroll position across an edit; rows are added/removed only for added/deleted devices.
    /// </summary>
    private void RefreshRows()
    {
        _stale = false;
        _idByTag.Clear();
        if (_attachedStore is not { } store)
        {
            Rows.Clear();
            return;
        }

        var devices = store.Current.Devices;
        foreach (var device in devices.Values)
        {
            _idByTag.TryAdd(device.Tag.Trim(), device.Id);
        }

        var existing = new Dictionary<DeviceId, DeviceRowViewModel>(Rows.Count);
        foreach (var row in Rows)
        {
            existing[row.Id] = row;
        }

        var index = 0;
        foreach (var device in devices.Values.OrderBy(d => d.Tag, StringComparer.Ordinal))
        {
            var parentTag = device.ParentId is { } parentId && devices.TryGetValue(parentId, out var parent)
                ? parent.Tag
                : string.Empty;

            if (existing.Remove(device.Id, out var row))
            {
                if (index >= Rows.Count || !ReferenceEquals(Rows[index], row)) // looked for only when it moved: the rows are many
                {
                    Rows.Move(Rows.IndexOf(row), index);
                }
            }
            else
            {
                row = new DeviceRowViewModel(this, device.Id);
                Rows.Insert(index, row);
            }

            row.LoadFrom(device.Tag, device.Description, DeviceParts.MainText(device), device.Location ?? string.Empty, parentTag);
            index++;
        }

        foreach (var removed in existing.Values)
        {
            Rows.Remove(removed);
        }
    }
}
