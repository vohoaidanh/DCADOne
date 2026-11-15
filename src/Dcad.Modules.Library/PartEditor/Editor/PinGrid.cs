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
    public const string IoKind = "ioKind";
    public const string Channel = "channel";

    /// <summary>The pin functions offered by a function cell, by their stored names.</summary>
    public static IReadOnlyList<FieldChoice> Functions { get; } =
        [.. Enum.GetValues<PinFunction>().Select(f => new FieldChoice(f.ToString(), PinSection.PinFunctionName(f)))];

    /// <summary>The I/O kinds offered by an I/O cell ("-" = no channel, CR-15).</summary>
    public static IReadOnlyList<FieldChoice> IoKindChoices { get; } =
        [new FieldChoice("-", "–"), .. IoKinds.All.Select(k => new FieldChoice(IoKinds.Code(k), IoKinds.Code(k)))];

    public static IPartEdit? Edit(Part part, LocalPinRef pin, string cell, string value)
    {
        ArgumentNullException.ThrowIfNull(part);
        ArgumentNullException.ThrowIfNull(value);
        return cell switch
        {
            PartPin => PinEdits.Rename(part, pin, value),
            Name => PartEdits.PinField(pin, LibraryStrings.FieldPinName, value, x => x with { Name = value.Trim() }),
            Function => Enum.TryParse<PinFunction>(value, out var f)
                ? PartEdits.PinField(pin, LibraryStrings.FieldPinFunction, PinSection.PinFunctionName(f), x => x with { Function = f })
                : null,
            MaxCurrent => PinSection.ParseNumber(value, out var max)
                ? PartEdits.PinField(pin, LibraryStrings.FieldMaxCurrent, value, x => x with { MaxCurrentA = max })
                : null,
            Csa => PinSection.ParseNumber(value, out var csa)
                ? PartEdits.PinField(pin, LibraryStrings.FieldCsa, value, x => x with { RecommendedCsaMm2 = csa })
                : null,
            IoKind => PartEdits.PinField(pin, LibraryStrings.FieldIoKind, value, x => PinEdits.WithChannel(x, value, null)),
            Channel => PartEdits.PinField(pin, LibraryStrings.FieldChannel, value, x => PinEdits.WithChannel(x, null, value.Trim())),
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

    /// <summary>CR-15: the pin's I/O kind (short code) and channel name, empty for a pin that is no channel.</summary>
    [ObservableProperty]
    private string _io = string.Empty;

    [ObservableProperty]
    private string _channel = string.Empty;

    /// <summary>The drawing (role) that draws it, or "not drawn".</summary>
    [ObservableProperty]
    private string _drawnIn = string.Empty;

    [ObservableProperty]
    private string _symbolPin = string.Empty;

    /// <summary>No drawing draws it while the part has drawings (a warning in the grid).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DrawnMark))]
    private bool _notDrawn;

    private PinFunction _functionValue;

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

    public string ChannelCell
    {
        get => Channel;
        set => Commit(PinCells.Channel, value, Channel);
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

    public FieldChoice? IoChoice
    {
        get => PinCells.IoKindChoices.FirstOrDefault(c => c.Value == (Io.Length == 0 ? "-" : Io));
        set
        {
            if (value is not null)
            {
                Commit(PinCells.IoKind, value.Value, Io.Length == 0 ? "-" : Io);
            }
        }
    }

    /// <summary>The row read again from the draft (in place, so a cell keeps its focus).</summary>
    public void Update(PinDef pin, string drawnIn, string symbolPin, bool notDrawn)
    {
        ArgumentNullException.ThrowIfNull(pin);
        Name = pin.Name;
        _functionValue = pin.Function;
        Function = PinSection.PinFunctionName(pin.Function);
        MaxCurrent = pin.MaxCurrentA?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
        Csa = pin.RecommendedCsaMm2?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
        Io = pin.Io is { } channel ? IoKinds.Code(channel.Kind) : string.Empty;
        Channel = pin.Io?.ChannelName ?? string.Empty;
        DrawnIn = drawnIn;
        SymbolPin = symbolPin;
        NotDrawn = notDrawn;
        OnPropertyChanged(nameof(NameCell));
        OnPropertyChanged(nameof(MaxCurrentCell));
        OnPropertyChanged(nameof(CsaCell));
        OnPropertyChanged(nameof(ChannelCell));
        OnPropertyChanged(nameof(FunctionChoice));
        OnPropertyChanged(nameof(IoChoice));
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
            || row.Name.Contains(text, StringComparison.OrdinalIgnoreCase)
            || row.Channel.Contains(text, StringComparison.OrdinalIgnoreCase)
            || row.Io.Contains(text, StringComparison.OrdinalIgnoreCase);
    }
}
