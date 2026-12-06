// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using System.Text.Json.Nodes;
using Dcad.Core.Collections;

namespace Dcad.IO.Project.Tests;

/// <summary>M2-T9 / ADR 0013: data of plugins that are not installed is loaded, kept and written back without loss.</summary>
public sealed class ExtensionDataTests
{
    private const string Rails = "{\n  \"schemaVersion\": 3,\n  \"rails\": [ { \"id\": \"r1\", \"lengthMm\": 0.123456789, \"tags\": [\"Đ\", null] } ]\n}\n";

    [Fact]
    public void DcadsOwnUiData_IsKept_ButReportedAsNoPlugin()
    {
        using var temp = new TempFolder();
        new ProjectStorage().Save(temp.Project, Files.Minimal());
        var devices = JsonNode.Parse(File.ReadAllText(temp.File("devices.json")))!;
        devices["devices"]!.AsArray().Add(new JsonObject
        {
            ["id"] = "0192f7c4-0001-7000-8000-000000000099",
            ["tag"] = "PANEL1",
            ["parts"] = new JsonArray(new JsonObject { ["part"] = "dcad/generic-device" }),
            ["ext"] = new JsonObject { ["dcad.ui.text.tag"] = new JsonObject { ["x"] = 1, ["y"] = 2 } },
        });
        File.WriteAllText(temp.File("devices.json"), devices.ToJsonString());

        var loaded = ProjectStorage.Load(temp.Project);

        Assert.Empty(loaded.ExtensionPluginIds);
        Assert.DoesNotContain(loaded.Issues, i => i.Code == "EXT_PLUGIN_DATA");
        Assert.Contains(loaded.Document.Devices.Values, d => d.Ext.ContainsKey("dcad.ui.text.tag"));
    }

    [Fact]
    public void UnknownPluginData_SurvivesLoadAndSave()
    {
        using var temp = new TempFolder();
        var storage = new ProjectStorage();
        storage.Save(temp.Project, Files.Minimal());
        var devices = JsonNode.Parse(File.ReadAllText(temp.File("devices.json")))!;
        devices["devices"]!.AsArray().Add(new JsonObject
        {
            ["id"] = "0192f7c4-0001-7000-8000-000000000099",
            ["tag"] = "PANEL1",
            ["parts"] = new JsonArray(new JsonObject { ["part"] = "dcad/generic-device" }),
            ["ext"] = new JsonObject { ["acme.panel.mounting"] = new JsonObject { ["schemaVersion"] = 1, ["rail"] = "r1", ["xMm"] = 12.123456789 } },
        });
        File.WriteAllText(temp.File("devices.json"), devices.ToJsonString());
        Directory.CreateDirectory(temp.File("ext", "acme.panel"));
        File.WriteAllText(temp.File("ext", "acme.panel", "rails.json"), Rails);
        File.WriteAllText(temp.File("ext", "acme.panel", "drawing.bin"), "binary");

        var loaded = ProjectStorage.Load(temp.Project);
        storage.Save(temp.Project, loaded.Document);
        var reloaded = ProjectStorage.Load(temp.Project);
        var afterFirstSave = Repo.ReadTree(temp.Project);
        storage.Save(temp.Project, reloaded.Document);

        Assert.Equal(["acme.panel"], loaded.ExtensionPluginIds);
        Assert.Equal(["acme.panel"], loaded.MissingPlugins([]));
        Assert.Empty(loaded.MissingPlugins(["acme.panel"]));
        Assert.Contains(loaded.Issues, i => i.Code == "EXT_PLUGIN_DATA" && i.Subject == "acme.panel");
        Assert.Contains(loaded.Issues, i => i.Code == "FILE_IGNORED" && i.Subject == "ext/acme.panel/drawing.bin");
        Assert.Equal(loaded.Document, reloaded.Document);
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(Rails), JsonNode.Parse(File.ReadAllText(temp.File("ext", "acme.panel", "rails.json")))));
        Assert.Contains("12.123456789", File.ReadAllText(temp.File("devices.json")), StringComparison.Ordinal);
        Assert.Equal("binary", File.ReadAllText(temp.File("ext", "acme.panel", "drawing.bin")));
        Assert.All(Repo.ReadTree(temp.Project), f => Assert.Equal(afterFirstSave[f.Key], f.Value));
    }

    [Fact]
    public void PluginFiles_MayHoldAnyJsonValue()
    {
        var files = Files.Minimal().With("ext/acme/value.json", "null");
        files["ext/acme/list.json"] = Encoding.UTF8.GetBytes("[1, 2]");

        var doc = ProjectFormat.Deserialize(files).Document;

        Assert.Equal("null", doc.ExtFiles["acme/value.json"]);
        Assert.Equal("[1,2]", doc.ExtFiles["acme/list.json"]);
        Assert.Equal("[\n  1,\n  2\n]\n", ProjectFormat.Serialize(doc).Text("ext/acme/list.json"));
        Assert.Equal(ValueDictionary<string, string>.Empty, ProjectFormat.Deserialize(ProjectFormat.Serialize(Files.Minimal())).Document.ExtFiles);
    }
}
