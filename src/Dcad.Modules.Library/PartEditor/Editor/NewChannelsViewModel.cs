// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Library.PartEditor.Editing;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>What the line that adds channels asks of the dialog it is in.</summary>
public interface IChannelTable
{
    IReadOnlyList<string> ChannelNames { get; }

    /// <summary>The names of the channels of a type, in the table's order.</summary>
    IReadOnlyList<string> NamesOf(FunctionTypeId type);

    /// <summary>The connector a new run is put on first.</summary>
    string FirstConnector { get; }

    /// <summary>The first pin of the connector from which <paramref name="count"/> pins in a row have no point yet.</summary>
    string NextPin(string connector, int count);

    /// <summary>The pin a text names: one of <paramref name="connector"/>, unless it says another (<c>X2.5</c>).</summary>
    LocalPinRef PinOf(string text, string connector);

    /// <summary>The pin as the table writes it.</summary>
    string Write(LocalPinRef pin);

    /// <summary>A channel or a piece is on the pin.</summary>
    bool IsTaken(LocalPinRef pin);

    void Add(IReadOnlyList<PartFunction> channels);
}

/// <summary>
/// CR-53: the line that adds a run of channels at once - what they are, how many, the name of the first and the pins; names and pins
/// count up. It says what it will add before it does, and proposes the next run afterwards.
/// </summary>
public sealed partial class NewChannelsViewModel : ObservableObject
{
    /// <summary>The most channels of one run.</summary>
    public const int Most = 400;

    private readonly IChannelTable _table;
    private readonly AttributeDef? _current;
    private ChannelType? _type;
    private bool _proposing;

    [ObservableProperty]
    private string _count = "8";

    /// <summary>The connector the pins are on; one the part has not got yet is made.</summary>
    [ObservableProperty]
    private string _connector = string.Empty;

    [ObservableProperty]
    private string _firstName = string.Empty;

    /// <summary>The first pin, from which the others count up, or all of them (<c>1..8, 12, X2.1..X2.4</c>).</summary>
    [ObservableProperty]
    private string _pinsText = string.Empty;

    [ObservableProperty]
    private string _maxCurrent = string.Empty;

    /// <summary>What *Add* adds (<c>DI1 … DI16 on pins 1 … 16</c>), or why it cannot.</summary>
    [ObservableProperty]
    private string _preview = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AddCommand))]
    private bool _canAdd;

    public NewChannelsViewModel(IChannelTable table, IReadOnlyList<ChannelType> types, AttributeDef? current)
    {
        ArgumentNullException.ThrowIfNull(types);
        _table = table;
        _current = current;
        Types = types;
        _type = types.Count > 0 ? types[0] : null;
        _connector = table.FirstConnector;
    }

    public IReadOnlyList<ChannelType> Types { get; }

    public ChannelType? Type
    {
        get => _type;
        set
        {
            if (value is null || value == _type)
            {
                return;
            }

            _type = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasMaxCurrent));
            ProposeName();
            Refresh();
        }
    }

    public bool HasMaxCurrent => _type is not null && PartChannelViewModel.Takes(_type, _current);

    /// <summary>The next run: the names go on where those of the type end, on the next free pin.</summary>
    public void Propose()
    {
        ProposeName();
        _proposing = true;
        PinsText = _table.NextPin(Port, Needed);
        _proposing = false;
        Refresh();
    }

    /// <summary>The pins of the run as it is set.</summary>
    private int Needed => (_type?.Needed.Count ?? 1) * (int.TryParse(Count, NumberStyles.None, CultureInfo.InvariantCulture, out var count) ? Math.Clamp(count, 1, Most) : 1);

    /// <summary>The table or a field changed: what would be added, or what is wrong.</summary>
    public void Refresh()
    {
        if (_proposing)
        {
            return;
        }

        var run = Made();
        CanAdd = run.Channels is not null;
        Preview = run.Channels is not { } channels ? run.Problem ?? string.Empty
            : _type!.IsPlain ? LibraryStrings.Format(LibraryStrings.ChannelsPreviewPlain, string.Join(", ", new[] { run.PinsOf(0), run.PinsOf(channels.Count - 1) }.Distinct()))
            : channels.Count == 1 ? LibraryStrings.Format(LibraryStrings.ChannelsPreviewOne, channels[0].Name, run.PinsOf(0))
            : LibraryStrings.Format(LibraryStrings.ChannelsPreview, channels[0].Name, channels[^1].Name, run.PinsOf(0), run.PinsOf(channels.Count - 1));
    }

    [RelayCommand(CanExecute = nameof(CanAdd))]
    private void Add()
    {
        var run = Made();
        if (run.Channels is { } channels)
        {
            _table.Add(channels);
            _proposing = true;
            Connector = run.Pins[^1].Port;
            _proposing = false;
            Propose();
            if (ChannelSeries.At(run.Pins[^1].Pin, 1, 2) is var next && !_table.IsTaken(_table.PinOf(next, Port)))
            {
                PinsText = next; // goes on after A16, not at 1
            }
        }
    }

    private void ProposeName()
    {
        if (_type is not { } type)
        {
            return;
        }

        _proposing = true;
        if (type.IsPlain)
        {
            FirstName = string.Empty; // a pin nothing is on is mostly called nothing
        }
        else if (_table.NamesOf(type.Type.Id) is [.., var last] && last.Length > 0 && ChannelSeries.At(last, 1, 2) is var next && !_table.ChannelNames.Contains(next))
        {
            FirstName = next;
        }
        else
        {
            var n = 1;
            while (_table.ChannelNames.Contains(type.Prefix + n.ToString(CultureInfo.InvariantCulture)))
            {
                n++;
            }

            FirstName = type.Prefix + n.ToString(CultureInfo.InvariantCulture);
        }

        _proposing = false;
    }

    /// <summary>The channels to add with their pins one after the other, or why there are none.</summary>
    private sealed record Run(IReadOnlyList<PartFunction>? Channels, IReadOnlyList<LocalPinRef> Pins, Func<LocalPinRef, string> Write, string? Problem)
    {
        public string PinsOf(int channel)
        {
            var each = Pins.Count / Channels!.Count;
            return string.Join(", ", Pins.Skip(channel * each).Take(each).Select(Write));
        }
    }

    private Run Not(string? problem) => new(null, [], _table.Write, problem);

    private string Port => Connector?.Trim() is { Length: > 0 } named ? named : _table.FirstConnector;

    private Run Made()
    {
        if (_type is not { } type)
        {
            return Not(null);
        }

        if (!int.TryParse(Count, NumberStyles.None, CultureInfo.InvariantCulture, out var count) || count is < 1 or > Most)
        {
            return Not(LibraryStrings.Format(LibraryStrings.ChannelsCountInvalid, Most));
        }

        var needed = count * type.Needed.Count;
        if (ChannelSeries.Pins(PinsText ?? string.Empty) is not { } typed)
        {
            return Not(LibraryStrings.ChannelsPinsInvalid);
        }

        if (typed.Count == 1 && needed > 1)
        {
            typed = [.. Enumerable.Range(0, needed).Select(i => ChannelSeries.At(typed[0], i, needed))];
        }

        List<LocalPinRef> pins = [.. typed.Select(p => _table.PinOf(p, Port))];

        if (pins.Count == 0 || pins.Count % count != 0 || type.PointsFor(pins.Count / count) is not { } points)
        {
            return Not(LibraryStrings.Format(LibraryStrings.ChannelsPinCount, needed, pins.Count));
        }

        if (pins.GroupBy(p => p).FirstOrDefault(g => g.Count() > 1) is { } twice)
        {
            return Not(LibraryStrings.Format(LibraryStrings.PiecePinTwice, _table.Write(twice.Key)));
        }

        if (pins.Where(_table.IsTaken).Take(1).ToList() is [var taken])
        {
            return Not(LibraryStrings.Format(LibraryStrings.ChannelsPinTaken, _table.Write(taken)));
        }

        var current = HasMaxCurrent ? _current!.ParseValue(MaxCurrent ?? string.Empty) : string.Empty;
        if (current is null)
        {
            return Not(LibraryStrings.Format(LibraryStrings.CheckAttributeInvalid, LibraryStrings.FieldMaxCurrent, MaxCurrent!));
        }

        var values = current.Length == 0 ? ValueDictionary<string, string>.Empty : ValueDictionary<string, string>.Empty.SetItem(DeviceIo.MaxCurrent, current);
        return new Run([.. Enumerable.Range(0, count).Select(i => new PartFunction
        {
            Id = type.Type.Id.Id,
            Type = type.Type.Id,
            Name = type.IsPlain && string.IsNullOrWhiteSpace(FirstName) ? string.Empty : ChannelSeries.At(FirstName ?? string.Empty, i, count),
            Points = ValueDictionary.Create(points.Select((p, n) => new KeyValuePair<string, LocalPinRef>(p, pins[(i * points.Count) + n]))),
            Values = values,
        })], pins, _table.Write, null);
    }

    partial void OnCountChanged(string value) => Refresh();

    /// <summary>Another connector is counted from its own first free pin.</summary>
    partial void OnConnectorChanged(string value)
    {
        if (!_proposing)
        {
            _proposing = true;
            PinsText = _table.NextPin(Port, Needed);
            _proposing = false;
            Refresh();
        }
    }

    partial void OnFirstNameChanged(string value) => Refresh();

    partial void OnPinsTextChanged(string value) => Refresh();

    partial void OnMaxCurrentChanged(string value) => Refresh();
}
