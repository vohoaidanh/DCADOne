// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Modules.Library.PartEditor.Editing;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>
/// The edit one cell of the pin grid (D-98) or one field of the Pin section of Properties makes - the same named edit
/// from either place: a new designation renames the pin (links and maps follow), the other cells change one field of
/// the pin. Null when the value is not one the cell takes.
/// </summary>
public static class PinCells
{
    public const string PartPin = "partPin";
    public const string Name = "pinName";
    public const string Function = "pinFunction";
    public const string MaxCurrent = "maxCurrent";
    public const string Csa = "csa";

    /// <summary>The pin functions offered by a function cell, by their stored names.</summary>
    public static IReadOnlyList<FieldChoice> Functions { get; } =
        [.. Enum.GetValues<PinRole>().Select(f => new FieldChoice(f.ToString(), PinSection.PinFunctionName(f)))];

    public static IPartEdit? Edit(Part part, LocalPinRef pin, string cell, string value)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(value);
        return cell switch
        {
            PartPin => PinEdits.Rename(part, pin, value),
            Name => PartEdits.PinField(pin, LibraryStrings.FieldPinName, value, x => x with { Name = value.Trim() }),
            Function => Enum.TryParse<PinRole>(value, out var f)
                ? PartEdits.PinField(pin, LibraryStrings.FieldPinFunction, PinSection.PinFunctionName(f), x => x with { Role = f })
                : null,
            MaxCurrent => PinSection.ParseNumber(value, out var max)
                ? PartEdits.PinField(pin, LibraryStrings.FieldMaxCurrent, value, x => x with { MaxCurrentA = max })
                : null,
            Csa => PinSection.ParseNumber(value, out var csa)
                ? PartEdits.PinField(pin, LibraryStrings.FieldCsa, value, x => x with { RecommendedCsaMm2 = csa })
                : null,
            _ => null,
        };
    }
}

/// <summary>
/// A row of the pin grid (§5, D-98): a part pin, its cells and where it is drawn. A cell set from the grid becomes one
/// named edit (<see cref="PinCells"/>) through the editor; the row is then updated in place, so the grid keeps its focus.
/// </summary>
public sealed partial class PinRow : ObservableObject
{
    private readonly Action<PinRow, string, string>? _commit;

    [ObservableProperty]
    private string _name = string.Empty;

    /// <summary>The function's display name.</summary>
    [ObservableProperty]
    private string _function = string.Empty;

    [ObservableProperty]
    private string _maxCurrent = string.Empty;

    [ObservableProperty]
    private string _csa = string.Empty;

    /// <summary>The drawing (role) that draws it, or "not drawn".</summary>
    [ObservableProperty]
    private string _drawnIn = string.Empty;

    [ObservableProperty]
    private string _symbolPin = string.Empty;

    /// <summary>No drawing draws it (○ in the grid).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DrawnMark))]
    private bool _notDrawn;

    private PinRole _functionValue;

    public PinRow(string port, string pin, Action<PinRow, string, string>? commit = null)
    {
        Port = port;
        Pin = pin;
        _commit = commit;
    }

    public string Port { get; }

    public string Pin { get; }

    public LocalPinRef Ref => new(Port, Pin);

    /// <summary>D-98: ✓ drawn, ○ not drawn.</summary>
    public string DrawnMark => NotDrawn ? "○" : "✓";

    // The editable cells: a value that differs from the row's is an edit; the row itself changes only when the editor
    // reads the draft again (Update).
    public string PinCell
    {
        get => Pin;
        set => Commit(PinCells.PartPin, value, Pin);
    }

    public string NameCell
    {
        get => Name;
        set => Commit(PinCells.Name, value, Name);
    }

    public string MaxCurrentCell
    {
        get => MaxCurrent;
        set => Commit(PinCells.MaxCurrent, value, MaxCurrent);
    }

    public string CsaCell
    {
        get => Csa;
        set => Commit(PinCells.Csa, value, Csa);
    }

    public FieldChoice? FunctionChoice
    {
        get => PinCells.Functions.FirstOrDefault(c => c.Value == _functionValue.ToString());
        set
        {
            if (value is not null)
            {
                Commit(PinCells.Function, value.Value, _functionValue.ToString());
            }
        }
    }

    /// <summary>The row read again from the draft (in place, so a cell keeps its focus).</summary>
    public void Update(PinDef pin, string drawnIn, string symbolPin, bool notDrawn)
    {
        ArgumentNullException.ThrowIfNull(pin);
        Name = pin.Name;
        _functionValue = pin.Role;
        Function = PinSection.PinFunctionName(pin.Role);
        MaxCurrent = pin.MaxCurrentA?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
        Csa = pin.RecommendedCsaMm2?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
        DrawnIn = drawnIn;
        SymbolPin = symbolPin;
        NotDrawn = notDrawn;
        OnPropertyChanged(nameof(NameCell));
        OnPropertyChanged(nameof(MaxCurrentCell));
        OnPropertyChanged(nameof(CsaCell));
        OnPropertyChanged(nameof(FunctionChoice));
    }

    private void Commit(string cell, string? value, string current)
    {
        if (!string.Equals(value?.Trim(), current, StringComparison.Ordinal))
        {
            _commit?.Invoke(this, cell, value ?? string.Empty);
        }
    }
}

/// <summary>D-98: the text a dragged pin row carries (a part pin, so a drop elsewhere reads it as plain text).</summary>
public static class PinDrag
{
    private const string Prefix = "dcad-part-pin\t";

    public static string Text(LocalPinRef pin) => Prefix + pin.Port + "\t" + pin.Pin;

    public static LocalPinRef? Read(string? text)
    {
        if (text is null || !text.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return null;
        }

        var parts = text[Prefix.Length..].Split('\t');
        return parts.Length == 2 && parts[0].Length > 0 && parts[1].Length > 0 ? new LocalPinRef(parts[0], parts[1]) : null;
    }
}

/// <summary>D-98: a group of the pin grid - the drawing that draws its pins, or none.</summary>
public sealed record PinGroupHeader(string Title, int Count)
{
    public string Text => LibraryStrings.Format(LibraryStrings.PinGroupHeader, Title, Count);
}

/// <summary>D-98: what the grid lists - the rows that pass the filter, grouped by the drawing that draws them (in the
/// part's order, the pins drawn nowhere last) when grouping is on.</summary>
public static class PinGrid
{
    public static IReadOnlyList<object> Items(IReadOnlyList<PinRow> rows, string? filter, bool grouped)
    {
        ArgumentNullException.ThrowIfNull(rows);
        var shown = rows.Where(r => Matches(r, filter)).ToList();
        if (!grouped)
        {
            return shown;
        }

        var items = new List<object>();
        foreach (var group in shown.GroupBy(r => r.NotDrawn ? null : r.DrawnIn).OrderBy(g => g.Key is null ? 1 : 0))
        {
            items.Add(new PinGroupHeader(group.Key ?? LibraryStrings.NotDrawn, group.Count()));
            items.AddRange(group);
        }

        return items;
    }

    /// <summary>A filter matches the pin, its name, its channel or its I/O kind, ignoring case.</summary>
    public static bool Matches(PinRow row, string? filter)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (string.IsNullOrWhiteSpace(filter))
        {
            return true;
        }

        var text = filter.Trim();
        return row.Pin.Contains(text, StringComparison.OrdinalIgnoreCase)
            || row.Name.Contains(text, StringComparison.OrdinalIgnoreCase);
    }
}
