// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Library;
using Dcad.Core.Model;
using static Dcad.Core.Tests.Fixture;

namespace Dcad.Core.Tests;

/// <summary>CR-19: the texts a placed symbol can show, which it shows by default, and how one is set back to its default.</summary>
public sealed class SymbolTextFieldsTests
{
    private static ProjectDocument OneLamp() => Empty()
        .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id) with { Description = "Front" }))
        .Run(new AddSheet(NewSheet(1, 1)))
        .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1) }));

    private static SymbolInstance Symbol(ProjectDocument document) => document.Sheets[S(1)].Symbols[Sym(1)];

    [Fact]
    public void Of_ListsTheTag_TheDeviceTextsThatSaySomething_AndEachShownPinsNumber()
    {
        var document = OneLamp();

        var fields = SymbolTextFields.Of(document, TestParts.Catalog, TestParts.Lamp, document.Devices[D(1)], Symbol(document));

        Assert.Equal([TextField.Tag, TextField.Description, TextField.Part, TextField.Manufacturer, "pin.number:X1.1", "pin.number:X1.2"], fields);
    }

    [Fact]
    public void ByDefault_TheTagAndThePinNumbersShow_TheOtherTextsDoNot()
    {
        var document = OneLamp();
        bool Shown(ProjectDocument d, string field) => SymbolTextFields.IsShown(d, TestParts.Catalog, TestParts.Lamp, Symbol(d), field);

        Assert.True(Shown(document, TextField.Tag));
        Assert.True(Shown(document, "pin.number:X1.1"));
        Assert.False(Shown(document, TextField.Description));

        var noNumbers = document with { Settings = document.Settings with { Drawing = document.Settings.Drawing with { ShowPinNumbers = false } } };
        Assert.False(Shown(noNumbers, "pin.number:X1.1"));
        Assert.True(SymbolTextFields.IsShown(document, TestParts.Catalog, TestParts.Lamp with { ShownTexts = [TextField.Description] }, Symbol(document), TextField.Description));
    }

    [Fact]
    public void SetSymbolText_KeepsOnlyWhatDiffers_AndATextBackAtItsDefaultLeavesNoTrace()
    {
        var shown = OneLamp().Run(new SetSymbolText(S(1), Sym(1), TextField.Description, new SymbolText { Shown = true }));
        Assert.True(Symbol(shown).Texts[TextField.Description].Shown);
        Assert.Equal("Front", SymbolTextFields.Text(shown, TestParts.Catalog, TestParts.Lamp, shown.Devices[D(1)], Symbol(shown), TextField.Description));

        var back = shown.Run(new SetSymbolText(S(1), Sym(1), TextField.Description, new SymbolText()));
        Assert.Empty(Symbol(back).Texts);
        Assert.False(new SetSymbolText(S(1), Sym(1), " ", null).Apply(back, Context).Succeeded);
    }

    [Theory]
    [InlineData("pin.number:X1.1", true, "X1", "1")]
    [InlineData("pin.name:P.A.1", true, "P", "A.1")]
    [InlineData("pin.number:X1", false, "", "")]
    [InlineData("pin.number:.1", false, "", "")]
    [InlineData("tag", false, "", "")]
    public void APinField_NamesItsPortAndPin(string field, bool isPin, string port, string pin)
    {
        var parsed = TextField.TryPinNumber(field, out var a) || TextField.TryPinName(field, out a);

        Assert.Equal(isPin, parsed);
        if (isPin)
        {
            Assert.Equal(new LocalPinRef(port, pin), a);
        }
    }
}
