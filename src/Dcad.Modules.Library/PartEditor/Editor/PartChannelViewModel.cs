// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using CommunityToolkit.Mvvm.ComponentModel;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Library.PartEditor.Editing;

namespace Dcad.Modules.Library.PartEditor.Editor;

/// <summary>
/// CR-53: an I/O channel of the new part, one line of the table of step two - its name, what it is, its pins, its largest current. It
/// has no picture: a page draws channels as cards or boxes (CR-50, CR-51).
/// </summary>
public sealed partial class PartChannelViewModel : ObservableObject
{
    private readonly PartFunction _function;
    private readonly AttributeDef? _current;
    private readonly PinNames _names;
    private readonly Action _changed;
    private readonly string _heldCurrent; // as shown: one nobody typed over is kept as it is stored
    private readonly List<FunctionTypeId> _also;
    private ChannelType _type;

    [ObservableProperty]
    private string _name;

    /// <summary>The pins in the order of the type's points (<c>49, 48</c> for H and L).</summary>
    [ObservableProperty]
    private string _pinsText;

    [ObservableProperty]
    private string _maxCurrent;

    /// <param name="function">The channel as the copied part or the line that adds channels gives it.</param>
    /// <param name="isNew">It takes its id from its name; one that was copied keeps its id.</param>
    /// <param name="names">How a pin is written.</param>
    public PartChannelViewModel(PartFunction function, ChannelType type, IReadOnlyList<ChannelType> types, AttributeDef? current, bool isNew, PinNames names, Action changed)
    {
        ArgumentNullException.ThrowIfNull(function);
        ArgumentNullException.ThrowIfNull(type);
        _function = function;
        _type = type;
        _current = current;
        _names = names;
        _changed = changed;
        Types = types;
        IsNew = isNew;
        _also = [.. function.Alternatives];
        _name = function.Name;
        var points = type.Type.IsDynamic ? function.Points.Keys.OrderBy(p => p.Length).ThenBy(p => p, StringComparer.Ordinal) : type.Type.Points.Where(function.Points.ContainsKey);
        _pinsText = string.Join(", ", points.Select(p => names.Write(function.Points[p])));
        _maxCurrent = _heldCurrent = function.Values.GetValueOrDefault(DeviceIo.MaxCurrent) is { Length: > 0 } stored && current is not null ? current.FormatValue(stored) : string.Empty;
    }

    public IReadOnlyList<ChannelType> Types { get; }

    public bool IsNew { get; }

    /// <summary>It is a function of the part already: its id stays. A new line, or one that was only a pin, takes its id from its name.</summary>
    public bool HasOwnId => !IsNew && _function.Type != PartChannels.PlainPin;

    /// <summary>What the channel is. A list that is made again says null for a moment; that changes nothing.</summary>
    public ChannelType Type
    {
        get => _type;
        set
        {
            if (value is null || value == _type)
            {
                return;
            }

            if (_also.IndexOf(value.Type.Id) is var at and >= 0)
            {
                _also[at] = _type.Type.Id; // it could be set to that anyway: they change places
            }

            _type = value;
            OnPropertyChanged();
            TellAlso();
            OnPropertyChanged(nameof(HasMaxCurrent));
            OnPropertyChanged(nameof(PointsText));
            _changed();
        }
    }

    /// <summary>The other kinds a project may set the channel to, in a word each (<c>PWM, LS</c>); "+" when there are none yet.</summary>
    public string AlsoText => Also() is { Count: > 0 } also ? string.Join(", ", also.Select(a => TypeOf(a)?.Word ?? a.Id)) : CanBeOther ? "+" : string.Empty;

    /// <summary>The same with their whole names.</summary>
    public string AlsoNames => Also() is { Count: > 0 } also ? string.Join(", ", also.Select(a => TypeOf(a)?.Name ?? a.Id)) : LibraryStrings.ChannelAlsoTip;

    /// <summary>Some other kind has the same points.</summary>
    public bool CanBeOther => Types.Any(CouldBe);

    /// <summary>The type has a largest current.</summary>
    public bool HasMaxCurrent => Takes(_type, _current);

    /// <summary>The points its pins are on, in their order, said for a type of several (<c>H, L</c>).</summary>
    public string PointsText => _type.Type.Points.Count > 1 ? string.Join(", ", _type.PointsFor(Pins.Count) ?? _type.Type.Points) : string.Empty;

    /// <summary>The channel in a message: its name, else what it is.</summary>
    public string Said => Name.Trim() is { Length: > 0 } name ? name : _type.Name;

    public IReadOnlyList<string> Pins => ChannelSeries.Pins(PinsText ?? string.Empty) ?? [];

    /// <summary>Each point with its pin, and the pin it was on in the copied part; empty while the pins do not fit the type.</summary>
    public IReadOnlyList<(string Point, LocalPinRef Pin, LocalPinRef? Was)> Map =>
        _type.PointsFor(Pins.Count) is { } points
            ? [.. points.Zip(Pins, (point, pin) => (point, _names.Read(pin), !IsNew && _function.Points.TryGetValue(point, out var was) ? was : (LocalPinRef?)null))]
            : [];

    /// <summary>What is wrong with the line; null when it can be saved.</summary>
    public string? Problem =>
        _type.PointsFor(Pins.Count) is null ? LibraryStrings.Format(LibraryStrings.ChannelPinsMissing, Said, string.Join(", ", _type.Type.IsDynamic ? _type.Needed : _type.Type.Points))
        : HasMaxCurrent && _current!.ParseValue(MaxCurrent ?? string.Empty) is null ? LibraryStrings.Format(LibraryStrings.CheckAttributeInvalid, Said, MaxCurrent!)
        : null;

    /// <summary>The channel may be set to <paramref name="type"/> in a project: another kind on the same points (ADR 0023 §2).</summary>
    public bool CouldBe(ChannelType type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return type != _type && type.Type.Accepts(PointNames);
    }

    public bool IsAlso(ChannelType type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return Also().Contains(type.Type.Id);
    }

    /// <summary>Lets the channel be set to <paramref name="type"/> too, or no more; nothing for a kind it could not be.</summary>
    public void SetAlso(ChannelType type, bool on)
    {
        if (!CouldBe(type) || IsAlso(type) == on)
        {
            return;
        }

        _also.Remove(type.Type.Id);
        if (on)
        {
            _also.Add(type.Type.Id);
        }

        TellAlso();
        _changed();
    }

    /// <summary>A channel of <paramref name="type"/> has a largest current that can be typed.</summary>
    public static bool Takes(ChannelType type, AttributeDef? current)
    {
        ArgumentNullException.ThrowIfNull(type);
        return current is not null && type.Type.Properties.Contains(DeviceIo.MaxCurrent);
    }

    /// <summary>The function as typed. A channel made another kind keeps what the new block takes too; a kind it could be set to anyway
    /// changes places with the one it was.</summary>
    /// <param name="id">The id of a new channel.</param>
    public PartFunction Function(string? id)
    {
        var type = _type.Type;
        var points = ValueDictionary.Create(Map.Select(p => new KeyValuePair<string, LocalPinRef>(p.Point, p.Pin)));
        var values = ValueDictionary.Create(_function.Values.Where(v => type.Properties.Contains(v.Key)));
        if (HasMaxCurrent && (IsNew || MaxCurrent != _heldCurrent) && _current!.ParseValue(MaxCurrent ?? string.Empty) is { } stored)
        {
            values = stored.Length == 0 ? values.Remove(DeviceIo.MaxCurrent) : values.SetItem(DeviceIo.MaxCurrent, stored);
        }

        return _function with
        {
            Id = !HasOwnId && id is not null ? id : _function.Id,
            Type = type.Id,
            Name = Name.Trim(),
            Points = points,
            Values = values,
            Alternatives = [.. Also()],
            Symbol = type.Id == _function.Type ? _function.Symbol : null,
        };
    }

    /// <summary>The pins of the channel: a pin of the copied part keeps its data; its name follows the channel's when it was made from it.</summary>
    /// <param name="held">The copied part's pin of this id; null when it has none.</param>
    public IEnumerable<(LocalPinRef At, PinDef Pin, LocalPinRef? Was)> PinDefs(Func<LocalPinRef, PinDef?> held)
    {
        ArgumentNullException.ThrowIfNull(held);
        var map = Map;
        foreach (var (point, pin, was) in map)
        {
            var name = PartChannels.PinName(Name.Trim(), point, map.Count);
            if (was is not { } from || held(from) is not { } before)
            {
                yield return (pin, new PinDef { Id = pin.Pin, Name = name, Role = PartChannels.RoleOf(_type.Kind, point) }, null);
                continue;
            }

            var followed = before.Name.Length == 0 || before.Name == PartChannels.PinName(_function.Name, point, _function.Points.Count);
            yield return (pin, before with
            {
                Id = pin.Pin,
                Name = followed ? name : before.Name,
                Role = _type.Type.Id == _function.Type ? before.Role : PartChannels.RoleOf(_type.Kind, point),
            }, from);
        }
    }

    private IReadOnlyList<string> PointNames => _type.PointsFor(Pins.Count) ?? _type.Needed;

    private ChannelType? TypeOf(FunctionTypeId id) => Types.FirstOrDefault(t => t.Type.Id == id);

    /// <summary>The other kinds that fit what the channel is now; one no library knows any more is kept.</summary>
    private List<FunctionTypeId> Also() => [.. _also.Where(a => a != _type.Type.Id && TypeOf(a)?.Type.Accepts(PointNames) != false)];

    private void TellAlso()
    {
        OnPropertyChanged(nameof(AlsoText));
        OnPropertyChanged(nameof(AlsoNames));
        OnPropertyChanged(nameof(CanBeOther));
    }

    partial void OnNameChanged(string value) => _changed();

    partial void OnPinsTextChanged(string value)
    {
        OnPropertyChanged(nameof(PointsText));
        TellAlso();
        _changed();
    }

    partial void OnMaxCurrentChanged(string value) => _changed();
}
