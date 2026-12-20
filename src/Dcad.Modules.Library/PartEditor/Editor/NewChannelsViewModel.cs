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

    /// <summary>A pin no point is on yet.</summary>
    string NextPin();

    /// <summary>The pin a text names (<c>X2.5</c>).</summary>
    LocalPinRef PinOf(string text);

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
        PinsText = _table.NextPin();
        _proposing = false;
        Refresh();
    }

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
            Propose();
            if (ChannelSeries.At(run.Pins[^1], 1, 2) is var next && !_table.IsTaken(_table.PinOf(next)))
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
        if (_table.NamesOf(type.Type.Id) is [.., var last] && last.Length > 0 && ChannelSeries.At(last, 1, 2) is var next && !_table.ChannelNames.Contains(next))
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
    private sealed record Run(IReadOnlyList<PartFunction>? Channels, IReadOnlyList<string> Pins, string? Problem)
    {
        public string PinsOf(int channel)
        {
            var each = Pins.Count / Channels!.Count;
            return string.Join(", ", Pins.Skip(channel * each).Take(each));
        }
    }

    private static Run Not(string? problem) => new(null, [], problem);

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
        if (ChannelSeries.Pins(PinsText ?? string.Empty) is not { } pins)
        {
            return Not(LibraryStrings.ChannelsPinsInvalid);
        }

        if (pins.Count == 1 && needed > 1)
        {
            pins = [.. Enumerable.Range(0, needed).Select(i => ChannelSeries.At(pins[0], i, needed))];
        }

        if (pins.Count == 0 || pins.Count % count != 0 || type.PointsFor(pins.Count / count) is not { } points)
        {
            return Not(LibraryStrings.Format(LibraryStrings.ChannelsPinCount, needed, pins.Count));
        }

        if (pins.GroupBy(_table.PinOf).FirstOrDefault(g => g.Count() > 1) is { } twice)
        {
            return Not(LibraryStrings.Format(LibraryStrings.PiecePinTwice, twice.First()));
        }

        if (pins.FirstOrDefault(p => _table.IsTaken(_table.PinOf(p))) is { } taken)
        {
            return Not(LibraryStrings.Format(LibraryStrings.ChannelsPinTaken, taken));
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
            Name = ChannelSeries.At(FirstName ?? string.Empty, i, count),
            Points = ValueDictionary.Create(points.Select((p, n) => new KeyValuePair<string, LocalPinRef>(p, _table.PinOf(pins[(i * points.Count) + n])))),
            Values = values,
        })], pins, null);
    }

    partial void OnCountChanged(string value) => Refresh();

    partial void OnFirstNameChanged(string value) => Refresh();

    partial void OnPinsTextChanged(string value) => Refresh();

    partial void OnMaxCurrentChanged(string value) => Refresh();
}
