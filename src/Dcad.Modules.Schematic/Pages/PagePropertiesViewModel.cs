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
    private readonly SheetId _sheetId;
    private readonly Sheet _sheet;

    [ObservableProperty]
    private int _number;

    [ObservableProperty]
    private SheetKind _selectedKind;

    [ObservableProperty]
    private string _description = string.Empty;

    [ObservableProperty]
    private string _selectedTemplateId = string.Empty;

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

    public PagePropertiesViewModel(DocumentStore store, SheetId sheetId)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
        _sheetId = sheetId;
        _sheet = store.Current.Sheets[sheetId];

        _number = _sheet.Number;
        _selectedKind = _sheet.Kind;
        _description = _sheet.Title;
        _selectedTemplateId = _sheet.TemplateId;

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
        var templateIds = store.Current.SheetTemplates.Keys.Concat(SheetTemplateDefaults.Shipped.Keys).Distinct().Order().ToList();
        AvailableTemplates = new ReadOnlyCollection<string>(templateIds);

        UpdateTemplateInfo();
    }

    public IReadOnlyList<SheetKind> Kinds { get; } =
    [
        SheetKind.Schematic,
        SheetKind.Overview,
        SheetKind.Cover,
        SheetKind.Contents,
        SheetKind.Graphic,
    ];

    public ReadOnlyCollection<string> AvailableTemplates { get; }

    public event EventHandler? Applied;

    partial void OnSelectedTemplateIdChanged(string value) => UpdateTemplateInfo();

    private void UpdateTemplateInfo()
    {
        SheetTemplate? tmpl = null;
        if (_store.Current.SheetTemplates.TryGetValue(SelectedTemplateId, out var existing))
        {
            tmpl = existing;
        }
        else if (SheetTemplateDefaults.Shipped.TryGetValue(SelectedTemplateId, out var shipped))
        {
            tmpl = shipped;
        }

        if (tmpl is not null)
        {
            Orientation = tmpl.Orientation.ToString();
            Dimensions = string.Format(CultureInfo.InvariantCulture, "{0} × {1} mm ({2})", tmpl.WidthMm, tmpl.HeightMm, tmpl.Paper);
            ZoneGrid = string.Format(CultureInfo.InvariantCulture, "{0} cols × {1} rows", tmpl.ZoneColumns, tmpl.ZoneRows);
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

        // Ensure template is in project
        if (!_store.Current.SheetTemplates.ContainsKey(SelectedTemplateId))
        {
            if (SheetTemplateDefaults.Shipped.TryGetValue(SelectedTemplateId, out var templateDef))
            {
                var addRes = _store.Execute(new SetSheetTemplate(templateDef));
                if (!addRes.Succeeded)
                {
                    Error = string.Join("; ", addRes.Errors.Select(e => e.Message));
                    return;
                }
            }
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
            TemplateId = SelectedTemplateId,
            TitleBlock = tb,
            Ext = ext,
        };

        var result = _store.Execute(new UpdateSheet(updated));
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

