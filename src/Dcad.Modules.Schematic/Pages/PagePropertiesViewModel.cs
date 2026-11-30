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
    private string _drawnBy = string.Empty;

    [ObservableProperty]
    private string _checkedBy = string.Empty;

    [ObservableProperty]
    private string _issueDate = string.Empty;

    [ObservableProperty]
    private string _revision = string.Empty;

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

        _number = _sheet.Number;
        _selectedKind = _sheet.Kind;
        _description = _sheet.Title;
        _selectedPlotFrameId = _sheet.PlotFrameId;

        // Title block values
        _drawnBy = _sheet.TitleBlock.TryGetValue("CreatedBy", out var db) ? db : string.Empty;
        _checkedBy = _sheet.TitleBlock.TryGetValue("CheckedBy", out var cb) ? cb : string.Empty;
        _issueDate = _sheet.TitleBlock.TryGetValue("DateOfIssue", out var idt) ? idt : string.Empty;
        _revision = _sheet.TitleBlock.TryGetValue("Revision", out var rev) ? rev : string.Empty;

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
    }

    public IReadOnlyList<SheetKind> Kinds { get; } =
    [
        SheetKind.Schematic,
        SheetKind.Overview,
        SheetKind.Cover,
        SheetKind.Contents,
        SheetKind.Graphic,
    ];

    public ReadOnlyCollection<string> AvailablePlotFrames { get; }

    public event EventHandler? Applied;

    partial void OnSelectedPlotFrameIdChanged(string value)
    {
        UpdatePlotFrameInfo();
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
            Orientation = tmpl.Format.Orientation.ToString();
            Dimensions = string.Format(CultureInfo.InvariantCulture, "{0} × {1} mm ({2})", tmpl.Format.WidthMm, tmpl.Format.HeightMm, tmpl.Format.Paper);
            ZoneGrid = string.Format(CultureInfo.InvariantCulture, "{0} cols × {1} rows", tmpl.Format.Grid.Columns, tmpl.Format.Grid.Rows);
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
            Error = "Page number must be at least 1.";
            return;
        }

        if (_store.Current.Sheets.Values.Any(s => s.Id != _sheetId && s.Number == Number))
        {
            Error = string.Format(CultureInfo.InvariantCulture, "Page number {0} is already in use by another page.", Number);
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

        // Title block
        var tb = _sheet.TitleBlock;
        tb = UpdateTitleBlockKey(tb, "CreatedBy", DrawnBy);
        tb = UpdateTitleBlockKey(tb, "CheckedBy", CheckedBy);
        tb = UpdateTitleBlockKey(tb, "DateOfIssue", IssueDate);
        tb = UpdateTitleBlockKey(tb, "Revision", Revision);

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
            TitleBlock = tb,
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

    private static ValueDictionary<string, string> UpdateTitleBlockKey(ValueDictionary<string, string> tb, string key, string value)
    {
        var trimmed = value.Trim();
        return string.IsNullOrEmpty(trimmed)
            ? (tb.ContainsKey(key) ? tb.Remove(key) : tb)
            : tb.SetItem(key, trimmed);
    }
}

