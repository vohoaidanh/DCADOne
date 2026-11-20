// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Commands.Devices;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;
using static Dcad.Core.Tests.Fixture;

namespace Dcad.Core.Tests;

/// <summary>CR-21: how a symbol text looks - the symbol's own style over the part's (field, then kind) over the project's.</summary>
public sealed class TextStyleTests
{
    private static ProjectDocument OneLamp() => Empty()
        .Run(new AddDevice(NewDevice(1, "E1", TestParts.Lamp.Id)))
        .Run(new AddSheet(NewSheet(1, 1)))
        .Run(new PlaceSymbol(S(1), new SymbolInstance { Id = Sym(1), DeviceId = D(1) }));

    [Theory]
    [InlineData(TextField.Tag, TextField.KindTag)]
    [InlineData("pin.number:X1.1", TextField.KindPinNumber)]
    [InlineData("pin.name:X1.1", TextField.KindPinName)]
    [InlineData("attr:power", TextField.KindProperty)]
    [InlineData(TextField.Description, TextField.KindProperty)]
    public void EachField_HasAKind(string field, string kind) => Assert.Equal(kind, TextField.KindOf(field));

    [Fact]
    public void TheSymbolsStyle_GoesOverThePartsFieldAndKind_OverTheProjects_MemberByMember()
    {
        var document = OneLamp();
        document = document with
        {
            Settings = document.Settings with
            {
                Drawing = document.Settings.Drawing with
                {
                    TextStyles = Collections.ValueDictionary.Create([new KeyValuePair<string, TextStyle>(TextField.KindTag, new TextStyle { HeightMm = 5, Font = TextFonts.Inter, Italic = true })]),
                },
            },
        };
        var part = TestParts.Lamp with
        {
            TextStyles = Collections.ValueDictionary.Create(
            [
                new KeyValuePair<string, TextStyle>(TextField.KindProperty, new TextStyle { HeightMm = 1.8, Color = 0x0050C0 }), // every property
                new KeyValuePair<string, TextStyle>(TextField.Tag, new TextStyle { HeightMm = 3.5, Color = 0xC00000 }), // the tag's field and kind are one
            ]),
        };
        var symbol = document.Sheets[S(1)].Symbols[Sym(1)];
        symbol = symbol with { Texts = symbol.Texts.SetItem(TextField.Tag, new SymbolText { Style = new TextStyle { Bold = true } }) };

        var style = SymbolTextFields.StyleOf(document, part, symbol, TextField.Tag);

        Assert.Equal(new TextStyle { HeightMm = 3.5, Font = TextFonts.Inter, Color = 0xC00000, Bold = true, Italic = true }, style);
        Assert.Equal(new TextStyle { HeightMm = 1.8, Color = 0x0050C0 }, SymbolTextFields.StyleOf(document, part, symbol, TextField.Description));
        Assert.True(SymbolTextFields.StyleOf(document, TestParts.Lamp, symbol, "pin.number:X1.1").IsEmpty); // nothing says anything
    }

    [Fact]
    public void ATextHeightOutOfRange_IsRefused_AndAnEmptyStyleIsNoDifference()
    {
        var document = OneLamp();

        Assert.False(new SetSymbolText(S(1), Sym(1), TextField.Tag, new SymbolText { Style = new TextStyle { HeightMm = 0.1 } }).Apply(document, new Commands.CommandContext(TestParts.Catalog)).Succeeded);
        Assert.True(new SymbolText { Style = TextStyle.Empty }.IsDefault);
        Assert.False(new SymbolText { Rotation = Rotation.R180 }.IsDefault);
    }

    [Theory]
    [InlineData(0xC00000u, "#C00000")]
    [InlineData(0x0050C0u, "#0050C0")]
    public void AColour_IsWrittenAsHex_AndReadBack(uint rgb, string text)
    {
        Assert.Equal(text, TextStyle.ColorText(rgb));
        Assert.True(TextStyle.TryParseColor(text, out var back));
        Assert.Equal(rgb, back);
        Assert.False(TextStyle.TryParseColor("red", out _));
    }
}
