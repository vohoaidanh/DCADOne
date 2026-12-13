// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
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
                [NewSplice(1, "SP1", 2), NewDevice(2, "E2", TestParts.Lamp.Id), NewDevice(3, "E3", TestParts.Lamp.Id)],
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
                [NewSplice(1, "SP1", 2), NewDevice(2, "E2", TestParts.Lamp.Id), NewDevice(3, "E3", TestParts.Lamp.Id)],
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

    // ADR 0023 §8: the ECU with its part's functions (as AddDevice gives them), one channel changed.
    private static Device EcuWith(string function, Func<DeviceFunction, DeviceFunction> change)
    {
        var device = NewDevice(1, "A1", TestParts.Ecu.Id) with { Functions = DeviceParts.FunctionsOf(Empty(), TestParts.Catalog, TestParts.Ecu) };
        return device with { Functions = device.Functions.SetItem(function, change(device.Functions[function])) };
    }

    private static ValueDictionary<string, string> LoadCurrent(string amps) => ValueDictionary.Create([new KeyValuePair<string, string>(DeviceIo.LoadCurrent, amps)]);

    [Fact]
    public void Elec003_LoadCurrentExceedsChannelRating_IsReported()
    {
        var device = EcuWith("out1", f => f with { Values = LoadCurrent("15") });
        var doc = Empty() with { Devices = ValueDictionary.FromValues([device], d => d.Id) };

        var issues = Check(doc, "ELEC003");

        Assert.Contains(issues, i => i.RuleId == "ELEC003");
    }

    [Fact]
    public void Elec003_LoadCurrentWithinChannelRating_IsNotReported()
    {
        var device = EcuWith("out1", f => f with { Values = LoadCurrent("5") });
        var doc = Empty() with { Devices = ValueDictionary.FromValues([device], d => d.Id) };

        var issues = Check(doc, "ELEC003");

        Assert.Empty(issues);
    }

    [Fact]
    public void Elec004_LowSideOutputWithGroundedFarEnd_IsReported()
    {
        var ecu = EcuWith("out2", f => f with { Load = D(2) });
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
        var ecu = EcuWith("out2", f => f with { Load = D(2) });
        var load = NewDevice(2, "E1", TestParts.Fuse.Id);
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

    [Theory]
    [InlineData(0.5, true)]   // ~11 A behind a 20 A fuse
    [InlineData(2.5, false)]  // ~30 A
    public void Elec005_AFuseWithNoPart_IsRatedByItsFunctionsValue(double csa, bool reported)
    {
        // P7 (ADR 0023 §3, §8): a fuse drawn first has no part; its rating is the fuse block's value on the device's function.
        var doc = Empty() with
        {
            Devices = ValueDictionary.FromValues(
                [TestParts.PartlessFuse(D(1), "F1", "20"), NewDevice(2, "E1", TestParts.Lamp.Id), NewDevice(3, "E2", TestParts.Lamp.Id)],
                d => d.Id),
            Wires = ValueDictionary.FromValues(
                [
                    NewWire(1, "1", Pin(1, "P", "1"), Pin(2, "X1", "1")),
                    NewWire(2, "2", Pin(1, "P", "2"), Pin(3, "X1", "1")) with { CsaMm2 = csa },
                ],
                w => w.Id),
        };

        var issues = Check(doc, "ELEC005");

        Assert.Equal(reported, issues.Any(i => i.Subjects.Contains($"wire:{W(2)}") && i.Message.Contains("20 A", StringComparison.Ordinal)));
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

    private static readonly FunctionDefinition PwmBlock = new() { Id = Dcad.Core.FunctionTypeId.Parse("dcad/io-pwm"), Points = ["Q"], Io = IoKind.PwmOut };

    // ADR 0023 §8: the symbol's I/O kind is its block's.
    private static readonly LibrarySymbol OutputPoint = new()
    {
        Id = Dcad.Core.SymbolRef.Parse("test/io-out"),
        Function = TestParts.HighSide.Id,
        Pins = [new LibrarySymbolPin("Q", Dcad.Core.Point2.Origin, Dcad.Core.Direction.Right)],
    };

    // The ECU's channel "out" (on X1:1) is a function of the given block, drawn by the high-side output point; set to
    // <paramref name="configured"/> when given (one of <paramref name="alternatives"/>).
    private static ProjectDocument OutputDrawnOn(FunctionDefinition template, FunctionDefinition? configured = null, params FunctionDefinition[] alternatives)
    {
        var channel = TestParts.Channel("out", template, "OUT1", ["Q"], ["1"]) with { Symbol = OutputPoint.Id, Alternatives = [.. alternatives.Select(a => a.Id)] };
        var ecu = TestParts.Ecu with { Functions = [channel] };
        var device = NewDevice(1, "A1", ecu.Id) with { Functions = DeviceParts.FunctionsOf(Empty(), TestParts.Catalog, ecu) };
        if (configured is not null)
        {
            device = device with { Functions = device.Functions.SetItem("out", device.Functions["out"] with { Type = configured.Id }) };
        }

        var symbol = new SymbolInstance
        {
            Id = Sym(1),
            DeviceId = D(1),
            Function = "out",
        };
        return Empty() with
        {
            Devices = ValueDictionary.FromValues([device], d => d.Id),
            Sheets = ValueDictionary.FromValues([NewSheet(1, 1) with { Symbols = ValueDictionary.FromValues([symbol], s => s.Id) }], s => s.Id),
            LocalSymbols = ValueDictionary.FromValues([OutputPoint], s => s.Id),
            LocalFunctionTypes = ValueDictionary.FromValues([PwmBlock], t => t.Id),
            LocalParts = ValueDictionary.FromValues([ecu], p => p.Id),
        };
    }

    [Fact]
    public void Elec006_AnOutputSymbolOnALowSideChannel_IsReported_AndOnAHighSideOneIsNot()
    {
        // ADR 0021 §4: the symbol draws a high-side output.
        Assert.Empty(Check(OutputDrawnOn(TestParts.HighSide), "ELEC006"));
        var issue = Assert.Single(Check(OutputDrawnOn(TestParts.LowSide), "ELEC006"));
        Assert.Equal(Dcad.Sdk.Drc.DrcSeverity.Warning, issue.Severity);
        Assert.Contains("A1 · OUT1", issue.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Elec006_TheConfiguredKind_CountsFirst()
    {
        // A high-side channel set to PWM is a PWM output; a low-side one set to high-side may be drawn as high-side.
        Assert.Single(Check(OutputDrawnOn(TestParts.HighSide, PwmBlock, PwmBlock), "ELEC006"));
        Assert.Empty(Check(OutputDrawnOn(TestParts.LowSide, TestParts.HighSide, TestParts.HighSide), "ELEC006"));
    }

    [Fact]
    public void Elec006_AChannelLeftAtItsTemplate_MayBeDrawnByAnyKindItSupports() =>
        Assert.Empty(Check(OutputDrawnOn(TestParts.LowSide, null, TestParts.HighSide), "ELEC006"));
}
