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

    [Fact]
    public void AnEdit_SetsOnlyWhatItChanged_EachTextKeepsTheRestOfItsOwnLook()
    {
        var red270 = new SymbolText { Rotation = Rotation.R270, Style = new TextStyle { Color = 0xC00000, Bold = true } };
        var taller = new SymbolTextEdit(new TextStyle { HeightMm = 5 }, Rotation.R0, SymbolTextMembers.Height);

        Assert.Equal(new SymbolText { Rotation = Rotation.R270, Style = new TextStyle { HeightMm = 5, Color = 0xC00000, Bold = true } }, taller.ApplyTo(red270));

        var notBold = new SymbolTextEdit(new TextStyle(), Rotation.R0, SymbolTextMembers.Bold | SymbolTextMembers.Color | SymbolTextMembers.Rotation);
        Assert.True(notBold.ApplyTo(red270).IsDefault); // nothing of its own left
    }

    [Fact]
    public void CR22_FrameAndMask_ComeFromTheLevelAbove_LikeEveryOtherMember()
    {
        var own = new TextStyle { Frame = false };
        var part = new TextStyle { Frame = true, Mask = true };

        Assert.Equal(new TextStyle { Frame = false, Mask = true }, own.Over(part));
        Assert.False(new TextStyle { Mask = false }.IsEmpty);
    }

    [Fact]
    public void CR22_AnEdit_MovesTheText_AndResetTakesBackEverything()
    {
        var own = new SymbolText { Rotation = Rotation.R90, Style = new TextStyle { HeightMm = 5, Frame = true } };
        var moved = new SymbolTextEdit(TextStyle.Empty, Rotation.R0, SymbolTextMembers.At) { At = new Point2(4, -2) };

        Assert.Equal(own with { At = new Point2(4, -2) }, moved.ApplyTo(own));
        Assert.Equal(new SymbolText { Shown = own.Shown }, SymbolTextEdit.Reset.ApplyTo(moved.ApplyTo(own)));
    }

    [Fact]
    public void CR22_TheProjectsLookOfAKind_TakesOnlyTheChangedMembers()
    {
        var project = new TextStyle { HeightMm = 2.5, Color = 0xC00000 };
        var masked = new SymbolTextEdit(new TextStyle { Mask = true, HeightMm = 7 }, Rotation.R90, SymbolTextMembers.Mask | SymbolTextMembers.Rotation);

        Assert.Equal(project with { Mask = true }, masked.StyleOver(project));
    }

    [Fact]
    public void AHeightOutOfRange_IsAnInvariant_OfTheProjectAndOfAPart()
    {
        var document = OneLamp();
        var bad = Collections.ValueDictionary.Create([new KeyValuePair<string, TextStyle>(TextField.KindTag, new TextStyle { HeightMm = 200 })]);

        var project = document with { Settings = document.Settings with { Drawing = document.Settings.Drawing with { TextStyles = bad } } };
        Assert.Contains(Validation.DocumentValidator.Validate(project, TestParts.Catalog), e => e.Code == "TEXT_HEIGHT_INVALID");
        Assert.Contains(Library.PartValidator.Validate(TestParts.Lamp with { TextStyles = bad }).Errors, e => e.Code == "TEXT_HEIGHT_INVALID");
    }
}
