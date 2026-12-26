// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Library.PartEditor.Editing;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>A kind the selected channels may be set to in a project, with its tick; null when some of them may.</summary>
public sealed partial class ChannelAlsoChoice(ChannelType type, bool? isOn, Action<ChannelType, bool> set) : ObservableObject
{
    [ObservableProperty]
    private bool? _isOn = isOn;

    public string Name => type.Name;

    partial void OnIsOnChanged(bool? value)
    {
        if (value is { } on)
        {
            set(type, on);
        }
    }
}

/// <summary>CR-53: the table of I/O channels in step two - a controller has many, so they are added by the run and changed together.</summary>
public sealed partial class NewPartViewModel
{
    private bool _changingPicked;

    /// <summary>A run was added at the end of the table: the view shows it.</summary>
    public event EventHandler? ChannelsAdded;

    /// <summary>The line that adds channels.</summary>
    public NewChannelsViewModel NewChannels { get; }

    public ObservableCollection<PartChannelViewModel> Channels { get; } = [];

    /// <summary>The lines selected in the table; a run just added is.</summary>
    public ObservableCollection<PartChannelViewModel> PickedChannels { get; } = [];

    public IReadOnlyList<ChannelType> ChannelTypes => _channelTypes;

    /// <summary>Step two shows the table: a controller, or a part that has a channel.</summary>
    public bool ShowsChannels => Channels.Count > 0 || (_channelTypes.Count > 0 && _template?.Group.IsWithin(PartStarts.Controllers) == true);

    /// <summary>"52 pins: 32 Digital input, 16 PWM output, 2 CAN channel"; with the connectors when there are several.</summary>
    public string ChannelsText => Channels.Count == 0 ? LibraryStrings.ChannelsNone
        : LibraryStrings.Format(LibraryStrings.ChannelsCount, Channels.Sum(c => c.Pins.Count), ConnectorsText(),
            string.Join(", ", Channels.GroupBy(c => c.Type).OrderBy(g => g.Key.IsPlain).ThenBy(g => g.Key.Kind).Select(g => $"{g.Count()} {g.Key.Name}")));

    /// <summary>" (X1 24, X2 12 pins)" for several connectors: how a connector that was mistyped is seen.</summary>
    private string ConnectorsText()
    {
        var ports = UsedPins().Concat(PlainPins()).Concat((ParsePins().Pins ?? []).Select(p => Names.Read(p))).Distinct().GroupBy(p => p.Port).ToList();
        return ports.Count < 2 ? string.Empty
            : " " + LibraryStrings.Format(LibraryStrings.ChannelsConnectors, string.Join(", ", ports.Select(p => $"{p.Key} {p.Count()}")));
    }

    /// <summary>All lines are ticked, none (false), or some.</summary>
    public bool? AllPicked => PickedChannels.Count == 0 ? false : PickedChannels.Count == Channels.Count ? true : null;

    /// <summary>The box over the table: every line, or none when some are ticked already.</summary>
    public void PickAll()
    {
        var all = PickedChannels.Count == 0;
        PickedChannels.Clear();
        foreach (var channel in all ? Channels.ToList() : [])
        {
            PickedChannels.Add(channel);
        }
    }

    public bool HasPicked => IsEditable && PickedChannels.Count > 0;

    public string PickedText => LibraryStrings.Format(LibraryStrings.ChannelsPicked, PickedChannels.Count);

    /// <summary>What the selected channels are, null when they differ; setting it changes them all.</summary>
    public ChannelType? PickedType
    {
        get => PickedChannels.Select(c => c.Type).Distinct().ToList() is [var one] ? one : null;
        set
        {
            if (value is not null)
            {
                ChangePicked(c => c.Type = value);
            }
        }
    }

    public bool PickedHaveMaxCurrent => PickedChannels.Any(c => c.HasMaxCurrent);

    /// <summary>The largest current of the selected channels, empty when they differ; setting it changes them all.</summary>
    public string PickedMaxCurrent
    {
        get => PickedChannels.Where(c => c.HasMaxCurrent).Select(c => c.MaxCurrent).Distinct().ToList() is [var one] ? one : string.Empty;
        set => ChangePicked(c => c.MaxCurrent = c.HasMaxCurrent ? value ?? string.Empty : c.MaxCurrent);
    }

    /// <summary>Some other kind fits every selected channel.</summary>
    public bool PickedCanBeOther => OtherKinds().Any();

    /// <summary>*Can also be*: the kinds to tick for the selected channels, made when the list is opened (<see cref="ReadAlso"/>).</summary>
    public ObservableCollection<ChannelAlsoChoice> AlsoChoices { get; } = [];

    /// <summary>Opens the list for the selected lines; for <paramref name="line"/> alone when it is not one of them.</summary>
    public void ReadAlso(PartChannelViewModel? line)
    {
        if (line is not null && !PickedChannels.Contains(line))
        {
            PickedChannels.Clear();
            PickedChannels.Add(line);
        }

        AlsoChoices.Clear();
        foreach (var kind in OtherKinds())
        {
            var fits = PickedChannels.Where(c => c.CouldBe(kind)).ToList();
            var on = fits.Count(c => c.IsAlso(kind));
            AlsoChoices.Add(new ChannelAlsoChoice(kind, on == 0 ? false : on == fits.Count ? true : null, (type, set) => ChangePicked(c => c.SetAlso(type, set))));
        }
    }

    IReadOnlyList<string> IChannelTable.ChannelNames => [.. Channels.Select(c => c.Name.Trim())];

    IReadOnlyList<string> IChannelTable.NamesOf(FunctionTypeId type) => [.. Channels.Where(c => c.Type.Type.Id == type).Select(c => c.Name.Trim())];

    string IChannelTable.FirstConnector => Names.First;

    string IChannelTable.NextPin(string connector, int count)
    {
        var used = UsedPins().ToHashSet();
        var free = FreePins(connector).First(p => !Enumerable.Range(0, count).Any(i => used.Contains(p with { Pin = ChannelSeries.At(p.Pin, i, count) })));
        return Names.Read(free.Pin, connector) == free ? free.Pin : free.ToString();
    }

    LocalPinRef IChannelTable.PinOf(string text, string connector) => Names.Read(text, connector);

    string IChannelTable.Write(LocalPinRef pin) => Names.Write(pin);

    bool IChannelTable.IsTaken(LocalPinRef pin) => UsedPins().Contains(pin);

    void IChannelTable.Add(IReadOnlyList<PartFunction> channels)
    {
        PickedChannels.Clear();
        PasteText = null;
        LeavePlain([.. channels.SelectMany(c => c.Points.Values)]);
        var added = channels.Select(c => AddChannel(c, _channelTypes.First(t => t.Type.Id == c.Type), isNew: true)).ToList();
        added.ForEach(PickedChannels.Add);
        Update();
        ChannelsAdded?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>A pin that was only a pin is given to a channel: its line goes.</summary>
    private void LeavePlain(HashSet<LocalPinRef> given)
    {
        foreach (var line in Channels.Where(c => c.Type.IsPlain && c.Pins.Select(p => Names.Read(p)).Any(given.Contains)).ToList())
        {
            Channels.Remove(line);
        }
    }

    // A channel that is of the kind already is no reason to leave the kind out for the others.
    private IEnumerable<ChannelType> OtherKinds() =>
        _channelTypes.Where(t => PickedChannels.Any(c => c.CouldBe(t)) && PickedChannels.All(c => c.Type == t || c.CouldBe(t)));

    [RelayCommand]
    private void RemovePicked() => Remove([.. PickedChannels]);

    [RelayCommand]
    private void RemoveChannel(PartChannelViewModel? channel)
    {
        if (channel is not null)
        {
            Remove([channel]);
        }
    }

    private void Remove(IReadOnlyList<PartChannelViewModel> channels)
    {
        PickedChannels.Clear();
        foreach (var channel in channels)
        {
            Channels.Remove(channel);
        }

        NewChannels.Propose();
        Update();
    }

    private void ChangePicked(Action<PartChannelViewModel> change)
    {
        _changingPicked = true;
        foreach (var channel in PickedChannels.ToList())
        {
            change(channel);
        }

        _changingPicked = false;
        OnChannelChanged();
    }

    private void OnChannelChanged()
    {
        if (!_changingPicked)
        {
            TellPicked();
            Update();
        }
    }

    private void TellPicked()
    {
        OnPropertyChanged(nameof(HasPicked));
        OnPropertyChanged(nameof(AllPicked));
        OnPropertyChanged(nameof(PickedText));
        OnPropertyChanged(nameof(PickedType));
        OnPropertyChanged(nameof(PickedHaveMaxCurrent));
        OnPropertyChanged(nameof(PickedMaxCurrent));
        OnPropertyChanged(nameof(PickedCanBeOther));
    }

    /// <summary>A pin nothing is drawn for, as a line of the table.</summary>
    private static PartFunction PlainPin(ChannelType plain, LocalPinRef at, string name) => new()
    {
        Id = plain.Type.Id.Id,
        Type = plain.Type.Id,
        Name = name,
        Points = ValueDictionary<string, LocalPinRef>.Empty.SetItem(PartChannels.PlainPoint, at),
    };

    /// <summary>The I/O block of a function; null for any other piece.</summary>
    private ChannelType? ChannelTypeOf(PartFunction function) => _channelTypes.FirstOrDefault(t => t.Type.Id == function.Type);

    private PartChannelViewModel AddChannel(PartFunction function, ChannelType type, bool isNew)
    {
        var channel = new PartChannelViewModel(function, type, _channelTypes, _maxCurrent, isNew, Names, OnChannelChanged);
        Channels.Add(channel);
        return channel;
    }

    /// <summary>The channels as functions of the part; the id of a new one is made from its name (<c>out0104</c>).</summary>
    private List<PartFunction> ChannelFunctions()
    {
        var made = new List<PartFunction>();
        var taken = Pieces.Select(p => p.Id).Concat(Channels.Where(c => c.HasOwnId).Select(c => c.Function(null).Id)).ToHashSet(StringComparer.Ordinal);
        foreach (var channel in Channels.Where(c => !c.Type.IsPlain))
        {
            string? id = null;
            if (!channel.HasOwnId)
            {
                var name = PartStarts.Slug(channel.Name) is { Length: > 0 } slug ? slug : channel.Type.Type.Id.Id;
                id = name;
                for (var n = 2; !taken.Add(id); n++)
                {
                    id = name + "-" + n.ToString(System.Globalization.CultureInfo.InvariantCulture);
                }
            }

            made.Add(channel.Function(id));
        }

        return made;
    }

    private Part WithoutChannels(Part part) => part with { Functions = [.. part.Functions.Where(f => ChannelTypeOf(f) is null)] };
}
