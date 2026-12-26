// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Modules.Library.PartEditor.Editing;

namespace Dcad.Modules.Library.Tests;

/// <summary>CR-56: the pin table of a datasheet is read as it is copied, and a pin is what it is called.</summary>
public sealed class PinTableTests
{
    private static readonly IReadOnlyList<ChannelType> Types = PartChannels.TypesOf(
        new InMemoryPartCatalog([], [], functionTypes: Enum.GetValues<IoKind>().Where(k => k != IoKind.Other).Select(k => new FunctionDefinition
        {
            Id = FunctionTypeId.Parse("t/" + k.ToString().ToLowerInvariant()),
            Io = k,
            Points = k is IoKind.Can or IoKind.CanFd ? ["H", "L"] : ["P" + (int)k],
        })), null);

    [Fact]
    public void Headings_SayWhatTheColumnsAre()
    {
        var rows = PinTable.Read("Signal\tPin No.\tConnector\tMax current (A)\tType\r\nLamp left\t1\tX1\t2,5\tPWM output\r\n\t2\t\t\t\r\nHorn\t1\tX2\t\t\r\n");
        Assert.Equal([new("X1", "1", "Lamp left", "PWM output", "2,5"), new("X1", "2", "", "", ""), new("X2", "1", "Horn", "", "")], rows);
        Assert.Equal([new("", "7", "Đèn", "Ngõ ra số", "")], PinTable.Read("Chân\tTên\tLoại\n7\tĐèn\tNgõ ra số"));
        Assert.Equal([new("", "7", "PWM", "", "")], PinTable.Read("Pin\tFunction\n7\tPWM"));
        Assert.Equal([new("", "7", "OUT1", "", "")], PinTable.Read("Pin name\tPin\nOUT1\t7"));
    }

    [Fact]
    public void WithoutHeadings_TheNumbersAreThePins()
    {
        Assert.Equal([new("", "1", "DI1", "", ""), new("", "2", "DI2", "", "")], PinTable.Read("1\tDI1\n2\tDI2"));
        Assert.Equal([new("", "1", "DI1", "", ""), new("", "2", "DI2", "", "")], PinTable.Read("DI1\t1\nDI2\t2"));
        Assert.Equal([new("C1", "1", "A", "", ""), new("C1", "2", "B", "", ""), new("C2", "1", "C", "", ""), new("C2", "2", "D", "", "")],
            PinTable.Read("C1\t1\tA\nC1\t2\tB\nC2\t1\tC\nC2\t2\tD"));
        Assert.Equal([new("", "1", "Supply 24 V", "", ""), new("", "2", "CAN high", "", "")], PinTable.Read("1 Supply 24 V\n2 CAN high")); // out of a PDF
        Assert.Empty(PinTable.Read(" \r\n"));
        Assert.Equal((false, true, true), (PinTable.IsTable("DI1"), PinTable.IsTable("1\tDI1"), PinTable.IsTable("1\n2")));
    }

    [Theory]
    [InlineData("DIN1", "DigitalIn")]
    [InlineData("Digital input 4", "DigitalIn")]
    [InlineData("Ngõ vào số", "DigitalIn")]
    [InlineData("DIN/AIN/FreqIN", "DigitalIn AnalogInVoltage FrequencyIn")]
    [InlineData("AIN/Temp/Rheo", "AnalogInVoltage AnalogInResistive")]
    [InlineData("PWM/DOUT/PVG", "PwmOut HighSideOut")]
    [InlineData("AI_03 4..20 mA", "AnalogInCurrent")]
    [InlineData("OUT12", "HighSideOut")]
    [InlineData("LSO2", "LowSideOut")]
    [InlineData("CAN0_H", "Can")]
    [InlineData("CAN FD low", "CanFd")]
    [InlineData("CAN shield", "")]
    [InlineData("LIN1", "Lin")]
    [InlineData("GND", "GroundIn")]
    [InlineData("Sensor ground", "SensorGround")]
    [InlineData("Sensor supply 10 V", "SensorSupply")]
    [InlineData("+5V", "SensorSupply")]
    [InlineData("VBAT", "PowerIn")]
    [InlineData("Supply 11-36 V", "PowerIn")]
    [InlineData("KL15", "PowerIn")]
    [InlineData("n.c.", "")]
    public void APin_IsWhatItIsCalled(string name, string kinds)
    {
        var found = PinKinds.Of(name, Types);
        Assert.Equal(kinds, string.Join(' ', found.Where(t => !t.IsPlain).Select(t => t.Kind)));
        Assert.Equal(kinds.Length == 0, found is [{ IsPlain: true }]);
    }

    [Fact]
    public void AnUnknownName_IsNoKind()
    {
        Assert.Empty(PinKinds.Of("Lamp left", Types));
        Assert.Empty(PinKinds.Of("", Types));
    }

    [Theory]
    [InlineData("CAN0_H", "CAN0", "H")]
    [InlineData("CAN 1 low", "CAN 1", "L")]
    [InlineData("CAN +", "CAN", "H")]
    [InlineData("CANL", "CAN", "L")]
    public void ABusPin_SaysItsSide(string name, string bus, string point) => Assert.Equal((bus, point), PinKinds.SideOf(name));
}
