// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;
using static Dcad.Plugins.DrcBasic.Tests.Fixture;

namespace Dcad.Plugins.DrcBasic.Tests;

/// <summary>M3-T6: CONN001-003 (docs/06-harness-engine.md section 8).</summary>
public sealed class ConnRulesTests
{
    [Fact]
    public void Conn001_UnwiredPin_IsReported()
    {
        var doc = Empty() with { Devices = ValueDictionary.FromValues([NewDevice(1, "E1", TestParts.Lamp.Id)], d => d.Id) };

        var issues = Check(doc, "CONN001");

        Assert.Contains(issues, i => i.RuleId == "CONN001");
    }

    [Fact]
    public void Conn001_WiredPins_AreNotReported()
    {
        var doc = Empty() with
        {
            Devices = ValueDictionary.FromValues([NewDevice(1, "E1", TestParts.Lamp.Id), NewDevice(2, "E2", TestParts.Lamp.Id)], d => d.Id),
            Wires = ValueDictionary.FromValues(
                [
                    NewWire(1, "1", Pin(1, "X1", "1"), Pin(2, "X1", "1")),
                    NewWire(2, "2", Pin(1, "X1", "2"), Pin(2, "X1", "2")),
                ],
                w => w.Id),
        };

        var issues = Check(doc, "CONN001");

        Assert.Empty(issues);
    }

    [Fact]
    public void Conn002_TwoWiresOnOrdinaryPin_IsReported()
    {
        var doc = Empty() with
        {
            Devices = ValueDictionary.FromValues(
                [NewDevice(1, "E1", TestParts.Lamp.Id), NewDevice(2, "E2", TestParts.Lamp.Id), NewDevice(3, "E3", TestParts.Lamp.Id)],
                d => d.Id),
            Wires = ValueDictionary.FromValues(
                [
                    NewWire(1, "1", Pin(1, "X1", "1"), Pin(2, "X1", "1")),
                    NewWire(2, "2", Pin(1, "X1", "1"), Pin(3, "X1", "1")),
                ],
                w => w.Id),
        };

        var issues = Check(doc, "CONN002");

        Assert.Contains(issues, i => i.RuleId == "CONN002");
    }

    [Fact]
    public void Conn002_TwoWiresOnSplicePin_IsNotReported()
    {
        var doc = Empty() with
        {
            Devices = ValueDictionary.FromValues(
                [
                    NewDevice(1, "SP1", BuiltInParts.Splice, 2),
                    NewDevice(2, "E2", TestParts.Lamp.Id),
                    NewDevice(3, "E3", TestParts.Lamp.Id),
                ],
                d => d.Id),
            Wires = ValueDictionary.FromValues(
                [
                    NewWire(1, "1", Pin(1, "P", "1"), Pin(2, "X1", "1")),
                    NewWire(2, "2", Pin(1, "P", "1"), Pin(3, "X1", "1")),
                ],
                w => w.Id),
        };

        var issues = Check(doc, "CONN002");

        Assert.Empty(issues);
    }

    [Fact]
    public void Conn003_WireToMissingPin_IsReported()
    {
        var doc = Empty() with
        {
            Devices = ValueDictionary.FromValues([NewDevice(1, "E1", TestParts.Lamp.Id), NewDevice(2, "E2", TestParts.Lamp.Id)], d => d.Id),
            Wires = ValueDictionary.FromValues([NewWire(1, "1", Pin(1, "X1", "1"), Pin(2, "X1", "9"))], w => w.Id),
        };

        var issues = Check(doc, "CONN003");

        Assert.Contains(issues, i => i.RuleId == "CONN003");
    }

    [Fact]
    public void Conn003_WireToExistingPins_IsNotReported()
    {
        var doc = Empty() with
        {
            Devices = ValueDictionary.FromValues([NewDevice(1, "E1", TestParts.Lamp.Id), NewDevice(2, "E2", TestParts.Lamp.Id)], d => d.Id),
            Wires = ValueDictionary.FromValues([NewWire(1, "1", Pin(1, "X1", "1"), Pin(2, "X1", "1"))], w => w.Id),
        };

        var issues = Check(doc, "CONN003");

        Assert.Empty(issues);
    }
}
