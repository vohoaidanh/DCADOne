// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Modules.Library.PartEditor.Editing;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>
/// The pin table of the component editor (D-97, D-98, K-04): the grid and its cells, moving a pin between drawings,
/// paste from a datasheet, add / rename / delete pins and the internal links. Each change is one named edit of the session.
/// </summary>
public sealed partial class PartEditorViewModel
{
    /// <summary>D-97: the drawings the selected pin can move to - drawings only this part and one role draw, other than the
    /// one that draws it, when that one can give it up (<see cref="BoxDrawing.CanTakeMovedPins"/>). Read again when the
    /// selection or the draft changes, not on each get.</summary>
    public IReadOnlyList<SectionAction> MoveTargets { get; private set; } = [];

    public bool CanMovePin => MoveTargets.Count > 0;

    private void RefreshMoveTargets()
    {
        var state = Session.State;
        IReadOnlyList<SectionAction> targets = [];
        if (!IsReadOnly && !IsSymbolMode && SelectedGridItem is PinRow row
            && state.Part.Functions.FirstOrDefault(m => m.Points.Values.Contains(row.Ref)) is { } from
            && BoxDrawing.CanTakeMovedPins(state, from))
        {
            var pin = row.Ref;
            targets = [.. state.Part.Functions
                .Where(m => m.Id != from.Id && m.Symbol != from.Symbol && BoxDrawing.CanTakeMovedPins(state, m))
                .Select(m => new SectionAction(m.Id, new RelayCommand(() => MovePinTo(pin, m.Id))))];
        }

        if (targets.Count == 0 && MoveTargets.Count == 0)
        {
            return;
        }

        MoveTargets = targets;
        OnPropertyChanged(nameof(MoveTargets));
        OnPropertyChanged(nameof(CanMovePin));
    }

    /// <summary>D-97: the pin moved to another drawing (one step); that drawing is shown. Not through
    /// <see cref="ApplyDrawing"/>: that edits the drawing on the canvas and copies a drawing the part does not own, while
    /// this edits two drawings the part owns and only one role each draws (<see cref="BoxDrawing.CanTakeMovedPins"/>).</summary>
    public void MovePinTo(LocalPinRef pin, string role)
    {
        if (Session.Apply(BoxDrawing.MovePin(pin, role)))
        {
            Select(EditorSelection.Function(role));
        }
    }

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

    [RelayCommand]
    private void AddPins() => _host.Ask("ADDPINS", LibraryStrings.AskAddPins, answer =>
    {
        var words = answer.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var count = words.Length > 1 && int.TryParse(words[1], NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 1;
        if (words.Length == 0 || PinEdits.Pattern(words[0], count) is not { Count: > 0 } ids)
        {
            return LibraryStrings.PatternInvalid;
        }

        Session.Apply(PinEdits.AddPins(TablePort(), ids));
        return null;
    });

    [RelayCommand]
    private void RenamePins() => _host.Ask("RENAMEPINS", LibraryStrings.AskRenamePins, answer =>
    {
        var parts = answer.Split('=', 2);
        if (parts.Length == 2 && parts[0].Length > 0)
        {
            Session.Apply(PinEdits.RenameAll(parts[0], parts[1]));
        }

        return null;
    });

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
    private static PinFunction? ParseFunction(string text) =>
        Enum.GetValues<PinFunction>().Cast<PinFunction?>().FirstOrDefault(f =>
            string.Equals(f.ToString(), text, StringComparison.OrdinalIgnoreCase)
            || string.Equals(PinSection.PinFunctionName(f!.Value), text, StringComparison.OrdinalIgnoreCase));
}
