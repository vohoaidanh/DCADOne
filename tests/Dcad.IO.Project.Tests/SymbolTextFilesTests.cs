// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Model;

namespace Dcad.IO.Project.Tests;

/// <summary>CR-19: a placed symbol's texts in the sheet file, and the texts a file written before CR-19 kept in its extension data.</summary>
public sealed class SymbolTextFilesTests
{
    private static (ProjectDocument Document, Sheet Sheet, SymbolInstance Symbol) Sample()
    {
        var document = ProjectStorage.Load(Repo.HeadlampSample).Document;
        var sheet = document.Sheets.Values.OrderBy(s => s.Number).First();
        return (document, sheet, sheet.Symbols.Values.OrderBy(s => s.Id).First());
    }

    private static ProjectDocument With(ProjectDocument document, Sheet sheet, SymbolInstance symbol) =>
        document with { Sheets = document.Sheets.SetItem(sheet.Id, sheet with { Symbols = sheet.Symbols.SetItem(symbol.Id, symbol) }) };

    private static SymbolInstance ReadBack(ProjectDocument document, Sheet sheet, SymbolInstance symbol) =>
        ProjectFormat.Deserialize(ProjectFormat.Serialize(document)).Document.Sheets[sheet.Id].Symbols[symbol.Id];

    [Fact]
    public void ASymbolsTexts_AreWrittenAndReadBack()
    {
        var (document, sheet, symbol) = Sample();
        var texts = symbol with
        {
            Texts = symbol.Texts
                .SetItem(TextField.Tag, new SymbolText { At = new Point2(2.5, -1) })
                .SetItem(TextField.Attribute("power"), new SymbolText { Shown = true, Rotation = Rotation.R180, Style = new TextStyle { HeightMm = 3.5, Color = 0xC00000, Bold = true } })
                .SetItem("pin.number:X1.1", new SymbolText { Shown = false }),
        };

        Assert.Equal(texts, ReadBack(With(document, sheet, texts), sheet, texts));
    }

    [Theory]
    [InlineData("\"description\"", TextField.Description, true)]
    [InlineData("\"part\"", TextField.Part, true)]
    [InlineData("\"none\"", TextField.Value, false)]
    public void TheTextsOfAFileWrittenBeforeCr19_AreReadIntoFields_AndTheOldKeysDropped(string line, string field, bool shown)
    {
        var (document, sheet, symbol) = Sample();
        var old = symbol with
        {
            Texts = Dcad.Core.Collections.ValueDictionary<string, SymbolText>.Empty,
            Ext = symbol.Ext
                .SetItem("dcad.ui.text.tag", "{\"x\":1,\"y\":2}")
                .SetItem("dcad.ui.text.second", line)
                .SetItem("dcad.ui.text.second-offset", "{\"x\":3,\"y\":0}"),
        };

        var read = ReadBack(With(document, sheet, old), sheet, old);

        Assert.False(read.Texts.ContainsKey(TextField.Tag)); // an offset on the page cannot follow a turn: the tag goes back to its place
        Assert.Equal(shown, read.Texts[field].Shown);
        Assert.Null(read.Texts[field].At);

        Assert.DoesNotContain(read.Ext.Keys, k => k.StartsWith("dcad.ui.text.", StringComparison.Ordinal));
    }

    [Fact]
    public void AnOffsetOfTheFirstCr19Form_IsReadAndDropped_WhatShowsStays()
    {
        var (document, sheet, symbol) = Sample();
        var shown = symbol with { Texts = symbol.Texts.SetItem(TextField.Tag, new SymbolText { Shown = false }) };
        var files = ProjectFormat.Serialize(With(document, sheet, shown)).ToDictionary(f => f.Key, f => f.Value);
        var sheetFile = files.Single(f => System.Text.Encoding.UTF8.GetString(f.Value).Contains("\"shown\": false", StringComparison.Ordinal));
        var old = System.Text.Encoding.UTF8.GetString(sheetFile.Value).Replace("\"shown\": false", "\"shown\": false, \"x\": 3, \"y\": 4", StringComparison.Ordinal);
        files[sheetFile.Key] = System.Text.Encoding.UTF8.GetBytes(old);

        var read = ProjectFormat.Deserialize(files).Document.Sheets[sheet.Id].Symbols[symbol.Id].Texts[TextField.Tag];

        Assert.Equal(new SymbolText { Shown = false }, read);
    }

    [Fact]
    public void CR21_AVerticalTextOfTheCr19Form_IsReadAsTurned90()
    {
        var (document, sheet, symbol) = Sample();
        var shown = symbol with { Texts = symbol.Texts.SetItem(TextField.Tag, new SymbolText { Shown = false }) };
        var files = ProjectFormat.Serialize(With(document, sheet, shown)).ToDictionary(f => f.Key, f => f.Value);
        var sheetFile = files.Single(f => System.Text.Encoding.UTF8.GetString(f.Value).Contains("\"shown\": false", StringComparison.Ordinal));
        files[sheetFile.Key] = System.Text.Encoding.UTF8.GetBytes(System.Text.Encoding.UTF8.GetString(sheetFile.Value).Replace("\"shown\": false", "\"shown\": false, \"vertical\": true", StringComparison.Ordinal));

        var read = ProjectFormat.Deserialize(files).Document.Sheets[sheet.Id].Symbols[symbol.Id].Texts[TextField.Tag];

        Assert.Equal(Rotation.R90, read.Rotation);
    }

    [Fact]
    public void CR21_TheProjectsTextStyles_AreWrittenAndReadBack()
    {
        var (document, _, _) = Sample();
        var styled = document with
        {
            Settings = document.Settings with
            {
                Drawing = document.Settings.Drawing with
                {
                    TextStyles = Dcad.Core.Collections.ValueDictionary.Create([new KeyValuePair<string, TextStyle>(TextField.KindPinNumber, new TextStyle { HeightMm = 1.8, Italic = true, Frame = true, Mask = false, Font = TextFonts.JetBrainsMono })]),
                },
            },
        };

        var read = ProjectFormat.Deserialize(ProjectFormat.Serialize(styled)).Document;

        Assert.Equal(styled.Settings.Drawing.TextStyles, read.Settings.Drawing.TextStyles);
    }

    [Fact]
    public void CR24_TheProjectsUnits_AreWrittenAndReadBack()
    {
        var (document, _, _) = Sample();
        var units = Dcad.Core.Collections.ValueDictionary.Create([new KeyValuePair<string, string>("power", "kW"), new KeyValuePair<string, string>("temperature", "°F")]);
        var set = document with { Settings = document.Settings with { Units = units, WireSizeDisplay = WireSizeDisplay.Awg } };

        var read = ProjectFormat.Deserialize(ProjectFormat.Serialize(set)).Document.Settings;

        Assert.Equal((units, WireSizeDisplay.Awg), (read.Units, read.WireSizeDisplay));
    }

    [Fact]
    public void CR21_APartsTextStyles_AreWrittenAndReadBack()
    {
        var (document, _, _) = Sample();
        var part = document.LocalParts.Values.First();
        var styled = part with { TextStyles = Dcad.Core.Collections.ValueDictionary.Create([new KeyValuePair<string, TextStyle>(TextField.Tag, new TextStyle { HeightMm = 3.5, Color = 0x0050C0, Bold = true })]) };
        var withPart = document with { LocalParts = document.LocalParts.SetItem(part.Id, styled) };

        var read = ProjectFormat.Deserialize(ProjectFormat.Serialize(withPart)).Document.LocalParts[part.Id];

        Assert.Equal(styled.TextStyles, read.TextStyles);
    }
}
