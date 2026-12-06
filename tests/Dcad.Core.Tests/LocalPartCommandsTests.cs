// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Parts;
using Dcad.Core.Library;
using Dcad.Core.Model;
using static Dcad.Core.Tests.Fixture;

namespace Dcad.Core.Tests;

/// <summary>CMD-LOCALPART (CR-11: the same-pins case of <c>UpdateLocalPart</c>, and <c>RemoveLocalPart</c>).</summary>
public sealed class LocalPartCommandsTests
{
    private static ProjectDocument WithLocalLamp() => Empty().Run(new AddLocalPart(TestParts.Lamp));

    [Fact]
    public void UpdateLocalPart_ChangesTheSimpleFields_OfTheProjectsCopy()
    {
        var edited = TestParts.Lamp with
        {
            Description = "Halogen lamp, front",
            Manufacturer = "Osram",
            Properties = ValueDictionary.Create([new KeyValuePair<string, string>("power", "55")]),
        };

        var document = WithLocalLamp().Run(new UpdateLocalPart(edited));

        Assert.Equal(edited, document.LocalParts[TestParts.Lamp.Id]);
        AssertValid(document);
    }

    [Fact]
    public void UpdateLocalPart_NeedsThePartInTheProject()
    {
        Empty().Fails(new UpdateLocalPart(TestParts.Lamp), "PART_NOT_FOUND");
    }

    [Fact]
    public void UpdateLocalPart_RefusesAnInvalidPart()
    {
        WithLocalLamp().Fails(new UpdateLocalPart(TestParts.Lamp with { Mpn = string.Empty }), "PART_INVALID");
    }

    private static Part LampWithPin9 => TestParts.Lamp with
    {
        ConnectionPoints = [.. TestParts.Lamp.ConnectionPoints.Select(p => p with { Pins = [.. p.Pins, new PinDef { Id = "9" }] })],
    };

    [Fact]
    public void UpdateLocalPart_OfAPartADeviceUses_TakesEqualListsBuiltAgain_AsUnchanged()
    {
        var used = WithLocalLamp().Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)));
        var rebuilt = TestParts.Lamp with
        {
            Description = "Lamp, edited",
            ConnectionPoints = [.. TestParts.Lamp.ConnectionPoints],
            InternalLinks = [.. TestParts.Lamp.InternalLinks],
            Functions = [.. TestParts.Lamp.Functions],
        };

        var updated = used.Run(new UpdateLocalPart(rebuilt));

        Assert.Equal("Lamp, edited", updated.LocalParts[TestParts.Lamp.Id].Description);
    }

    [Fact]
    public void UpdateLocalPart_RefusesChangedPinsOrSymbols_OfAPartADeviceUses_UntilThePinMapExists()
    {
        var used = WithLocalLamp().Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)));

        used.Fails(new UpdateLocalPart(LampWithPin9), "PART_PINS_CHANGED");
        used.Fails(new UpdateLocalPart(TestParts.Lamp with { Functions = [TestParts.Map("lamp", TestParts.RelayCoil)] }), "PART_PINS_CHANGED");
    }

    [Fact]
    public void UpdateLocalPart_ChangesThePins_OfAPartNothingUses()
    {
        var document = WithLocalLamp().Run(new UpdateLocalPart(LampWithPin9));

        Assert.Equal(LampWithPin9, document.LocalParts[TestParts.Lamp.Id]);
    }

    [Fact]
    public void AddLocalSymbol_AddsOrReplaces_TheProjectsCopy_AndRefusesAnInvalidSymbol()
    {
        var symbol = TestParts.RelayCoil with { Id = SymbolRef.Parse("user.sym/coil-copy") };
        var document = Empty().Run(new AddLocalSymbol(symbol));
        Assert.Equal(symbol, document.LocalSymbols[symbol.Id]);

        var changed = symbol with { Description = "changed" };
        Assert.Equal(changed, document.Run(new AddLocalSymbol(changed)).LocalSymbols[symbol.Id]);

        Empty().Fails(new AddLocalSymbol(symbol with { Pins = [symbol.Pins[0], symbol.Pins[0]] }), "SYMBOL_INVALID");
    }

    [Fact]
    public void RemoveLocalPart_RemovesAnUnusedPart()
    {
        var document = WithLocalLamp().Run(new RemoveLocalPart(TestParts.Lamp.Id));

        Assert.False(document.LocalParts.ContainsKey(TestParts.Lamp.Id));
    }

    [Fact]
    public void RemoveLocalPart_RefusesAPartADeviceUses_NamingTheTags()
    {
        var document = WithLocalLamp().Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)));

        var errors = document.Fails(new RemoveLocalPart(TestParts.Lamp.Id), "PART_IN_USE");

        Assert.Contains("E1", errors[0].Message, StringComparison.Ordinal);
        Empty().Fails(new RemoveLocalPart(TestParts.Lamp.Id), "PART_NOT_FOUND");
    }

    [Fact]
    public void RemoveLocalPart_RefusesAPartTheHarnessUses_NotOnlyDevices()
    {
        var document = Empty().Run(new AddLocalPart(TestParts.Housing2)).Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)));
        Assert.Contains(TestParts.Housing2.Id, UsedParts.Referenced(document));

        document.Fails(new RemoveLocalPart(TestParts.Housing2.Id), "PART_IN_USE");
    }
}
