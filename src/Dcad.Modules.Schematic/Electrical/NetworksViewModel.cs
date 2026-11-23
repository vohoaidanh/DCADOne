// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands.Electrical;
using Dcad.Core.Model;
using Dcad.Engine.Electrical;
using Dcad.Engine.Reports;
using Dcad.Sdk.Reports;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Electrical;

/// <summary>A bus kind named in the UI's language.</summary>
public sealed record BusKindOption(BusKind Kind, string Name)
{
    public override string ToString() => Name;
}

/// <summary>A bus pin offered for a member: "X1.3 · CAN_H".</summary>
public sealed record BusPinOption(LocalPinRef Pin, string Name)
{
    public override string ToString() => Name;
}

/// <summary>A network in the list: its name and what it is.</summary>
public sealed record NetworkItemViewModel(NetworkId Id, string Name, string Summary, bool HasIssues);

/// <summary>A node of the drawn bus: the device's tag and whether the bus is terminated there.</summary>
public sealed record BusNode(string Tag, bool Terminated);

/// <summary>One member of the selected network: its device, its bus pins and whether it terminates the bus.</summary>
public sealed partial class NetworkMemberViewModel : ObservableObject
{
    private readonly NetworksViewModel _owner;
    private readonly bool _updating;

    [ObservableProperty]
    private BusPinOption? _high;

    [ObservableProperty]
    private BusPinOption? _low;

    [ObservableProperty]
    private bool _isTerminated;

    internal NetworkMemberViewModel(NetworksViewModel owner, BusMember member, string tag, IReadOnlyList<BusPinOption> pins, bool pair, bool terminated)
    {
        _owner = owner;
        Member = member;
        Tag = tag;
        Pins = pins;
        ShowsLow = pair;
        _updating = true;
        High = pins.FirstOrDefault(p => p.Pin == member.High);
        Low = member.Low is { } low ? pins.FirstOrDefault(p => p.Pin == low) : null;
        IsTerminated = terminated;
        _updating = false;
        RemoveCommand = new RelayCommand(() => _owner.RemoveMember(this));
    }

    public BusMember Member { get; }

    public string Tag { get; }

    public IReadOnlyList<BusPinOption> Pins { get; }

    /// <summary>A pair bus (CAN): the member has a low pin too.</summary>
    public bool ShowsLow { get; }

    public IRelayCommand RemoveCommand { get; }

    partial void OnHighChanged(BusPinOption? value) => Changed();

    partial void OnLowChanged(BusPinOption? value) => Changed();

    partial void OnIsTerminatedChanged(bool value)
    {
        if (!_updating)
        {
            _owner.SetTerminated(this, value);
        }
    }

    private void Changed()
    {
        if (!_updating && High is { } high)
        {
            _owner.SetPins(this, new BusMember(Member.Device, high.Pin, ShowsLow ? Low?.Pin : null));
        }
    }
}

/// <summary>
/// CR-31: the Networks table (SR-DEV-12) - the project's vehicle networks on the left (New, Delete); the selected one's
/// fields, members with their bus pins and terminations, a drawn bus and its checks on the right (<see cref="Networks"/>).
/// Every change is one <see cref="UpdateNetwork"/> (one undo step).
/// </summary>
public sealed partial class NetworksViewModel : ProjectTableViewModel
{
    private bool _updating;

    [ObservableProperty]
    private NetworkItemViewModel? _selected;

    [ObservableProperty]
    private string _name = string.Empty;

    [ObservableProperty]
    private BusKindOption? _kind;

    [ObservableProperty]
    private string _bitrate = string.Empty;

    [ObservableProperty]
    private string _dataBitrate = string.Empty;

    [ObservableProperty]
    private string _maxStub = string.Empty;

    [ObservableProperty]
    private string? _memberToAdd;

    [ObservableProperty]
    private bool _hasNetworks;

    [ObservableProperty]
    private bool _isCanFd;

    [ObservableProperty]
    private bool _isPair;

    [ObservableProperty]
    private IReadOnlyList<BusNode> _diagram = [];

    public NetworksViewModel(IUiHost host)
        : base(host)
    {
        var culture = CultureInfo.CurrentUICulture;
        KindOptions = [.. Enum.GetValues<BusKind>().Select(k => new BusKindOption(k, ReportText.BusName(k, culture)))];
        Start();
    }

    public IReadOnlyList<BusKindOption> KindOptions { get; }

    public ObservableCollection<NetworkItemViewModel> Items { get; } = [];

    public ObservableCollection<NetworkMemberViewModel> Members { get; } = [];

    /// <summary>The devices with a fitting bus pin that are not members yet.</summary>
    public ObservableCollection<string> Candidates { get; } = [];

    /// <summary>The checks of the selected network that failed, in words.</summary>
    public ObservableCollection<string> Issues { get; } = [];

    public bool HasIssues => Issues.Count > 0;

    public bool HasSelection => Selected is not null;

    /// <summary>The bit rates usually used on the selected bus.</summary>
    public IReadOnlyList<string> BitrateOptions => Kind?.Kind switch
    {
        BusKind.Lin => ["10", "19", "20"],
        BusKind.Ethernet => ["100000", "1000000"],
        _ => ["125", "250", "500", "1000"],
    };

    public static IReadOnlyList<string> DataBitrateOptions { get; } = ["1000", "2000", "4000", "5000", "8000"];

    [RelayCommand]
    private void NewNetwork()
    {
        if (Store?.Current is not { } document)
        {
            return;
        }

        var names = document.Networks.Values.Select(n => n.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var n = 1;
        while (names.Contains($"CAN{n}"))
        {
            n++;
        }

        var network = new BusNetwork { Id = NetworkId.New(), Name = $"CAN{n}", Kind = BusKind.Can };
        if (Execute(new AddNetwork(network)))
        {
            Selected = Items.FirstOrDefault(i => i.Id == network.Id);
        }
    }

    [RelayCommand]
    private void DeleteNetwork()
    {
        if (Selected is { } selected)
        {
            Execute(new DeleteNetwork(selected.Id));
        }
    }

    [RelayCommand]
    private void AddMember()
    {
        if (Store?.Current is not { } document || Current(document) is not { } network
            || document.Devices.Values.FirstOrDefault(d => d.Tag == MemberToAdd) is not { } device)
        {
            return;
        }

        if (Networks.DefaultMember(document, Store.Context.Parts, device, network.Kind) is not { } member)
        {
            LastError = SchematicStrings.Format(SchematicStrings.NetworkNoBusPins, device.Tag, ReportText.BusName(network.Kind, CultureInfo.CurrentUICulture));
            return;
        }

        MemberToAdd = null;
        Update(network with { Members = network.Members.Add(member) });
    }

    /// <summary>Export… = the shell's Export tables, this table ticked.</summary>
    public void Export() => Host.RunCommand($"EXPORTTABLES {ReportIds.Networks}");

    internal void RemoveMember(NetworkMemberViewModel member)
    {
        if (Store?.Current is { } document && Current(document) is { } network)
        {
            Update(network with
            {
                Members = ValueList.From(network.Members.Where(m => m != member.Member)),
                Terminations = ValueList.From(network.Terminations.Where(t => t.Device != member.Member.Device)),
            });
        }
    }

    internal void SetPins(NetworkMemberViewModel member, BusMember pins)
    {
        if (Store?.Current is { } document && Current(document) is { } network)
        {
            Update(network with { Members = ValueList.From(network.Members.Select(m => m == member.Member ? pins : m)) });
        }
    }

    internal void SetTerminated(NetworkMemberViewModel member, bool on)
    {
        if (Store?.Current is not { } document || Current(document) is not { } network)
        {
            return;
        }

        var others = network.Terminations.Where(t => t.Device != member.Member.Device);
        Update(network with
        {
            Terminations = ValueList.From(on ? others.Append(new BusTermination(member.Member.Device, Networks.CanTerminationOhm)) : others),
        });
    }

    partial void OnSelectedChanged(NetworkItemViewModel? value)
    {
        OnPropertyChanged(nameof(HasSelection));
        if (!_updating)
        {
            Refresh();
        }
    }

    partial void OnNameChanged(string value) => Edit(n => value.Trim().Length == 0 ? null : n with { Name = value.Trim() });

    partial void OnKindChanged(BusKindOption? value)
    {
        OnPropertyChanged(nameof(BitrateOptions));
        Edit(n => value is null ? null : n with
        {
            Kind = value.Kind,
            DataBitrateKbps = value.Kind == BusKind.CanFd ? n.DataBitrateKbps ?? 2000 : null,
            BitrateKbps = value.Kind == BusKind.Lin && n.BitrateKbps > 20 ? 19 : n.BitrateKbps,
        });
    }

    partial void OnBitrateChanged(string value) => Edit(n => Number(value) is { } kbps and > 0 ? n with { BitrateKbps = kbps } : Refused(value));

    partial void OnDataBitrateChanged(string value) =>
        Edit(n => value.Trim().Length == 0 ? n with { DataBitrateKbps = null } : Number(value) is { } kbps and > 0 ? n with { DataBitrateKbps = kbps } : Refused(value));

    partial void OnMaxStubChanged(string value) =>
        Edit(n => value.Trim().Length == 0 ? n with { MaxStubLengthMm = null }
            : double.TryParse(value.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var mm) && mm > 0 ? n with { MaxStubLengthMm = mm }
            : Refused(value));

    private BusNetwork? Refused(string value)
    {
        LastError = SchematicStrings.Format(SchematicStrings.NetworkInvalidNumber, value);
        Refresh();
        return null;
    }

    private static int? Number(string text) =>
        int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : null;

    // A field of the selected network changed by the user (not by a refresh).
    private void Edit(Func<BusNetwork, BusNetwork?> change)
    {
        if (!_updating && Store?.Current is { } document && Current(document) is { } network && change(network) is { } next && next != network)
        {
            Update(next);
        }
    }

    private void Update(BusNetwork network)
    {
        if (!Execute(new UpdateNetwork(network)))
        {
            Refresh();
        }
    }

    private BusNetwork? Current(ProjectDocument document) =>
        Selected is { } item && document.Networks.TryGetValue(item.Id, out var network) ? network : null;

    protected override void Refresh(ProjectDocument? document)
    {
        _updating = true;
        try
        {
            Build(document);
        }
        finally
        {
            _updating = false;
        }

        OnPropertyChanged(nameof(HasIssues));
    }

    private void Build(ProjectDocument? document)
    {
        var keep = Selected?.Id;
        Items.Clear();
        Members.Clear();
        Candidates.Clear();
        Issues.Clear();
        if (document is null || Store is null)
        {
            HasNetworks = false;
            Selected = null;
            Diagram = [];
            return;
        }

        var culture = CultureInfo.CurrentUICulture;
        foreach (var network in document.Networks.Values.OrderBy(n => n.Name, NaturalOrder.Instance))
        {
            Items.Add(new NetworkItemViewModel(network.Id, network.Name,
                SchematicStrings.Format(SchematicStrings.NetworkSummary, ReportText.BusName(network.Kind, culture), network.BitrateKbps, network.Members.Count),
                Networks.Check(document, network).Count > 0));
        }

        HasNetworks = Items.Count > 0;
        Selected = Items.FirstOrDefault(i => i.Id == keep) ?? Items.FirstOrDefault();
        if (Current(document) is not { } selected)
        {
            Diagram = [];
            return;
        }

        var parts = Store.Context.Parts;
        Name = selected.Name;
        Kind = KindOptions.First(o => o.Kind == selected.Kind);
        Bitrate = selected.BitrateKbps.ToString(CultureInfo.InvariantCulture);
        DataBitrate = selected.DataBitrateKbps?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
        MaxStub = selected.MaxStubLengthMm?.ToString("0.#", CultureInfo.InvariantCulture) ?? string.Empty;
        IsCanFd = selected.Kind == BusKind.CanFd;
        IsPair = selected.Kind is BusKind.Can or BusKind.CanFd;
        OnPropertyChanged(nameof(BitrateOptions));
        var terminated = selected.Terminations.Where(t => t.Device is not null).Select(t => t.Device!.Value).ToHashSet();
        foreach (var member in selected.Members)
        {
            if (!document.Devices.TryGetValue(member.Device, out var device))
            {
                continue;
            }

            var pins = Networks.BusPins(document, parts, device).Where(p => Networks.Fits(p.Kind, selected.Kind))
                .Select(p => new BusPinOption(p.Pin, $"{p.Pin.Port}.{p.Pin.Pin} · {p.Name}")).ToList();
            Members.Add(new NetworkMemberViewModel(this, member, device.Tag, pins, IsPair, terminated.Contains(member.Device)));
        }

        var members = selected.Members.Select(m => m.Device).ToHashSet();
        foreach (var device in Networks.Candidates(document, parts, selected.Kind).Where(d => !members.Contains(d.Id)))
        {
            Candidates.Add(device.Tag);
        }

        foreach (var issue in Networks.Check(document, selected))
        {
            Issues.Add(issue.Kind switch
            {
                NetworkIssueKind.TerminationCount => SchematicStrings.Format(SchematicStrings.NetworkIssueTermination, issue.Count),
                NetworkIssueKind.NoMembers => SchematicStrings.NetworkIssueNoMembers,
                NetworkIssueKind.TooManyNodes => SchematicStrings.Format(SchematicStrings.NetworkIssueLin, issue.Count),
                _ => SchematicStrings.Format(SchematicStrings.NetworkIssuePin, issue.Device, issue.Pin),
            });
        }

        Diagram = [.. Members.Select(m => new BusNode(m.Tag, m.IsTerminated))];
    }
}
