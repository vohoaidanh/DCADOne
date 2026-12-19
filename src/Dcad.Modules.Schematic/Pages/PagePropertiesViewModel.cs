// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Project;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;
using Dcad.Sdk.Library;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>
/// View model for the Page properties dialog (PG-04, CMD-UPDSHEET, SR-PAGE-08).
/// Allows editing number, type, description, template, title block fields and folio defaults.
/// </summary>
public sealed partial class PagePropertiesViewModel : ObservableObject
{
    private readonly DocumentStore _store;
    private readonly IReadOnlyList<PlotFrame> _library;
    private readonly SheetId _sheetId;
    private readonly Sheet _sheet;
    private Sheet _draft;

    [ObservableProperty]
    private int _number;

    [ObservableProperty]
    private SheetKind _selectedKind;

    [ObservableProperty]
    private string _description = string.Empty;

    [ObservableProperty]
    private string _selectedPlotFrameId = string.Empty;

    [ObservableProperty]
    private string _orientation = string.Empty;

    [ObservableProperty]
    private string _dimensions = string.Empty;

    [ObservableProperty]
    private string _zoneGrid = string.Empty;

    [ObservableProperty]
    private string _defaultWireCsa = string.Empty;

    [ObservableProperty]
    private string _defaultWireColor = string.Empty;

    [ObservableProperty]
    private int _symbolCount;

    [ObservableProperty]
    private int _wireCount;

    [ObservableProperty]
    private int _itemCount;

    [ObservableProperty]
    private string? _error;

    /// <summary>TB-12: what the chosen frame leaves outside its drawing area, asked before the change is made; empty for nothing.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFrameWarning))]
    private string _frameWarning = string.Empty;

    private PageFrameFit? _fit;

    public PagePropertiesViewModel(DocumentStore store, SheetId sheetId, IEnumerable<PlotFrame>? libraryPlotFrames = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
        _library = [.. libraryPlotFrames ?? []];
        _sheetId = sheetId;
        _sheet = store.Current.Sheets[sheetId];
        _draft = _sheet;

        _number = _sheet.Number;
        _selectedKind = _sheet.Kind;
        _description = _sheet.Title;
        _selectedPlotFrameId = _sheet.PlotFrameId;

        // Folio defaults
        if (_sheet.Ext.TryGetValue("dcad.ui.wireDefaults", out var wdJson))
        {
            var parts = wdJson.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            foreach (var part in parts)
            {
                if (part.StartsWith("csa=", StringComparison.OrdinalIgnoreCase))
                {
                    _defaultWireCsa = part["csa=".Length..];
                }
                else if (part.StartsWith("color=", StringComparison.OrdinalIgnoreCase))
                {
                    _defaultWireColor = part["color=".Length..];
                }
            }
        }

        // Info
        _symbolCount = _sheet.Symbols.Count;
        _wireCount = _sheet.WireGraphics.Count;
        _itemCount = _sheet.Symbols.Count + _sheet.WireGraphics.Count + _sheet.Labels.Count + _sheet.Texts.Count + _sheet.Graphics.Count;

        // Templates
        AvailablePlotFrames = new ReadOnlyCollection<string>([.. PagePlotFrames.Ids(store.Current, _library)]);

        UpdatePlotFrameInfo();
        UpdateRows();
    }

    /// <summary>CR-46: the fields the chosen frame prints, then the ones the page holds besides.</summary>
    public ObservableCollection<PageFieldRow> Rows { get; } = [];

    /// <summary>The rows of the chosen frame; what was typed under another frame stays.</summary>
    private void UpdateRows()
    {
        _draft = WithTyped(_draft);
        Rows.Clear();
        foreach (var row in PageFields.Of(_store.Current, _draft, PagePlotFrames.Find(SelectedPlotFrameId, _store.Current, _library)))
        {
            Rows.Add(new PageFieldRow(row, _store.Current, _draft));
        }
    }

    private Sheet WithTyped(Sheet sheet) => Rows.SelectMany(r => r.Date is null ? [r] : new[] { r, r.Date })
        .Where(r => !r.IsReadOnly).Aggregate(sheet, (s, r) => FrameFields.WithPageValue(s, r.Field, r.Value));

    public IReadOnlyList<SheetKind> Kinds { get; } =
    [
        SheetKind.Schematic,
        SheetKind.Overview,
        SheetKind.Cover,
        SheetKind.Contents,
        SheetKind.DeviceList,
        SheetKind.Graphic,
    ];

    public ReadOnlyCollection<string> AvailablePlotFrames { get; }

    public event EventHandler? Applied;

    partial void OnSelectedPlotFrameIdChanged(string value)
    {
        UpdatePlotFrameInfo();
        UpdateRows();
        FrameWarning = string.Empty;
        _fit = null;
    }

    public bool HasFrameWarning => FrameWarning.Length > 0;

    /// <summary>TB-12: the whole content fits the new drawing area, so Move them inside is offered.</summary>
    public bool CanMoveInside => _fit?.MoveInside is not null;

    /// <summary>TB-12: changes the frame and moves the whole page content inside its drawing area - one step.</summary>
    [RelayCommand]
    private void MoveInside() => Commit(_fit?.MoveInside);

    /// <summary>TB-12: changes the frame and leaves the content where it is.</summary>
    [RelayCommand]
    private void KeepOutside() => Commit(null);

    private void UpdatePlotFrameInfo()
    {
        var tmpl = PagePlotFrames.Find(SelectedPlotFrameId, _store.Current, _library);

        if (tmpl is not null)
        {
            Orientation = tmpl.Format.Orientation == PaperOrientation.Landscape ? SchematicStrings.PageLandscape : SchematicStrings.PagePortrait;
            Dimensions = string.Format(CultureInfo.InvariantCulture, "{0} × {1} mm ({2})", tmpl.Format.WidthMm, tmpl.Format.HeightMm, tmpl.Format.Paper);
            ZoneGrid = SchematicStrings.Format(SchematicStrings.PageZoneGrid, tmpl.Format.Grid.Columns, tmpl.Format.Grid.Rows);
        }
        else
        {
            Orientation = string.Empty;
            Dimensions = string.Empty;
            ZoneGrid = string.Empty;
        }
    }

    [RelayCommand]
    public void Apply()
    {
        Error = null;

        if (Number < 1)
        {
            Error = SchematicStrings.PageNumberTooLow;
            return;
        }

        if (_store.Current.Sheets.Values.Any(s => s.Id != _sheetId && s.Number == Number))
        {
            Error = SchematicStrings.Format(SchematicStrings.PageNumberExists, Number);
            return;
        }

        if (SelectedPlotFrameId != _sheet.PlotFrameId && PagePlotFrames.Find(SelectedPlotFrameId, _store.Current, _library) is { } frame
            && PageFrameFit.Of(_store.Current.Sheets[_sheetId], _store.Current, _store.Context.Parts, frame) is { Outside: > 0 } fit)
        {
            _fit = fit;
            OnPropertyChanged(nameof(CanMoveInside));
            FrameWarning = SchematicStrings.Format(
                fit.MoveInside is null ? SchematicStrings.PageFrameOutsideTooBig : SchematicStrings.PageFrameOutside, fit.Outside, SelectedPlotFrameId);
            return;
        }

        Commit(null);
    }

    /// <summary>Makes the change: the frame's copy into the project when it has none, the page, and the move asked for - one step.</summary>
    private void Commit(MoveSheetItems? move)
    {
        Error = null;
        var commands = new List<IDocumentCommand>();
        if (!_store.Current.PlotFrames.ContainsKey(SelectedPlotFrameId))
        {
            if (PagePlotFrames.Find(SelectedPlotFrameId, _store.Current, _library) is not { } frame)
            {
                Error = SchematicStrings.Format(SchematicStrings.PageFrameUnknown, SelectedPlotFrameId);
                return;
            }

            commands.Add(new SetPlotFrame(frame with { SourceLibrary = null }));
        }

        // Ext folio defaults
        var ext = _sheet.Ext;
        if (!string.IsNullOrWhiteSpace(DefaultWireCsa) || !string.IsNullOrWhiteSpace(DefaultWireColor))
        {
            var value = $"csa={DefaultWireCsa.Trim()};color={DefaultWireColor.Trim()}";
            ext = ext.SetItem("dcad.ui.wireDefaults", value);
        }
        else if (ext.ContainsKey("dcad.ui.wireDefaults"))
        {
            ext = ext.Remove("dcad.ui.wireDefaults");
        }

        var updated = _sheet with
        {
            Number = Number,
            Kind = SelectedKind,
            Title = Description.Trim(),
            PlotFrameId = SelectedPlotFrameId,
            TitleBlock = WithTyped(_draft).TitleBlock,
            Ext = ext,
        };

        var update = new UpdateSheet(updated);
        commands.Add(update);
        if (move is not null)
        {
            commands.Add(move);
        }

        var result = _store.Execute(commands.Count == 1 ? update : new Transaction(update.Description, commands));
        if (!result.Succeeded)
        {
            Error = string.Join("; ", result.Errors.Select(e => e.Message));
            return;
        }

        Applied?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>CR-46: one field in the Page properties dialog; empty = the project's value counts, shown muted in the box.</summary>
public sealed partial class PageFieldRow : ObservableObject
{
    [ObservableProperty]
    private string _value;

    public PageFieldRow(PageField row, ProjectDocument document, Sheet sheet)
        : this((row ?? throw new ArgumentNullException(nameof(row))).Field, document, sheet, row.IsPrinted && !row.IsEditable(sheet))
    {
        Date = row.Date is null ? null : new PageFieldRow(row.Date, document, sheet, false);
        Note = row.IsPrinted ? null : SchematicStrings.PageFieldsKeptHint;
    }

    private PageFieldRow(FrameField field, ProjectDocument document, Sheet sheet, bool readOnly)
    {
        Field = field;
        Label = FrameFieldNames.Of(field);
        IsReadOnly = readOnly;
        _value = readOnly ? FrameFields.ValueOf(document, sheet, field) : FrameFields.PageValue(sheet, field);
        var project = field.Owner == FieldOwner.Page ? string.Empty : FrameFields.ProjectValue(document, field);
        Placeholder = project.Length > 0 ? project : field.Kind == FrameFieldKind.Date ? "YYYY-MM-DD" : null;
    }

    public FrameField Field { get; }

    public string Label { get; }

    public string? Placeholder { get; }

    /// <summary>The project's value: changed in Project properties.</summary>
    public bool IsReadOnly { get; }

    /// <summary>The day of a sign-off, on the same row.</summary>
    public PageFieldRow? Date { get; }

    public bool HasDate => Date is not null;

    /// <summary>Why the row is here although the frame does not print it.</summary>
    public string? Note { get; }
}
