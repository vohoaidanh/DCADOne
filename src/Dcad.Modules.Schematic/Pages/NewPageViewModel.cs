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

public enum PageInsertPosition
{
    AtEnd,
    AfterCurrent,
    BeforeCurrent,
}

/// <summary>
/// View model for the New page dialog (PG-01, SR-PAGE-01).
/// Suggests the next page number, validates duplicates inline, and supports "Create & next".
/// </summary>
public sealed partial class NewPageViewModel : ObservableObject
{
    private readonly DocumentStore _store;
    private readonly SheetId? _activeSheetId;

    [ObservableProperty]
    private int _number;

    [ObservableProperty]
    private SheetKind _selectedKind = SheetKind.Schematic;

    [ObservableProperty]
    private string _description = string.Empty;

    [ObservableProperty]
    private string _selectedTemplateId = string.Empty;

    [ObservableProperty]
    private PageInsertPosition _insertPosition = PageInsertPosition.AtEnd;

    [ObservableProperty]
    private string? _error;

    public NewPageViewModel(DocumentStore store, SheetId? activeSheetId = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
        _activeSheetId = activeSheetId;

        // Prefill from current page if active, else defaults
        var activeSheet = activeSheetId is { } sid && store.Current.Sheets.TryGetValue(sid, out var s) ? s : null;
        if (activeSheet is not null)
        {
            _selectedKind = activeSheet.Kind;
            _selectedTemplateId = activeSheet.TemplateId;
        }
        else
        {
            _selectedTemplateId = store.Current.Settings.DefaultSheetTemplateId;
        }

        var templateIds = store.Current.SheetTemplates.Keys.Concat(SheetTemplateDefaults.Shipped.Keys).Distinct().Order().ToList();
        AvailableTemplates = new ReadOnlyCollection<string>(templateIds);

        _number = NextFreeNumber();
    }

    public IReadOnlyList<SheetKind> Kinds { get; } =
    [
        SheetKind.Schematic,
        SheetKind.Overview,
        SheetKind.Cover,
        SheetKind.Contents,
        SheetKind.Graphic,
    ];

    public IReadOnlyList<PageInsertPosition> Positions { get; } =
    [
        PageInsertPosition.AtEnd,
        PageInsertPosition.AfterCurrent,
        PageInsertPosition.BeforeCurrent,
    ];

    public ReadOnlyCollection<string> AvailableTemplates { get; }

    /// <summary>Invoked when a page is created: (SheetId, closeDialog).</summary>
    public event Action<SheetId, bool>? PageCreated;

    private int NextFreeNumber() =>
        _store.Current.Sheets.Values.Select(s => s.Number).DefaultIfEmpty(0).Max() + 1;

    [RelayCommand]
    public void Create() => DoCreate(closeDialog: true);

    [RelayCommand]
    public void CreateAndNext() => DoCreate(closeDialog: false);

    private void DoCreate(bool closeDialog)
    {
        Error = null;
        if (Number < 1)
        {
            Error = "Page number must be at least 1.";
            return;
        }

        if (_store.Current.Sheets.Values.Any(s => s.Number == Number))
        {
            Error = string.Format(CultureInfo.InvariantCulture, "Page number {0} already exists.", Number);
            return;
        }

        // Ensure template in project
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

        var newId = SheetId.New();
        var sheet = new Sheet
        {
            Id = newId,
            Number = Number,
            Kind = SelectedKind,
            Title = Description.Trim(),
            TemplateId = SelectedTemplateId,
        };

        var result = _store.Execute(new AddSheet(sheet));
        if (!result.Succeeded)
        {
            Error = string.Join("; ", result.Errors.Select(e => e.Message));
            return;
        }

        PageCreated?.Invoke(newId, closeDialog);

        if (!closeDialog)
        {
            Number = NextFreeNumber();
            Description = string.Empty;
        }
    }
}

