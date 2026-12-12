// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Library;
using Dcad.Core.Model;
using static Dcad.Core.Tests.Fixture;

namespace Dcad.Core.Tests;

/// <summary>
/// ADR 0023 §8 (step P6 c3): an ECU's channels are its I/O functions - the kind is the block's, the name and the limits the
/// part function's, the signal, load and notes the device function's. <see cref="DeviceIo"/> is the one reader.
/// </summary>
public sealed class DeviceIoTests
{
    private const int Ecu = 1;
    private const int Lamp = 2;

    [Fact]
    public void AnEcu_HasOneChannelPerIoFunction_InPinOrder()
    {
        var document = WithEcu();
        var channels = DeviceIo.Of(document, TestParts.Catalog, document.Devices[D(Ecu)]);

        Assert.Equal(["out1", "out2", "in3", "can"], channels.Select(c => c.Function));
        Assert.Equal(["CH1", "CH2", "CH3", "CAN1"], channels.Select(c => c.Name));
        Assert.Equal([IoKind.HighSideOut, IoKind.LowSideOut, IoKind.AnalogInVoltage, IoKind.Can], channels.Select(c => c.Kind));
        Assert.Equal([new LocalPinRef("X1", "4"), new LocalPinRef("X1", "5")], channels[3].Pins);
        Assert.Equal(10, channels[0].MaxCurrentA);
        Assert.Null(channels[2].MaxCurrentA);
    }

    [Fact]
    public void AChannel_MayBeSetToItsTemplateOrAnAlternative()
    {
        var document = WithEcu();
        var output = DeviceIo.Of(document, TestParts.Catalog, document.Devices[D(Ecu)])[0];

        Assert.Equal([IoKind.HighSideOut, IoKind.PwmOut], output.Choices.Select(c => c.Kind));
        Assert.Equal(TestParts.Pwm.Id, output.TypeFor(IoKind.PwmOut));
        Assert.Null(output.TypeFor(IoKind.DigitalIn));
        Assert.False(output.IsConfigured);

        var function = document.Devices[D(Ecu)].Functions["out1"];
        var configured = document.Run(new SetFunction(D(Ecu), "out1", function with { Type = TestParts.Pwm.Id }));
        var pwm = DeviceIo.Of(configured, TestParts.Catalog, configured.Devices[D(Ecu)])[0];
        Assert.Equal(IoKind.PwmOut, pwm.Kind);
        Assert.True(pwm.IsConfigured);
    }

    [Fact]
    public void TheSignalLoadAndNotes_AreTheDeviceFunctions_AndItsValuesOverrideThePartsOnes()
    {
        var document = WithEcu().Run(new AddDevice(NewDevice(Lamp, "E1", TestParts.Lamp.Id)));
        var function = document.Devices[D(Ecu)].Functions["out1"];
        var values = function.Values.SetItem(DeviceIo.MaxCurrent, "8").SetItem(DeviceIo.LoadCurrent, "4.5");
        document = document.Run(new SetFunction(D(Ecu), "out1", function with { Signal = "HORN", Load = D(Lamp), Notes = "front", Values = values }));

        var channel = DeviceIo.Of(document, TestParts.Catalog, document.Devices[D(Ecu)])[0];

        Assert.Equal(("HORN", (DeviceId?)D(Lamp), "front"), (channel.Signal, channel.Load, channel.Notes));
        Assert.Equal(8, channel.MaxCurrentA);
        Assert.Equal(4.5, channel.LoadCurrentA);
        Assert.True(channel.IsAssigned);
    }

    [Fact]
    public void At_FindsTheChannelThatHoldsAPin()
    {
        var document = WithEcu();
        var ecu = document.Devices[D(Ecu)];

        Assert.Equal("can", DeviceIo.At(document, TestParts.Catalog, ecu, new LocalPinRef("X1", "5"))?.Function);
        Assert.Null(DeviceIo.At(document, TestParts.Catalog, ecu, new LocalPinRef("X1", "6")));
    }

    [Fact]
    public void ADeviceWithNoIoFunction_HasNoChannels()
    {
        var document = WithEcu().Run(new AddDevice(NewDevice(Lamp, "E1", TestParts.Lamp.Id)));

        Assert.False(DeviceIo.HasChannels(document, TestParts.Catalog, document.Devices[D(Lamp)]));
        Assert.True(DeviceIo.HasChannels(document, TestParts.Catalog, document.Devices[D(Ecu)]));
    }

    [Fact]
    public void ADeviceWithNoPart_HasTheChannelsOfItsOwnFunctions_OnlyOfTheirOwnKind()
    {
        var input = new DeviceFunction { Type = TestParts.DigitalIn.Id, Points = ValueDictionary.Create([new KeyValuePair<string, LocalPinRef>("I", new("P", "1"))]) };
        var document = Empty().Run(new AddDevice(new Device { Id = D(3), Tag = "A9", Functions = ValueDictionary.Create([new KeyValuePair<string, DeviceFunction>("di", input)]) }));

        var channel = Assert.Single(DeviceIo.Of(document, TestParts.Catalog, document.Devices[D(3)]));

        Assert.Equal(("di", IoKind.DigitalIn), (channel.Name, channel.Kind));
        Assert.Equal([IoKind.DigitalIn], channel.Choices.Select(c => c.Kind));
    }

    private static ProjectDocument WithEcu() => Empty().Run(new AddDevice(NewDevice(Ecu, "A1", TestParts.Ecu.Id)));
}
