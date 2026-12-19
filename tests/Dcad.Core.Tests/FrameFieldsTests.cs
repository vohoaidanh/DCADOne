// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Collections;
using Dcad.Core.Model;

namespace Dcad.Core.Tests;

/// <summary>CR-46: the fields of a page are read off its plot frame, and one place says what a field's value is.</summary>
public sealed class FrameFieldsTests
{
    private static readonly FrameField Serial = new()
    {
        Key = "Serial",
        Names = ValueDictionary.Create([new KeyValuePair<string, string>("en", "Serial no. from"), new KeyValuePair<string, string>("vi", "Từ số máy")]),
        Owner = FieldOwner.ProjectThenPage,
    };

    private static TitleBlock Block(params string[] texts) => new()
    {
        Id = "acme/title",
        WidthMm = 100,
        HeightMm = 20,
        Elements = [.. texts.Select((t, i) => new TextElement { Id = $"t{i}", X = 1, Y = 1, Text = t })],
    };

    private static ProjectDocument Project(string? number = "P-1", params Revision[] revisions)
    {
        var document = ProjectDocument.Create("Telehandler", DateTimeOffset.UnixEpoch);
        return document with
        {
            Meta = document.Meta with { Author = "An", Properties = ValueDictionary.Create([new KeyValuePair<string, string>("number", number ?? string.Empty), new("custom.Serial", "0001")]) },
            Revisions = [.. revisions],
        };
    }

    private static Sheet Page(params (string Key, string Value)[] values) => new()
    {
        Id = SheetId.New(),
        Number = 4,
        Title = "Pump",
        PlotFrameId = "x",
        TitleBlock = ValueDictionary.Create(values.Select(v => new KeyValuePair<string, string>(v.Key, v.Value))),
    };

    [Fact]
    public void TheStandardBlock_PrintsEveryFieldIso7200AsksFor()
    {
        var fields = FrameFields.Of(StandardTitleBlock.Create());

        Assert.Empty(FrameFields.MissingOfIso(fields));
        Assert.Contains(fields, f => f.Key == FrameFields.ApprovedBy);
        Assert.Empty(StandardTitleBlock.Create().OwnFields);
        Assert.Empty(FrameValidator.Validate(StandardTitleBlock.Create()));
        Assert.Empty(FrameValidator.Validate(StandardTitleBlock.Create(175, 35)));
    }

    [Fact]
    public void ABlock_HasTheFieldsItsTextsName_InTheirOrder_AndNoOther()
    {
        var fields = FrameFields.Of(Block("Checked: {CheckedBy}", "{caption.Title} {Sheet.Title|'none'}", "{{DocumentNumber}}", "{Date}"));

        Assert.Equal([FrameFields.Title, FrameFields.CheckedBy], fields.Select(f => f.Key));
        Assert.Contains(FrameFields.MissingOfIso(fields), f => f.Key == FrameFields.ApprovedBy);
    }

    [Fact]
    public void AFieldReadOnlyThroughTheProject_IsTheProjectsHere()
    {
        Assert.Equal(FieldOwner.Project, Assert.Single(FrameFields.Of(Block("{Project.Number}"))).Owner);
        Assert.Equal(FieldOwner.ProjectThenPage, Assert.Single(FrameFields.Of(Block("{DocumentNumber|Project.Number|'001'}"))).Owner);
    }

    [Fact]
    public void AnOwnField_TakesItsDefinition_AndOneWithoutItIsItsKey()
    {
        var block = Block(Serial.Expression, "{Sheet.Custom.Zone}") with { OwnFields = [Serial, new FrameField { Key = "Unprinted" }] };

        var fields = FrameFields.Of(block);

        Assert.Equal(["Serial", "Zone"], fields.Select(f => f.Key));
        Assert.Equal((FieldOwner.ProjectThenPage, "Từ số máy"), (fields[0].Owner, fields[0].NameFor("vi")));
        Assert.Equal((FieldOwner.Page, "Zone"), (fields[1].Owner, fields[1].NameFor("vi")));
    }

    [Fact]
    public void AFramesFields_AreThoseOfAllItsBlocksAndItsOwnTexts()
    {
        var frame = PlotFrameDefaults.All[PlotFrameDefaults.A3LandscapeId] with
        {
            TitleBlocks = [new TitleBlockPlacement { Block = Block("{Sheet.Title}") }, new TitleBlockPlacement { Block = Block(Serial.Expression) with { OwnFields = [Serial] } }],
            Elements = [new TextElement { Id = "note", X = 1, Y = 1, Text = "{Customer}" }],
        };

        Assert.Equal([FrameFields.Title, FrameFields.Customer, "Serial"], FrameFields.Of(frame).Select(f => f.Key));
    }

    [Fact]
    public void AValue_IsThePagesOwn_ElseTheProjects_ElseNothing()
    {
        var number = FrameFields.Find(FrameFields.DocumentNumber)!;
        var document = Project(revisions: new Revision("B", new DateTimeOffset(2026, 12, 19, 0, 0, 0, TimeSpan.Zero), "An", "x"));

        Assert.Equal("P-1", FrameFields.ValueOf(document, Page(), number));
        Assert.Equal("P-1", FrameFields.ValueOf(document, Page((number.Key, " ")), number)); // a blank value is none
        Assert.Equal("D-9", FrameFields.ValueOf(document, Page((number.Key, "D-9")), number));
        Assert.Equal("0001", FrameFields.ValueOf(document, Page(), Serial));
        Assert.Equal("B", FrameFields.ValueOf(document, Page(), FrameFields.Find(FrameFields.Revision)!));
        Assert.Equal("2026-12-19", FrameFields.ValueOf(document, Page(), FrameFields.Find(FrameFields.DateOfIssue)!));
        Assert.Equal(string.Empty, FrameFields.ValueOf(Project(), Page(), FrameFields.Find(FrameFields.DateOfIssue)!));
    }

    [Fact]
    public void WritingAPageValue_ReplacesTheOldKey_AndAnEmptyOneGoesBackToTheProject()
    {
        var drawn = FrameFields.Find(FrameFields.CreatedBy)!;
        var page = Page(("DrawnBy", "Binh"));
        Assert.Equal("Binh", FrameFields.PageValue(page, drawn));

        page = FrameFields.WithPageValue(page, drawn, " Chi ");
        Assert.Equal([new KeyValuePair<string, string>(FrameFields.CreatedBy, "Chi")], page.TitleBlock);

        page = FrameFields.WithPageValue(page, drawn, "");
        Assert.Empty(page.TitleBlock);
        Assert.Equal("An", FrameFields.ValueOf(Project(), page, drawn));
        Assert.Equal("Valve", FrameFields.WithPageValue(page, FrameFields.Find(FrameFields.Title)!, "Valve").Title);
    }

    [Theory]
    [InlineData("Serial", true)]
    [InlineData("serial no", false)]
    [InlineData("a|b", false)]
    [InlineData("revision", false)] // dcad's own
    public void AnOwnFieldsKey_StandsInAnExpression_AndIsNotDcads(string key, bool good)
    {
        Assert.Equal(good, FrameValidator.IsOwnFieldKey(key));
        var errors = FrameValidator.Validate(Block("x") with { OwnFields = [new FrameField { Key = key }] });
        Assert.Equal(good, errors.Count == 0);
        Assert.NotEmpty(FrameValidator.Validate(Block("x") with { OwnFields = [Serial, Serial] }));
    }
}
