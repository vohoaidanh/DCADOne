// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Collections.Immutable;
using System.Globalization;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Wires;
using Dcad.Core.Model;
using Dcad.Engine;
using Dcad.Engine.Connectivity;
using Dcad.Sdk.Ui;

namespace Dcad.Modules.Schematic.Pages;

/// <summary>What the Wiring tab does to the selected wires and their nets (SR-WIRE-10…14, WR-20). Each edit is one undo step.</summary>
internal static class WireNetEdits
{
    /// <summary>SR-WIRE-10: every wire of the selected wires' nets, in every view and on every page.</summary>
    public static void HighlightNet(IUiHost host)
    {
        if (Selected(host, "HIGHLIGHTNET") is not { } selected)
        {
            return;
        }

        var nets = Nets(host);
        var wires = selected.Select(w => nets.TryGetByWire(w.Id)).OfType<Net>().SelectMany(n => n.WireIds).ToImmutableHashSet();
        if (wires.IsEmpty)
        {
            return; // no net found: the selection stays as it was
        }

        host.Selection.SelectEntities(new SelectionTarget { Wires = wires });
        host.RevealSelection();
        var pins = selected.Select(w => nets.TryGetByWire(w.Id)).OfType<Net>().SelectMany(n => n.Members).ToHashSet();
        foreach (var page in SchematicPages.For(host).OpenEditors)
        {
            page.RingPins(pins); // DP-G3: and the pins of the net
        }
    }

    /// <summary>WR-20: the CSA and colour of the selected wire on every other wire of its net.</summary>
    public static void ApplyToNet(IUiHost host)
    {
        if (OneSelected(host, "APPLYTONET") is not { } wire || nets(host, wire) is not { } net)
        {
            return;
        }

        var document = host.Store!.Current;
        var changes = net.WireIds.Where(id => id != wire.Id && document.Wires.ContainsKey(id)).Select(id => document.Wires[id])
            .Where(w => w.CsaMm2 != wire.CsaMm2 || w.Color != wire.Color)
            .Select(IDocumentCommand (w) => new UpdateWire(w with { CsaMm2 = wire.CsaMm2, Color = wire.Color }))
            .ToList();
        if (changes.Count == 0)
        {
            host.Report(SchematicStrings.NetAlreadyUniform, MessageSeverity.Info);
            return;
        }

        Run(host, "APPLYTONET", new Transaction(SchematicStrings.UndoApplyToNet, changes));

        static Net? nets(IUiHost h, Wire w) => Nets(h).TryGetByWire(w.Id);
    }

    /// <summary>SR-WIRE-12: the pins of the selected wire's net, on the Output line.</summary>
    public static void ShowConnections(IUiHost host)
    {
        if (OneSelected(host, "NETPINS") is not { } wire || Nets(host).TryGetByWire(wire.Id) is not { } net)
        {
            return;
        }

        var document = host.Store!.Current;
        var pins = net.Members.Select(p => document.Devices.TryGetValue(p.Device, out var device) ? $"{device.Tag}.{p.Port}.{p.Pin}" : $"{p.Port}.{p.Pin}");
        host.Report($"{net.SignalName}: {string.Join(", ", pins)}", MessageSeverity.Info);
    }

    /// <summary>SR-WIRE-11: the signal name of the selected wires; an empty answer clears it.</summary>
    public static void SetSignalName(IUiHost host, string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        if (Selected(host, "SIGNALNAME") is not { } selected)
        {
            return;
        }

        // CR-32: the name is drawn as labels on the wires' pages (SignalNames), and an empty answer takes it away.
        var store = host.Store!;
        Run(host, "SIGNALNAME", new Transaction(SchematicStrings.UndoSignalName, SignalNames.Set(store.Current, store.Context.Parts, selected.Select(w => w.Id), name)));
    }

    /// <summary>SR-WIRE-14: the selected wires become one twisted group, under the next free name.</summary>
    public static void TwistTogether(IUiHost host)
    {
        if (Selected(host, "TWIST") is not { } selected)
        {
            return;
        }

        if (selected.Count < 2)
        {
            host.Report(SchematicStrings.TwistNeedsTwo, MessageSeverity.Warning);
            return;
        }

        if (selected[0].TwistGroup is not null && selected.All(w => w.TwistGroup == selected[0].TwistGroup))
        {
            host.Report(SchematicStrings.TwistAlready, MessageSeverity.Info);
            return;
        }

        var group = NextGroup(host.Store!.Current.Wires.Values.Select(w => w.TwistGroup).OfType<string>().ToHashSet(StringComparer.Ordinal), "T");
        Run(host, "TWIST", new Transaction(SchematicStrings.UndoTwist, [.. selected.Select(IDocumentCommand (w) => new UpdateWire(w with { TwistGroup = group }))]));
    }

    /// <summary>SR-WIRE-15 (WR-21): the prompt of SHIELD - the group the selected wires join, the next free one by default;
    /// null when no wire is selected (said).</summary>
    public static string? ShieldPrompt(IUiHost host) =>
        Selected(host, "SHIELD") is null ? null : SchematicStrings.Format(SchematicStrings.ShieldPrompt, NextShieldGroup(host.Store!.Current));

    /// <summary>SHIELD: the selected wires join the shield group typed (Enter = the next free one, "-" = leave their group); one step.</summary>
    public static void SetShieldGroup(IUiHost host, string answer)
    {
        ArgumentNullException.ThrowIfNull(answer);
        if (Selected(host, "SHIELD") is not { } selected)
        {
            return;
        }

        var text = answer.Trim();
        string? group = text switch
        {
            "" => NextShieldGroup(host.Store!.Current),
            "-" => null,
            _ => text,
        };
        if (!Run(host, "SHIELD", new Transaction(group is null ? SchematicStrings.UndoUnshield : SchematicStrings.UndoShield, [.. selected.Select(IDocumentCommand (w) => new UpdateWire(w with { ShieldGroup = group }))])))
        {
            return;
        }

        host.Report(group is null
            ? SchematicStrings.Format(SchematicStrings.ShieldRemoved, selected.Count)
            : SchematicStrings.Format(SchematicStrings.ShieldDone, selected.Count, group));
    }

    private static string NextShieldGroup(ProjectDocument document) =>
        NextGroup(document.Wires.Values.Select(w => w.ShieldGroup).OfType<string>().ToHashSet(StringComparer.Ordinal), "SH");

    /// <summary>The first of <paramref name="prefix"/>1, 2, 3… that is not among <paramref name="taken"/>: the name of a new twisted or shield group.</summary>
    public static string NextGroup(IReadOnlySet<string> taken, string prefix)
    {
        ArgumentNullException.ThrowIfNull(taken);
        var number = 1;
        while (taken.Contains(string.Create(CultureInfo.InvariantCulture, $"{prefix}{number}")))
        {
            number++;
        }

        return string.Create(CultureInfo.InvariantCulture, $"{prefix}{number}");
    }

    /// <summary>SR-WT-03: the number of the one selected wire.</summary>
    public static void SetNumber(IUiHost host, string number)
    {
        ArgumentNullException.ThrowIfNull(number);
        if (OneSelected(host, "WIRENO") is not { } wire)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(number))
        {
            host.Report(SchematicStrings.WireNeedsNumber, MessageSeverity.Warning);
            return;
        }

        Run(host, "WIRENO", new UpdateWire(wire with { Number = number.Trim() }));
    }

    private static NetSet Nets(IUiHost host) => DerivedModel.For(host.Store!.Current, host.Store.Context.Parts).Nets;

    /// <summary>The selected wires, or null after saying why the command cannot run.</summary>
    public static List<Wire>? Selected(IUiHost host, string command)
    {
        if (host.Store?.Current is not { } document)
        {
            return null;
        }

        var wires = host.Selection.Wires.Where(document.Wires.ContainsKey).Select(id => document.Wires[id]).ToList();
        if (wires.Count == 0)
        {
            host.Report(SchematicStrings.Said(command, SchematicStrings.SelectWiresFirst), MessageSeverity.Warning);
            return null;
        }

        return wires;
    }

    /// <summary>The one selected wire, or null after saying why the command cannot run.</summary>
    public static Wire? OneSelected(IUiHost host, string command)
    {
        if (Selected(host, command) is not { } wires)
        {
            return null;
        }

        if (wires.Count != 1)
        {
            host.Report(SchematicStrings.Said(command, SchematicStrings.SelectOneWire), MessageSeverity.Warning);
            return null;
        }

        return wires[0];
    }

    private static bool Run(IUiHost host, string command, IDocumentCommand edit)
    {
        var result = host.Store!.Execute(edit);
        if (!result.Succeeded)
        {
            host.Report(SchematicStrings.Said(command, string.Join("; ", result.Errors.Select(e => e.Message))), MessageSeverity.Error);
        }

        return result.Succeeded;
    }
}
