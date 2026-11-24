// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using System.Text.Json.Nodes;
using Dcad.Core.Model;
using Dcad.IO.Project.Library;

namespace Dcad.IO.Project.Tests;

/// <summary>CR-35: what was written while a plot frame was a page template is still read - once, into the new form - and a kind this dcad does not know is a format error.</summary>
public sealed class LegacyPlotFrameTests
{
    private static JsonObject Flat(string id, string paper, double width, double height, int columns, int rows, bool? hasTitleBlock = null) => new()
    {
        ["id"] = id,
        ["paper"] = paper,
        ["widthMm"] = width,
        ["heightMm"] = height,
        ["zoneColumns"] = columns,
        ["zoneRows"] = rows,
        ["hasTitleBlock"] = hasTitleBlock is null ? null : JsonValue.Create(hasTitleBlock.Value),
        ["titleBlockFields"] = new JsonArray("LegalOwner"),
    };

    [Fact]
    public void AProjectOfTheTemplateTime_IsReadAsPageFormatsAndTheStandardBlock()
    {
        var files = ProjectFormat.Serialize(Files.Minimal()).ToDictionary();
        var project = JsonNode.Parse(files["project.json"])!.AsObject();
        project.Remove("plotFrames");
        project["sheetTemplates"] = new JsonArray(Flat("A3-landscape", "A3", 420, 297, 8, 6), Flat("plain", "A4", 297, 210, 6, 4, hasTitleBlock: false));
        var settings = (project["settings"] ??= new JsonObject()).AsObject();
        settings["defaultSheetTemplateId"] = "A3-landscape";
        settings.Remove("defaultPlotFrameId");
        files["project.json"] = Encoding.UTF8.GetBytes(project.ToJsonString());

        var loaded = ProjectFormat.Deserialize(files);

        var a3 = loaded.Document.PlotFrames["A3-landscape"];
        Assert.Equal(("A3", 420.0, 297.0, 8, 6), (a3.Format.Paper, a3.Format.WidthMm, a3.Format.HeightMm, a3.Format.Grid.Columns, a3.Format.Grid.Rows));
        Assert.Equal([StandardTitleBlock.Id], a3.TitleBlocks.Select(p => p.Block.Id));
        Assert.Empty(loaded.Document.PlotFrames["plain"].TitleBlocks);
        Assert.Equal("A3-landscape", loaded.Document.Settings.DefaultPlotFrameId);
    }

    [Fact]
    public void ALibraryOfTheTemplateTime_IsStillRead_AndTheFileIsReportedAsMisplaced()
    {
        using var temp = new TempFolder();
        var root = Path.Combine(temp.Path, "lib");
        LibraryFolder.Create(root, "acme.lib", "lib", "test");
        Directory.CreateDirectory(Path.Combine(root, "templates", "acme"));
        var old = new JsonObject { ["formatVersion"] = 1, ["template"] = Flat("acme/old", "A3", 420, 297, 8, 6) };
        File.WriteAllText(Path.Combine(root, "templates", "acme", "old.json"), old.ToJsonString());

        var store = LibraryStore.Load([root]);

        var frame = Assert.Single(store.PlotFrames);
        Assert.Equal(("acme/old", 8), (frame.Id, frame.Format.Grid.Columns));
        Assert.Equal([StandardTitleBlock.Id], frame.TitleBlocks.Select(p => p.Block.Id));
        Assert.Contains(store.Issues, i => i.Code == "FRAME_PATH_MISMATCH");
    }

    [Fact]
    public void AnElementOfAKindThisDcadDoesNotKnow_IsAFormatError_NotACrash()
    {
        var files = ProjectFormat.Serialize(Files.Minimal()).ToDictionary();
        var project = JsonNode.Parse(files["project.json"])!.AsObject();
        project["plotFrames"]!.AsArray()[0]!.AsObject()["elements"] = new JsonArray(new JsonObject { ["kind"] = "ellipse", ["id"] = "e" });
        files["project.json"] = Encoding.UTF8.GetBytes(project.ToJsonString());

        Assert.Throws<ProjectFormatException>(() => ProjectFormat.Deserialize(files));
    }
}
