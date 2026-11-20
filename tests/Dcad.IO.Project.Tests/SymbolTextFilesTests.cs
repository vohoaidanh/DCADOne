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
                .SetItem(TextField.Tag, new SymbolText { Offset = new Point2(2.5, -1) })
                .SetItem(TextField.Attribute("power"), new SymbolText { Shown = true, Vertical = true })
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

        Assert.Equal(new Point2(1, 2), read.Texts[TextField.Tag].Offset);
        Assert.Equal(shown, read.Texts[field].Shown);
        if (shown)
        {
            Assert.Equal(new Point2(4, 2), read.Texts[field].Offset); // it sat under the tag and moved with it
        }

        Assert.DoesNotContain(read.Ext.Keys, k => k.StartsWith("dcad.ui.text.", StringComparison.Ordinal));
    }
}
