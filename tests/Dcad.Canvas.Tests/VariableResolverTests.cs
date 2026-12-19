// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Canvas.Rendering;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;
using static Dcad.Canvas.Tests.Fixture;

namespace Dcad.Canvas.Tests;

public sealed class VariableResolverTests
{
    private static ProjectDocument CreateTestDocument()
    {
        var doc = Empty()
            .Run(new AddSheet(NewSheet(1, 1) with
            {
                Title = "Power Distribution",
                TitleBlock = ValueDictionary.Create([
                    new KeyValuePair<string, string>("Company", "Acme Motors"),
                    new KeyValuePair<string, string>("Customer", "Global Fleet"),
                    new KeyValuePair<string, string>("DrawnBy", "Jane Doe"),
                    new KeyValuePair<string, string>("System", "HV Battery"),
                ]),
            }))
            .Run(new AddSheet(NewSheet(2, 2) with
            {
                Title = "Lighting",
            }));

        var meta = doc.Meta with
        {
            Name = "Apollo Project",
            Description = "Electric Hypercar",
            Author = "Chief Engineer",
            CreatedAt = new DateTimeOffset(2026, 11, 7, 10, 0, 0, TimeSpan.Zero),
        };

        var revisions = ValueList.Create<Revision>(
        [
            new Revision("A", new DateTimeOffset(2026, 10, 1, 0, 0, 0, TimeSpan.Zero), "Author A", "Initial release"),
            new Revision("B", new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero), "Author B", "Added relay circuit"),
        ]);

        return doc with
        {
            Meta = meta,
            Revisions = revisions,
        };
    }

    [Fact]
    public void Resolve_ResolvesStandardProjectAndSheetVariables()
    {
        var doc = CreateTestDocument();
        var sheet = doc.Sheets.Values.First(s => s.Number == 1);
        var fixedDate = new DateTimeOffset(2026, 11, 7, 0, 0, 0, TimeSpan.Zero);

        var text = "Project: {Project.Name} | Sheet {Sheet.Number} of {Sheet.Count} | Date: {Date}";
        var resolved = VariableResolver.Resolve(text, doc, sheet, fixedDate);

        Assert.Equal("Project: Apollo Project | Sheet 1 of 2 | Date: 2026-11-07", resolved);
    }

    [Fact]
    public void Resolve_ResolvesSheetTitleBlockVariables()
    {
        var doc = CreateTestDocument();
        var sheet = doc.Sheets.Values.First(s => s.Number == 1);

        var text = "{Company} - {Customer} - Drawn by {DrawnBy}";
        var resolved = VariableResolver.Resolve(text, doc, sheet);

        Assert.Equal("Acme Motors - Global Fleet - Drawn by Jane Doe", resolved);
    }

    [Fact]
    public void Resolve_ResolvesLatestRevisionInfo()
    {
        var doc = CreateTestDocument();
        var sheet = doc.Sheets.Values.First(s => s.Number == 1);

        var text = "Rev: {Rev.Index} ({Rev.Date}): {Rev.Description} by {Rev.Author}";
        var resolved = VariableResolver.Resolve(text, doc, sheet);

        Assert.Equal("Rev: B (2026-11-01): Added relay circuit by Author B", resolved);
    }

    [Fact]
    public void Resolve_HandlesEscapedBraces()
    {
        var doc = CreateTestDocument();
        var sheet = doc.Sheets.Values.First(s => s.Number == 1);

        var text = "{{Literal text}} and {Project.Name}";
        var resolved = VariableResolver.Resolve(text, doc, sheet);

        Assert.Equal("{Literal text} and Apollo Project", resolved);
    }

    [Fact]
    public void Resolve_MarksUnknownVariablesWithQuestionMark()
    {
        var doc = CreateTestDocument();
        var sheet = doc.Sheets.Values.First(s => s.Number == 1);

        var text = "Unknown: {NonExistent.Field}";
        var resolved = VariableResolver.Resolve(text, doc, sheet);

        Assert.Equal("Unknown: ?{NonExistent.Field}", resolved);
    }

    [Fact]
    public void Resolve_CustomSheetFieldFromTitleBlock()
    {
        var doc = CreateTestDocument();
        var sheet = doc.Sheets.Values.First(s => s.Number == 1);

        var text = "Subsystem: {Sheet.Custom.System}";
        var resolved = VariableResolver.Resolve(text, doc, sheet);

        Assert.Equal("Subsystem: HV Battery", resolved);
    }

    [Fact]
    public void Resolve_ResolvesProjectMetaProperties()
    {
        var doc = CreateTestDocument();
        doc = doc with
        {
            Meta = doc.Meta with
            {
                Properties = ValueDictionary.Create([
                    new KeyValuePair<string, string>("company", "Hyperion Dynamics"),
                    new KeyValuePair<string, string>("customer", "Apex Racing"),
                    new KeyValuePair<string, string>("number", "PRJ-9000"),
                    new KeyValuePair<string, string>("vehicle", "EV-01"),
                    new KeyValuePair<string, string>("approvedBy", "Chief Inspector"),
                    new KeyValuePair<string, string>("custom.BatteryPack", "BP-800V"),
                ]),
            },
        };
        var sheet = doc.Sheets.Values.First(s => s.Number == 2); // Sheet 2 has no TitleBlock overrides

        var text = "{Company} | {Customer} | {Proj.No} | {Vehicle} | {ApprovedBy} | {Project.Custom.BatteryPack}";
        var resolved = VariableResolver.Resolve(text, doc, sheet);

        Assert.Equal("Hyperion Dynamics | Apex Racing | PRJ-9000 | EV-01 | Chief Inspector | BP-800V", resolved);
    }

    [Fact]
    public void TheStandardTitleBlock_PrintsNoMadeUpWord_AndNoDateNobodyGave()
    {
        var document = ProjectDocument.Create("Headlamps", DateTimeOffset.UnixEpoch);
        var sheet = NewSheet(1, 1);
        var content = new Dcad.Canvas.Rendering.Frames.FrameContent(document, sheet, TitleBlockCaptions.For("vi"), new DateTimeOffset(2026, 12, 19, 0, 0, 0, TimeSpan.Zero));

        var printed = StandardTitleBlock.Create().Elements.OfType<TextElement>().Where(t => !t.Id.StartsWith("caption-", StringComparison.Ordinal))
            .Select(t => content.Evaluate(t.Text)).Where(t => t.Length > 0);

        Assert.Equal(["Sơ đồ", "Headlamps", "Trang 1 / 0"], printed); // the type in the drawing's language, the project, the page
    }

    /// <summary>CR-36 e: the frame editors' Show expressions.</summary>
    [Fact]
    public void ShowExpressions_LeavesEveryTextAsItIsWritten()
    {
        var document = CreateTestDocument();
        var content = new Dcad.Canvas.Rendering.Frames.FrameContent(document, document.Sheets.Values.First(), TitleBlockCaptions.For("en")) { ShowExpressions = true };

        Assert.Equal("{Project.Name} / {page|'?'}", content.Evaluate("{Project.Name} / {page|'?'}"));
        Assert.Equal(string.Empty, content.Evaluate(null));
    }

    [Fact]
    public void EveryExpressionOffered_IsKnown()
    {
        var document = CreateTestDocument();
        var content = new Dcad.Canvas.Rendering.Frames.FrameContent(document, document.Sheets.Values.First(), TitleBlockCaptions.For("en"));
        Assert.All(Dcad.Canvas.Rendering.Frames.FrameContent.Suggestions, e => Assert.DoesNotContain("?{", content.Evaluate(e), StringComparison.Ordinal));
        Assert.All(FrameFields.Standard, f => Assert.DoesNotContain("?{", content.Evaluate(f.Expression), StringComparison.Ordinal));
        Assert.All(FrameFields.Standard, f => Assert.NotEqual(f.Key, content.Evaluate("{caption." + f.Key + "}"))); // each has a caption to print
    }
}
