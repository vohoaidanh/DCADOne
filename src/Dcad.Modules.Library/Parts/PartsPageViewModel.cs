// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Engine.Reports;
using Dcad.Modules.Library.PartEditor.Editing;
using Dcad.Modules.Library.Parts.Table;
using Dcad.Sdk.Library;
using Dcad.Sdk.Reports;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Library.Parts;

/// <summary>
/// P9 (EPLAN parts management, <c>PARTS</c>): the product-group tree on the left, the parts of the chosen group as a table
/// in the middle - the group's fields as columns, edited in place, many rows at once - and the selected part's detail on the
/// right, one tab per <see cref="IPartSectionContribution"/>. New part (in the chosen group, with its starting functions),
/// Copy from, Delete, Import and Export. The decisions are in <see cref="PartTable"/>, <see cref="PartCsv"/> and Core; this
/// keeps what is shown and saves what they give to the part's library.
/// </summary>
public sealed partial class PartsPageViewModel : ObservableObject, IVisibilityAware, IDisposable
{
    private readonly IUiHost _host;
    private readonly string _language;
    private bool _isShown = true;
    private bool _stale;
    private List<Part> _parts = [];

    [ObservableProperty]
    private PartGroupNode? _selectedGroup;

    [ObservableProperty]
    private string _search = string.Empty;

    [ObservableProperty]
    private PartRowViewModel? _selectedRow;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    private string? _message;

    [ObservableProperty]
    private bool _messageIsError;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NewTitle))]
    private bool _isCreating;

    [ObservableProperty]
    private bool _isCopying;

    [ObservableProperty]
    private string _newMaker = string.Empty;

    [ObservableProperty]
    private string _newNumber = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPendingDelete), nameof(DeleteQuestion))]
    private PartRowViewModel? _pendingDelete;

    [ObservableProperty]
    private string _findText = string.Empty;

    [ObservableProperty]
    private string _replaceText = string.Empty;

    [ObservableProperty]
    private int _replaceColumn;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasImport), nameof(ImportSummary), nameof(ImportAcceptText))]
    private PartImport? _import;

    public PartsPageViewModel(IUiHost host, string? language = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        _host = host;
        _language = language ?? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        _host.Library.Changed += OnLibraryChanged;
        Reload();
    }

    /// <summary>The tree's roots: "All parts", then the product groups by domain.</summary>
    public ObservableCollection<PartGroupNode> Groups { get; } = [];

    public IReadOnlyList<PartColumn> Columns { get; private set; } = [];

    /// <summary>Raised when the columns change (another group): the view builds its grid columns again.</summary>
    public event EventHandler? ColumnsChanged;

    public ObservableCollection<PartRowViewModel> Rows { get; } = [];

    /// <summary>The rows selected in the grid (the view sets them), for paste, fill down and replace.</summary>
    public IReadOnlyList<PartRowViewModel> SelectedRows { get; set; } = [];

    public ObservableCollection<PartDetailTab> Tabs { get; } = [];

    public ObservableCollection<PartImportRow> ImportRows { get; } = [];

    public bool HasMessage => Message is not null;

    public bool HasPendingDelete => PendingDelete is not null;

    public bool HasImport => Import is not null;

    public bool HasSelection => SelectedRow is not null;

    public bool IsEmpty => Rows.Count == 0;

    public string CountText => LibraryStrings.Format(LibraryStrings.PartsCount, Rows.Count);

    public string NewTitle => LibraryStrings.Format(IsCopying ? LibraryStrings.PartsCopyInGroup : LibraryStrings.PartsNewInGroup,
        IsCopying && SelectedRow is { } row ? row.Part.Id.Value : SelectedGroup?.Name ?? string.Empty);

    public string DeleteQuestion => PendingDelete is { } row
        ? LibraryStrings.Format(LibraryStrings.PartsDeleteQuestion, row.Part.Id.Value, _host.Library.SourceOf(row.Part.Id) ?? string.Empty)
        : string.Empty;

    public string ImportSummary => Import is not { } import ? string.Empty : import.Error ?? LibraryStrings.Format(
        LibraryStrings.PartsImportSummary,
        import.Rows.Count(r => r.Kind == PartImportKind.New),
        import.Rows.Count(r => r.Kind == PartImportKind.Changed),
        import.Rows.Count(r => r.Kind == PartImportKind.Same),
        import.Rows.Count(r => r.Kind == PartImportKind.Error));

    public string ImportAcceptText => LibraryStrings.Format(LibraryStrings.PartsImportAccept, Import?.ToSave.Count ?? 0);

    /// <summary>The formats a table is exported in: CSV, then the plugins' (xlsx).</summary>
    public IReadOnlyList<IReportRenderer> Formats => _host.ReportRenderers;

    public bool IsShown
    {
        get => _isShown;
        set
        {
            _isShown = value;
            if (value && _stale)
            {
                Reload();
            }
        }
    }

    private PartSectionContext Context => new(_host.Library.Catalog, _host.Library.AttributeDefs, _language);

    partial void OnSelectedGroupChanged(PartGroupNode? value)
    {
        IsCreating = false;
        Fill();
    }

    partial void OnSearchChanged(string value) => Fill();

    partial void OnSelectedRowChanged(PartRowViewModel? value)
    {
        OnPropertyChanged(nameof(HasSelection));
        ShowDetail();
    }

    /// <summary>One cell typed: the part changes and is saved, or the message says why not (the cell shows the part again).</summary>
    public bool SetCell(PartRowViewModel row, int column, string text)
    {
        ArgumentNullException.ThrowIfNull(row);
        ArgumentNullException.ThrowIfNull(text);
        var rows = Rows.Select(r => r.Part).ToList();
        return column >= 0 && column < Columns.Count && Apply(PartTable.Set(rows, Rows.IndexOf(row), Columns[column], text));
    }

    /// <summary>A block of cells from the clipboard, from the current cell on (one cell over the selected rows fills each).</summary>
    public bool Paste(string text, int row, int column)
    {
        ArgumentNullException.ThrowIfNull(text);
        var selected = SelectedRows.Select(r => Rows.IndexOf(r)).Where(i => i >= 0).ToList();
        return Apply(PartTable.Paste([.. Rows.Select(r => r.Part)], Columns, row, column, text, selected));
    }

    /// <summary>The first selected row's value of the column into the other selected rows.</summary>
    public bool FillDown(int column)
    {
        if (column < 0 || column >= Columns.Count)
        {
            return false;
        }

        var selected = SelectedRows.Select(r => Rows.IndexOf(r)).Where(i => i >= 0).ToList();
        return Apply(PartTable.FillDown([.. Rows.Select(r => r.Part)], selected, Columns[column]));
    }

    [RelayCommand]
    private void ReplaceAll()
    {
        if (ReplaceColumn < 0 || ReplaceColumn >= Columns.Count)
        {
            return;
        }

        var selected = SelectedRows.Count > 1 ? SelectedRows.Select(r => Rows.IndexOf(r)).Where(i => i >= 0).ToList() : [];
        Apply(PartTable.Replace([.. Rows.Select(r => r.Part)], selected, Columns[ReplaceColumn], FindText, ReplaceText));
    }

    [RelayCommand]
    private void StartNew()
    {
        IsCopying = false;
        (NewMaker, NewNumber) = (string.Empty, string.Empty);
        IsCreating = true;
    }

    [RelayCommand]
    private void StartCopy()
    {
        if (SelectedRow is not { } row)
        {
            return;
        }

        IsCopying = true;
        (NewMaker, NewNumber) = (row.Part.Manufacturer, row.Part.Mpn + "-copy");
        IsCreating = true;
        OnPropertyChanged(nameof(NewTitle));
    }

    [RelayCommand]
    private void CancelNew() => IsCreating = false;

    /// <summary>A new part in the chosen group with its starting functions, or a copy of the selected part (every field but
    /// id, maker and part number); saved to the first library of the user's own.</summary>
    [RelayCommand]
    private void Create()
    {
        if (PartStarts.IdFor(NewMaker, NewNumber) is not { } id)
        {
            Show(LibraryStrings.PartsNoId, error: true);
            return;
        }

        if (_parts.Any(p => p.Id == id))
        {
            Show(LibraryStrings.Format(LibraryStrings.PartsExists, id.Value), error: true);
            return;
        }

        var catalog = _host.Library.Catalog;
        var group = SelectedGroup?.Id ?? ProductGroupId.Generic;
        Part part;
        if (IsCopying && SelectedRow is { } source)
        {
            part = source.Part with
            {
                Id = id,
                Manufacturer = NewMaker.Trim(),
                Mpn = NewNumber.Trim(),
                Revision = 1,
                SourceLibrary = null,
                Provenance = new Provenance("copy") { File = source.Part.Id.Value, License = source.Part.Provenance?.License },
            };
        }
        else
        {
            part = ProductGroups.NewPart(catalog, group, id, NewMaker, NewNumber);
        }

        if (Save([part], LibraryStrings.Format(LibraryStrings.PartsSavedOne, id.Value)))
        {
            IsCreating = false;
            Select(id);
        }
    }

    [RelayCommand]
    private void Delete()
    {
        if (SelectedRow is { } row)
        {
            PendingDelete = row;
        }
    }

    [RelayCommand]
    private void CancelDelete() => PendingDelete = null;

    [RelayCommand]
    private void ConfirmDelete()
    {
        if (PendingDelete is not { } row)
        {
            return;
        }

        PendingDelete = null;
        var id = row.Part.Id;
        if (Target(row.Part, isNew: false) is not { } source)
        {
            return;
        }

        var result = _host.Library.DeletePart(source, id);
        Show(result.Succeeded ? LibraryStrings.Format(LibraryStrings.PartsDeleted, id.Value) : result.Error ?? string.Empty, error: !result.Succeeded);
    }

    /// <summary>What importing <paramref name="text"/> would do; nothing is saved until <see cref="AcceptImportCommand"/>.</summary>
    public void PreviewImport(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var byId = _parts.ToDictionary(p => p.Id);
        Import = PartCsv.Read(text, _host.Library.Catalog, _host.Library.AttributeDefs, id => byId.GetValueOrDefault(id));
        ImportRows.Clear();
        foreach (var row in Import.Rows.Where(r => r.Kind != PartImportKind.Same))
        {
            ImportRows.Add(row);
        }
    }

    [RelayCommand]
    private void AcceptImport()
    {
        if (Import is not { } import)
        {
            return;
        }

        var parts = import.ToSave;
        if (parts.Count == 0 || Save(parts, LibraryStrings.Format(LibraryStrings.PartsSaved, parts.Count)))
        {
            CancelImport();
        }
    }

    [RelayCommand]
    private void CancelImport()
    {
        Import = null;
        ImportRows.Clear();
    }

    /// <summary>The rows shown (the chosen group's, filtered) written in <paramref name="renderer"/>'s format; the header row is
    /// the columns' keys, so the file comes back through Import.</summary>
    public void Export(Stream stream, IReportRenderer renderer, string fileName)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(renderer);
        var parts = Rows.Select(r => r.Part).ToList();
        var table = PartCsv.Table(parts, Columns);
        var report = new LocalizedReport(table, LibraryStrings.PartsTitle, [.. Columns.Select(c => c.Key)]);
        renderer.Write(stream, [report], new ReportInfo(LibraryStrings.PartsTitle, null, null, DateTimeOffset.Now, string.Empty, _language));
        Show(LibraryStrings.Format(LibraryStrings.PartsExported, parts.Count, fileName), error: false);
    }

    /// <summary>A field of the detail typed: the part changes and is saved, or the message says why not.</summary>
    public bool SetField(PartFieldViewModel field, string text)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(text);
        if (SelectedRow is not { } row || field.Field.Read(row.Part) == text)
        {
            return true;
        }

        var written = field.Field.Write(row.Part, text);
        if (written.Part is not { } part)
        {
            Show(written.Error ?? field.Field.Label, error: true);
            return false;
        }

        return Save([part], LibraryStrings.Format(LibraryStrings.PartsSavedOne, part.Id.Value));
    }

    public void Show(string message, bool error)
    {
        Message = message;
        MessageIsError = error;
    }

    public void Dispose() => _host.Library.Changed -= OnLibraryChanged;

    private bool Apply(PartTableResult result)
    {
        if (!result.Succeeded)
        {
            Show(result.Error ?? string.Empty, error: true);
            RefreshRows();
            return false;
        }

        return result.Changed.Count == 0 || Save(result.Changed, result.Changed.Count == 1
            ? LibraryStrings.Format(LibraryStrings.PartsSavedOne, result.Changed[0].Id.Value)
            : LibraryStrings.Format(LibraryStrings.PartsSaved, result.Changed.Count));
    }

    private void RefreshRows()
    {
        foreach (var row in Rows)
        {
            row.Refresh();
        }
    }

    /// <summary>
    /// Saves every part to its library - a new one to the first library of the user's own that can be written. All or nothing:
    /// a part in a read-only library (dcad's, a company's) stops the save before anything is written.
    /// </summary>
    private bool Save(IReadOnlyList<Part> parts, string done)
    {
        var targets = new List<(string Source, Part Part)>();
        foreach (var part in parts)
        {
            if (Target(part, isNew: _host.Library.SourceOf(part.Id) is null) is not { } source)
            {
                RefreshRows();
                return false;
            }

            targets.Add((source, part with { SourceLibrary = null }));
        }

        using (_host.Library.DeferReload())
        {
            foreach (var (source, part) in targets)
            {
                var result = _host.Library.SavePart(source, part);
                if (!result.Succeeded)
                {
                    Show(result.Error ?? string.Empty, error: true);
                    return false;
                }
            }
        }

        Show(done, error: false);
        return true;
    }

    private string? Target(Part part, bool isNew)
    {
        var sources = _host.Library.Sources;
        if (!isNew && _host.Library.SourceOf(part.Id) is { } current)
        {
            if (sources.FirstOrDefault(s => s.Id == current) is { Kind: LibrarySourceKind.User, ReadOnly: false, Missing: false })
            {
                return current;
            }

            Show(LibraryStrings.Format(LibraryStrings.PartsReadOnlySource, part.Id.Value, sources.FirstOrDefault(s => s.Id == current)?.Name ?? current), error: true);
            return null;
        }

        if (sources.FirstOrDefault(s => s is { Kind: LibrarySourceKind.User, Enabled: true, ReadOnly: false, Missing: false }) is { } own)
        {
            return own.Id;
        }

        Show(LibraryStrings.PartsNoWritable, error: true);
        return null;
    }

    private void OnLibraryChanged(object? sender, EventArgs e)
    {
        if (!_isShown)
        {
            _stale = true;
            return;
        }

        Reload();
    }

    /// <summary>The parts and groups again from the libraries, keeping the chosen group and part.</summary>
    private void Reload()
    {
        _stale = false;
        var catalog = _host.Library.Catalog;
        _parts = [.. catalog.Parts.OrderBy(p => p.Id.Value, NaturalOrder.Instance)];
        var keep = SelectedGroup?.Id;
        var keepRow = SelectedRow?.Part.Id;
        Groups.Clear();
        var all = new PartGroupNode(null, LibraryStrings.PartsAllGroups, _parts.Count) { IsExpanded = true };
        Groups.Add(all);
        var nodes = new Dictionary<ProductGroupId, PartGroupNode>();
        foreach (var id in PartCategories.Of(catalog).Concat(_parts.Select(p => p.Group)).Distinct().Order())
        {
            var node = new PartGroupNode(id, ProductGroups.NameOf(catalog, id, _language), _parts.Count(p => p.Group == id || p.Group.IsWithin(id)));
            nodes[id] = node;
            var parent = id.Parent;
            while (parent is { } step && !nodes.ContainsKey(step))
            {
                parent = step.Parent;
            }

            (parent is { } found ? nodes[found].Children : all.Children).Add(node);
        }

        SelectedGroup = keep is { } group && nodes.TryGetValue(group, out var again) ? again : all;
        Fill();
        if (keepRow is { } row)
        {
            Select(row);
        }
    }

    /// <summary>The chosen group's parts (filtered by the search) as rows, with the group's columns.</summary>
    private void Fill()
    {
        var catalog = _host.Library.Catalog;
        var group = SelectedGroup?.Id;
        var search = Search.Trim();
        var parts = _parts
            .Where(p => group is not { } g || p.Group == g || p.Group.IsWithin(g))
            .Where(p => search.Length == 0
                || p.Id.Value.Contains(search, StringComparison.OrdinalIgnoreCase)
                || p.Manufacturer.Contains(search, StringComparison.OrdinalIgnoreCase)
                || p.Mpn.Contains(search, StringComparison.OrdinalIgnoreCase)
                || p.Description.Contains(search, StringComparison.OrdinalIgnoreCase))
            .ToList();
        var columns = group is { } only && parts.All(p => p.Group == only)
            ? PartColumns.For(catalog, _host.Library.AttributeDefs, only)
            : PartColumns.ForParts(catalog, _host.Library.AttributeDefs, parts);
        var changed = !columns.Select(c => c.Key).SequenceEqual(Columns.Select(c => c.Key));
        Columns = columns;
        if (changed)
        {
            ColumnsChanged?.Invoke(this, EventArgs.Empty);
        }

        var keep = SelectedRow?.Part.Id;
        Rows.Clear();
        foreach (var part in parts)
        {
            Rows.Add(new PartRowViewModel(this, part));
        }

        SelectedRow = keep is { } id ? Rows.FirstOrDefault(r => r.Part.Id == id) : null;
        OnPropertyChanged(nameof(IsEmpty));
        OnPropertyChanged(nameof(CountText));
        OnPropertyChanged(nameof(NewTitle));
    }

    private void Select(PartId id)
    {
        if (Rows.FirstOrDefault(r => r.Part.Id == id) is { } row)
        {
            SelectedRow = row;
        }
    }

    private void ShowDetail()
    {
        var keep = Tabs.FirstOrDefault(t => t.IsSelected)?.Id;
        Tabs.Clear();
        if (SelectedRow is not { } row)
        {
            return;
        }

        var context = Context;
        foreach (var section in _host.PartSections.Where(s => s.AppliesTo(row.Part, context)))
        {
            Tabs.Add(new PartDetailTab(section.Id, section.Title, [.. section.Fields(row.Part, context).Select(f => new PartFieldViewModel(this, f, row.Part))])
            {
                IsSelected = section.Id == keep,
            });
        }

        if (Tabs.Count > 0 && Tabs.All(t => !t.IsSelected))
        {
            Tabs[0].IsSelected = true;
        }
    }
}

/// <summary>A node of the product-group tree; <see cref="Id"/> null = every part.</summary>
public sealed partial class PartGroupNode(ProductGroupId? id, string name, int count) : ObservableObject
{
    [ObservableProperty]
    private bool _isExpanded;

    public ProductGroupId? Id { get; } = id;

    public string Name { get; } = name;

    public int Count { get; } = count;

    public string CountText => Count.ToString(CultureInfo.InvariantCulture);

    public ObservableCollection<PartGroupNode> Children { get; } = [];
}

/// <summary>One part as a row of the table: a cell per column (the grid binds <c>Cells[i].Text</c>).</summary>
public sealed class PartRowViewModel
{
    public PartRowViewModel(PartsPageViewModel page, Part part)
    {
        ArgumentNullException.ThrowIfNull(page);
        Part = part ?? throw new ArgumentNullException(nameof(part));
        Cells = [.. page.Columns.Select((c, i) => new PartCellViewModel(page, this, i, c.Read(part)))];
    }

    public Part Part { get; }

    public IReadOnlyList<PartCellViewModel> Cells { get; }

    /// <summary>Shows the part again (after a value the column did not take).</summary>
    public void Refresh()
    {
        foreach (var cell in Cells)
        {
            cell.Reset();
        }
    }
}

/// <summary>One cell: typing in it is a table edit of its row and column.</summary>
public sealed class PartCellViewModel(PartsPageViewModel page, PartRowViewModel row, int column, string text) : ObservableObject
{
    private readonly string _shown = text;
    private string _text = text;

    public string Text
    {
        get => _text;
        set
        {
            if (value == _text)
            {
                return;
            }

            _text = value ?? string.Empty;
            if (!page.SetCell(row, column, _text))
            {
                Reset();
            }
        }
    }

    public void Reset()
    {
        _text = _shown;
        OnPropertyChanged(nameof(Text));
    }
}

/// <summary>One tab of the detail: a part section's fields.</summary>
public sealed partial class PartDetailTab(string id, string title, IReadOnlyList<PartFieldViewModel> fields) : ObservableObject
{
    [ObservableProperty]
    private bool _isSelected;

    public string Id { get; } = id;

    public string Title { get; } = title;

    public IReadOnlyList<PartFieldViewModel> Fields { get; } = fields;
}

/// <summary>One field of a detail tab; a choice field is a drop-down, a read-only one a plain text.</summary>
public sealed class PartFieldViewModel(PartsPageViewModel page, PartSectionField field, Part part) : ObservableObject
{
    private string _text = field.Read(part);

    public PartSectionField Field { get; } = field;

    public string Label => Field.Label;

    public string? Hint => Field.Hint;

    public bool HasHint => Field.Hint is not null;

    public bool IsReadOnly => Field.IsReadOnly;

    public bool IsChoice => Field.Choices is not null && !Field.IsReadOnly;

    public bool IsText => Field.Choices is null && !Field.IsReadOnly;

    public IReadOnlyList<string> Choices => Field.Choices ?? [];

    public string Text
    {
        get => _text;
        set
        {
            if (value is null || value == _text)
            {
                return;
            }

            var before = _text;
            _text = value;
            if (!page.SetField(this, value))
            {
                _text = before;
                OnPropertyChanged();
            }
        }
    }
}
