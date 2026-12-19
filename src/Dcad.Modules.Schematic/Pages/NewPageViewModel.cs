// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.Globalization;
using Avalonia.Data.Converters;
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

public enum PageInsertPosition
{
    AtEnd,
    AfterCurrent,
    BeforeCurrent,
}

/// <summary>The page dialogs' list of types, by name in the UI's language (<see cref="FrameFieldNames"/>).</summary>
public static class PageKindNames
{
    public static IValueConverter Converter { get; } = new FuncValueConverter<SheetKind, string>(FrameFieldNames.Of);
}

/// <summary>
/// View model for the New page dialog (PG-01, SR-PAGE-01).
/// Suggests the next page number, validates duplicates inline, and supports "Create & next".
/// </summary>
public sealed partial class NewPageViewModel : ObservableObject
{
    private readonly DocumentStore _store;
    private readonly IReadOnlyList<PlotFrame> _library;
    private readonly SheetId? _activeSheetId;

    [ObservableProperty]
    private int _number;

    [ObservableProperty]
    private SheetKind _selectedKind = SheetKind.Schematic;

    [ObservableProperty]
    private string _description = string.Empty;

    [ObservableProperty]
    private string _selectedPlotFrameId = string.Empty;

    [ObservableProperty]
    private PageInsertPosition _insertPosition = PageInsertPosition.AtEnd;

    [ObservableProperty]
    private string? _error;

    public NewPageViewModel(DocumentStore store, SheetId? activeSheetId = null, IEnumerable<PlotFrame>? libraryPlotFrames = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
        _library = [.. libraryPlotFrames ?? []];
        _activeSheetId = activeSheetId;

        // Prefill from current page if active, else defaults
        var activeSheet = activeSheetId is { } sid && store.Current.Sheets.TryGetValue(sid, out var s) ? s : null;
        if (activeSheet is not null)
        {
            _selectedKind = activeSheet.Kind;
            _selectedPlotFrameId = activeSheet.PlotFrameId;
        }
        else
        {
            _selectedPlotFrameId = store.Current.Settings.DefaultPlotFrameId;
        }

        AvailablePlotFrames = new ReadOnlyCollection<string>([.. PagePlotFrames.Ids(store.Current, _library)]);

        _number = NextFreeNumber();
    }

    public IReadOnlyList<SheetKind> Kinds { get; } =
    [
        SheetKind.Schematic,
        SheetKind.Overview,
        SheetKind.Cover,
        SheetKind.Contents,
        SheetKind.DeviceList,
        SheetKind.Graphic,
    ];

    public IReadOnlyList<PageInsertPosition> Positions { get; } =
    [
        PageInsertPosition.AtEnd,
        PageInsertPosition.AfterCurrent,
        PageInsertPosition.BeforeCurrent,
    ];

    public ReadOnlyCollection<string> AvailablePlotFrames { get; }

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
            Error = SchematicStrings.PageNumberTooLow;
            return;
        }

        if (_store.Current.Sheets.Values.Any(s => s.Number == Number))
        {
            Error = SchematicStrings.Format(SchematicStrings.PageNumberExists, Number);
            return;
        }

        // Ensure template in project
        if (PagePlotFrames.EnsureInProject(_store, SelectedPlotFrameId, _library) is { } templateError)
        {
            Error = templateError;
            return;
        }

        var newId = SheetId.New();
        var sheet = new Sheet
        {
            Id = newId,
            Number = Number,
            Kind = SelectedKind,
            Title = Description.Trim(),
            PlotFrameId = SelectedPlotFrameId,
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

