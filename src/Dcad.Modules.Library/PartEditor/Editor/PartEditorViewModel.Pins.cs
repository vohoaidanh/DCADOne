// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Modules.Library.PartEditor.Editing;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>
/// The pin table of the component editor (D-98, K-04): the grid and its cells, paste from a datasheet, add / rename / delete pins and the internal links. Each change is one named edit of the session.
/// </summary>
public sealed partial class PartEditorViewModel
{
    /// <summary>D-98: grouped only when the part has more than one drawing (one group says nothing).</summary>
    private void RefreshGrid()
    {
        var items = PinGrid.Items(Pins, PinFilter, GroupPinsByDrawing && Functions.Count > 1);
        if (!items.SequenceEqual(PinGridItems))
        {
            PinGridItems.Clear();
            foreach (var item in items)
            {
                PinGridItems.Add(item);
            }
        }

        SelectedGridItem = SelectedPinRow;
    }

    /// <summary>D-98: a cell of the grid was changed - one named edit, or the cell is read back with a message.</summary>
    private void CommitCell(PinRow row, string cell, string value)
    {
        if (PinCells.Edit(Session.Draft, row.Ref, cell, value) is { } edit && Session.Apply(edit))
        {
            return;
        }

        if (PinCells.Edit(Session.Draft, row.Ref, cell, value) is null)
        {
            Show(LibraryStrings.Format(LibraryStrings.CellInvalid, value), error: true);
        }

        Refresh(); // the cell shows the pin's value again
    }
    /// <summary>Ctrl+V in the pin table (§5, K-04): rows from a datasheet or a spreadsheet, into the selected row's port.</summary>
    public void PastePins(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var (edit, error) = PinEdits.Paste(TablePort(), text, ParseFunction);
        if (error is not null)
        {
            Show(error, error: true);
            return;
        }

        Session.Apply(edit!);
    }

    /// <summary>The pins to add (<c>25..32, A1..A8, X2.1</c>), typed beside the button that adds them (CR-56).</summary>
    [ObservableProperty]
    private string _newPinsText = string.Empty;

    [ObservableProperty]
    private string _renameFrom = string.Empty;

    [ObservableProperty]
    private string _renameTo = string.Empty;

    [RelayCommand]
    private void AddPins()
    {
        if (ChannelSeries.Pins(NewPinsText) is not { Count: > 0 } pins)
        {
            Show(LibraryStrings.ChannelsPinsInvalid, error: true);
            return;
        }

        var names = new PinNames([.. Session.Draft.ConnectionPoints.Select(p => p.Id)]);
        foreach (var port in pins.Select(p => names.Read(p, TablePort())).GroupBy(p => p.Port).ToList())
        {
            Session.Apply(PinEdits.AddPins(port.Key, [.. port.Select(p => p.Pin)]));
        }

        NewPinsText = string.Empty;
    }

    [RelayCommand]
    private void RenamePins()
    {
        if (RenameFrom.Length > 0)
        {
            Session.Apply(PinEdits.RenameAll(RenameFrom, RenameTo));
        }
    }

    [RelayCommand]
    private void DeletePin()
    {
        if (SelectedPinRow is { } row)
        {
            Session.Apply(PinEdits.Delete([row.Ref]));
        }
    }

    [RelayCommand]
    private void RemoveLink(LinkRow? row)
    {
        if (row is not null)
        {
            Session.Apply(PinEdits.RemoveLink(row.Index));
        }
    }

    private string TablePort() =>
        SelectedPinRow?.Port ?? (Session.Draft.ConnectionPoints.Count > 0 ? Session.Draft.ConnectionPoints[0].Id : PinEdits.DefaultPort);

    /// <summary>A pasted function cell: the name in either language or the stored one (Signal, Power, Ground…).</summary>
    private static PinRole? ParseFunction(string text) =>
        Enum.GetValues<PinRole>().Cast<PinRole?>().FirstOrDefault(f =>
            string.Equals(f.ToString(), text, StringComparison.OrdinalIgnoreCase)
            || string.Equals(PinSection.PinFunctionName(f!.Value), text, StringComparison.OrdinalIgnoreCase));
}
