// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;
using static Dcad.Plugins.DrcBasic.Tests.Fixture;

namespace Dcad.Plugins.DrcBasic.Tests;

/// <summary>M3-T6: BUS001-003 (docs/06-harness-engine.md section 8; docs/04-domain-model.md section 9.4).</summary>
public sealed class BusRulesTests
{
    private static readonly Part SingleCanPinEcu = new()
    {
        Id = PartId.Parse("test/single-can"),
        Manufacturer = "Test",
        Mpn = "single-can",
        Group = ProductGroupId.Controller,
        ConnectionPoints = [new PortDef { Id = "X1", Pins = [new PinDef { Id = "1" }] }],
        Functions = [TestParts.Channel("can", TestParts.CanHigh, "CAN", ["H"], ["1"])],
    };

    // The device has its part's functions, as AddDevice gives it.
    private static Device CanDevice() =>
        NewDevice(1, "A1", SingleCanPinEcu.Id) with { Functions = DeviceParts.FunctionsOf(Empty(), new InMemoryPartCatalog([SingleCanPinEcu], functionTypes: [TestParts.CanHigh]), SingleCanPinEcu) };

    [Fact]
    public void Bus001_CanNetworkWithoutTwoTerminations_IsReported()
    {
        var network = new BusNetwork { Id = Nw(1), Name = "CAN1", Kind = BusKind.Can };
        var doc = Empty() with { Networks = ValueDictionary.FromValues([network], n => n.Id) };

        var issues = Check(doc, "BUS001");

        Assert.Contains(issues, i => i.RuleId == "BUS001");
    }

    [Fact]
    public void Bus001_CanNetworkWithTwoTerminations_IsNotReported()
    {
        var network = new BusNetwork
        {
            Id = Nw(1),
            Name = "CAN1",
            Kind = BusKind.Can,
            Terminations = [new BusTermination(null, 120), new BusTermination(null, 120)],
        };
        var doc = Empty() with { Networks = ValueDictionary.FromValues([network], n => n.Id) };

        var issues = Check(doc, "BUS001");

        Assert.Empty(issues);
    }

    [Fact]
    public void Bus002_UntwistedCanPair_IsReported()
    {
        var ecu = NewDevice(1, "A1", TestParts.Ecu.Id);
        var partnerA = NewDevice(2, "E1", TestParts.Lamp.Id);
        var partnerB = NewDevice(3, "E2", TestParts.Lamp.Id);
        var network = new BusNetwork
        {
            Id = Nw(1),
            Name = "CAN1",
            Kind = BusKind.Can,
            Members = [new BusMember(D(1), new("X1", "3"), new("X1", "4"))],
        };
        var doc = Empty() with
        {
            Devices = ValueDictionary.FromValues([ecu, partnerA, partnerB], d => d.Id),
            Networks = ValueDictionary.FromValues([network], n => n.Id),
            Wires = ValueDictionary.FromValues(
                [
                    NewWire(1, "1", Pin(1, "X1", "3"), Pin(2, "X1", "1")),
                    NewWire(2, "2", Pin(1, "X1", "4"), Pin(3, "X1", "1")),
                ],
                w => w.Id),
        };

        var issues = Check(doc, "BUS002");

        Assert.Contains(issues, i => i.RuleId == "BUS002");
    }

    [Fact]
    public void Bus002_TwistedCanPair_IsNotReported()
    {
        var ecu = NewDevice(1, "A1", TestParts.Ecu.Id);
        var partnerA = NewDevice(2, "E1", TestParts.Lamp.Id);
        var partnerB = NewDevice(3, "E2", TestParts.Lamp.Id);
        var network = new BusNetwork
        {
            Id = Nw(1),
            Name = "CAN1",
            Kind = BusKind.Can,
            Members = [new BusMember(D(1), new("X1", "3"), new("X1", "4"))],
        };
        var doc = Empty() with
        {
            Devices = ValueDictionary.FromValues([ecu, partnerA, partnerB], d => d.Id),
            Networks = ValueDictionary.FromValues([network], n => n.Id),
            Wires = ValueDictionary.FromValues(
                [
                    NewWire(1, "1", Pin(1, "X1", "3"), Pin(2, "X1", "1")) with { TwistGroup = "T1" },
                    NewWire(2, "2", Pin(1, "X1", "4"), Pin(3, "X1", "1")) with { TwistGroup = "T1" },
                ],
                w => w.Id),
        };

        var issues = Check(doc, "BUS002");

        Assert.Empty(issues);
    }

    [Fact]
    public void Bus003_CanPinNotInAnyNetwork_IsReported()
    {
        var doc = Empty() with { Devices = ValueDictionary.FromValues([CanDevice()], d => d.Id) };
        var catalog = new InMemoryPartCatalog([SingleCanPinEcu], functionTypes: [TestParts.CanHigh]);

        var rule = BasicDrcRules.All.First(r => r.Id == "BUS003");
        var derived = Dcad.Engine.DerivedModel.For(doc, catalog);
        var issues = rule.Check(new Dcad.Sdk.Drc.DrcContext(doc, derived, catalog)).ToList();

        Assert.Contains(issues, i => i.RuleId == "BUS003");
    }

    [Fact]
    public void Bus003_CanPinListedAsNetworkMember_IsNotReported()
    {
        var network = new BusNetwork { Id = Nw(1), Name = "CAN1", Kind = BusKind.Can, Members = [new BusMember(D(1), new("X1", "1"), null)] };
        var doc = Empty() with
        {
            Devices = ValueDictionary.FromValues([CanDevice()], d => d.Id),
            Networks = ValueDictionary.FromValues([network], n => n.Id),
        };
        var catalog = new InMemoryPartCatalog([SingleCanPinEcu], functionTypes: [TestParts.CanHigh]);

        var rule = BasicDrcRules.All.First(r => r.Id == "BUS003");
        var derived = Dcad.Engine.DerivedModel.For(doc, catalog);
        var issues = rule.Check(new Dcad.Sdk.Drc.DrcContext(doc, derived, catalog)).ToList();

        Assert.Empty(issues);
    }
}
