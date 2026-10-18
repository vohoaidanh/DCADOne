// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;
using static Dcad.Plugins.DrcBasic.Tests.Fixture;

namespace Dcad.Plugins.DrcBasic.Tests;

/// <summary>M3-T6: ELEC001-005 (docs/06-harness-engine.md section 8).</summary>
public sealed class ElecRulesTests
{
    [Fact]
    public void Elec001_CsaBelowRecommended_IsReported()
    {
        var doc = Empty() with
        {
            Devices = ValueDictionary.FromValues([NewDevice(1, "E1", TestParts.Lamp.Id), NewDevice(2, "E2", TestParts.Lamp.Id)], d => d.Id),
            Wires = ValueDictionary.FromValues([NewWire(1, "1", Pin(1, "X1", "1"), Pin(2, "X1", "2")) with { CsaMm2 = 0.5 }], w => w.Id),
        };

        var issues = Check(doc, "ELEC001");

        Assert.Contains(issues, i => i.RuleId == "ELEC001");
    }

    [Fact]
    public void Elec001_CsaAtOrAboveRecommended_IsNotReported()
    {
        var doc = Empty() with
        {
            Devices = ValueDictionary.FromValues([NewDevice(1, "E1", TestParts.Lamp.Id), NewDevice(2, "E2", TestParts.Lamp.Id)], d => d.Id),
            Wires = ValueDictionary.FromValues([NewWire(1, "1", Pin(1, "X1", "1"), Pin(2, "X1", "2")) with { CsaMm2 = 1.5 }], w => w.Id),
        };

        var issues = Check(doc, "ELEC001");

        Assert.Empty(issues);
    }

    [Fact]
    public void Elec002_ConflictingSignalNamesInOneNet_IsReported()
    {
        var doc = Empty() with
        {
            Devices = ValueDictionary.FromValues(
                [NewDevice(1, "SP1", BuiltInParts.Splice, 2), NewDevice(2, "E2", TestParts.Lamp.Id), NewDevice(3, "E3", TestParts.Lamp.Id)],
                d => d.Id),
            Wires = ValueDictionary.FromValues(
                [
                    NewWire(1, "1", Pin(2, "X1", "1"), Pin(1, "P", "1")) with { SignalName = "HEADLAMP" },
                    NewWire(2, "2", Pin(3, "X1", "1"), Pin(1, "P", "2")) with { SignalName = "OTHER" },
                ],
                w => w.Id),
        };

        var issues = Check(doc, "ELEC002");

        Assert.Contains(issues, i => i.RuleId == "ELEC002");
    }

    [Fact]
    public void Elec002_SameSignalNameInOneNet_IsNotReported()
    {
        var doc = Empty() with
        {
            Devices = ValueDictionary.FromValues(
                [NewDevice(1, "SP1", BuiltInParts.Splice, 2), NewDevice(2, "E2", TestParts.Lamp.Id), NewDevice(3, "E3", TestParts.Lamp.Id)],
                d => d.Id),
            Wires = ValueDictionary.FromValues(
                [
                    NewWire(1, "1", Pin(2, "X1", "1"), Pin(1, "P", "1")) with { SignalName = "HEADLAMP" },
                    NewWire(2, "2", Pin(3, "X1", "1"), Pin(1, "P", "2")) with { SignalName = "HEADLAMP" },
                ],
                w => w.Id),
        };

        var issues = Check(doc, "ELEC002");

        Assert.Empty(issues);
    }

    [Fact]
    public void Elec003_LoadCurrentExceedsChannelRating_IsReported()
    {
        var device = NewDevice(1, "A1", TestParts.Ecu.Id) with
        {
            IoAssignments = ValueDictionary.FromValues(
                [new IoAssignment { Pin = new("X1", "1"), ConfiguredKind = IoKind.HighSideOut, LoadCurrentA = 15 }],
                a => a.Pin),
        };
        var doc = Empty() with { Devices = ValueDictionary.FromValues([device], d => d.Id) };

        var issues = Check(doc, "ELEC003");

        Assert.Contains(issues, i => i.RuleId == "ELEC003");
    }

    [Fact]
    public void Elec003_LoadCurrentWithinChannelRating_IsNotReported()
    {
        var device = NewDevice(1, "A1", TestParts.Ecu.Id) with
        {
            IoAssignments = ValueDictionary.FromValues(
                [new IoAssignment { Pin = new("X1", "1"), ConfiguredKind = IoKind.HighSideOut, LoadCurrentA = 5 }],
                a => a.Pin),
        };
        var doc = Empty() with { Devices = ValueDictionary.FromValues([device], d => d.Id) };

        var issues = Check(doc, "ELEC003");

        Assert.Empty(issues);
    }

    [Fact]
    public void Elec004_LowSideOutputWithGroundedFarEnd_IsReported()
    {
        var ecu = NewDevice(1, "A1", TestParts.Ecu.Id) with
        {
            IoAssignments = ValueDictionary.FromValues(
                [new IoAssignment { Pin = new("X1", "2"), ConfiguredKind = IoKind.LowSideOut, LoadDeviceId = D(2) }],
                a => a.Pin),
        };
        var load = NewDevice(2, "E1", TestParts.Lamp.Id);
        var other = NewDevice(3, "E2", TestParts.Lamp.Id);
        var doc = Empty() with
        {
            Devices = ValueDictionary.FromValues([ecu, load, other], d => d.Id),
            Wires = ValueDictionary.FromValues(
                [
                    NewWire(1, "1", Pin(1, "X1", "2"), Pin(2, "X1", "1")),
                    NewWire(2, "2", Pin(2, "X1", "2"), Pin(3, "X1", "1")),
                ],
                w => w.Id),
        };

        var issues = Check(doc, "ELEC004");

        Assert.Contains(issues, i => i.RuleId == "ELEC004");
    }

    [Fact]
    public void Elec004_LowSideOutputWithPoweredFarEnd_IsNotReported()
    {
        var ecu = NewDevice(1, "A1", TestParts.Ecu.Id) with
        {
            IoAssignments = ValueDictionary.FromValues(
                [new IoAssignment { Pin = new("X1", "2"), ConfiguredKind = IoKind.LowSideOut, LoadDeviceId = D(2) }],
                a => a.Pin),
        };
        var load = NewDevice(2, "E1", BuiltInParts.Generic2Pin);
        var doc = Empty() with
        {
            Devices = ValueDictionary.FromValues([ecu, load], d => d.Id),
            Wires = ValueDictionary.FromValues(
                [
                    NewWire(1, "1", Pin(1, "X1", "2"), Pin(2, "P", "1")),
                    NewWire(2, "2", Pin(2, "P", "2"), Pin(1, "X1", "5")),
                ],
                w => w.Id),
        };

        var issues = Check(doc, "ELEC004");

        Assert.Empty(issues);
    }

    [Fact]
    public void Elec005_ThinWireBehindFuse_IsReported()
    {
        var doc = Empty() with
        {
            Devices = ValueDictionary.FromValues(
                [NewDevice(1, "F1", TestParts.Fuse.Id), NewDevice(2, "E1", TestParts.Lamp.Id), NewDevice(3, "E2", TestParts.Lamp.Id)],
                d => d.Id),
            Wires = ValueDictionary.FromValues(
                [
                    NewWire(1, "1", Pin(1, "P", "1"), Pin(2, "X1", "1")),
                    NewWire(2, "2", Pin(1, "P", "2"), Pin(3, "X1", "1")) with { CsaMm2 = 0.35 },
                ],
                w => w.Id),
        };

        var issues = Check(doc, "ELEC005");

        Assert.Contains(issues, i => i.RuleId == "ELEC005" && i.Subjects.Contains($"wire:{W(2)}"));
    }

    [Fact]
    public void Elec005_ThickWireBehindFuse_IsNotReported()
    {
        var doc = Empty() with
        {
            Devices = ValueDictionary.FromValues(
                [NewDevice(1, "F1", TestParts.Fuse.Id), NewDevice(2, "E1", TestParts.Lamp.Id), NewDevice(3, "E2", TestParts.Lamp.Id)],
                d => d.Id),
            Wires = ValueDictionary.FromValues(
                [
                    NewWire(1, "1", Pin(1, "P", "1"), Pin(2, "X1", "1")),
                    NewWire(2, "2", Pin(1, "P", "2"), Pin(3, "X1", "1")) with { CsaMm2 = 2.5 },
                ],
                w => w.Id),
        };

        var issues = Check(doc, "ELEC005");

        Assert.Empty(issues);
    }

    [Fact]
    public void Elec005_UpstreamWireFromBattery_IsNotReportedAsProtectedDownstreamWire()
    {
        var doc = Empty() with
        {
            Devices = ValueDictionary.FromValues(
                [NewDevice(1, "BAT1", TestParts.Battery.Id), NewDevice(2, "F1", TestParts.Fuse.Id), NewDevice(3, "E1", TestParts.Lamp.Id)],
                d => d.Id),
            Wires = ValueDictionary.FromValues(
                [
                    // Upstream supply wire from Battery to Fuse terminal 1 (0.35 mm2, thin wire from small battery)
                    NewWire(1, "1", Pin(1, "POS", "1"), Pin(2, "P", "1")) with { CsaMm2 = 0.35 },
                    // Downstream wire from Fuse terminal 2 to Lamp (2.5 mm2, thick enough for 10A fuse)
                    NewWire(2, "2", Pin(2, "P", "2"), Pin(3, "X1", "1")) with { CsaMm2 = 2.5 },
                ],
                w => w.Id),
        };

        var issues = Check(doc, "ELEC005");

        // The fuse protects downstream wire 2 (which is thick enough); upstream wire 1 is the supply side and not protected by F1.
        Assert.Empty(issues);
    }
}
