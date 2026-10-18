// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using System.Text.Json.Nodes;
using Dcad.IO.Project.Migrations;

namespace Dcad.IO.Project.Tests;

/// <summary>M2-T4: older files are upgraded in memory; newer files are refused as a whole.</summary>
public sealed class MigrationTests
{
    private static readonly MigrationRunner Runner = new([new V0ToV1()], 1);

    [Fact]
    public void OlderProject_IsMigratedInMemory_AndReported()
    {
        var result = ProjectFormat.Deserialize(V0Project(), new ProjectReadOptions { Migrations = Runner });

        Assert.Equal("Old", result.Document.Meta.Name);
        Assert.Equal(0, result.OriginalFormatVersion);
        Assert.Contains(result.Issues, i => i.Code == "PROJECT_MIGRATED");
        Assert.StartsWith("{\n  \"formatVersion\": 1,", ProjectFormat.Serialize(result.Document).Text(ProjectLayout.ProjectFile), StringComparison.Ordinal);
    }

    [Fact]
    public void ErrorsAfterMigration_StillNameTheFile()
    {
        var files = V0Project();
        files[ProjectLayout.DevicesFile] = Encoding.UTF8.GetBytes("{\"formatVersion\":0,\"devices\":[{}]}");

        var error = Assert.Throws<ProjectFormatException>(() => ProjectFormat.Deserialize(files, new ProjectReadOptions { Migrations = Runner }));

        Assert.Equal(ProjectLayout.DevicesFile, error.File);
    }

    [Fact]
    public void NewerProject_IsRefused()
    {
        var files = new Dictionary<string, byte[]> { [ProjectLayout.ProjectFile] = Encoding.UTF8.GetBytes("{\"formatVersion\":2,\"meta\":{}}") };

        var error = Assert.Throws<ProjectVersionException>(() => ProjectFormat.Deserialize(files));

        Assert.Equal(2, error.FileVersion);
        Assert.Equal(1, error.SupportedVersion);
        Assert.Contains("newer dcad", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void MixedVersions_AreRefused()
    {
        var files = Files.Minimal().With(ProjectLayout.DevicesFile, "{\"formatVersion\":0,\"devices\":[]}");

        var error = Assert.Throws<ProjectFormatException>(() => ProjectFormat.Deserialize(files));

        Assert.Equal(ProjectLayout.DevicesFile, error.File);
        Assert.Contains("differs", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("{\"devices\":[]}")]
    [InlineData("{\"formatVersion\":\"1\",\"devices\":[]}")]
    [InlineData("{\"formatVersion\":1.5,\"devices\":[]}")]
    [InlineData("[1]")]
    public void MissingOrInvalidVersion_IsRefused(string devices)
    {
        var error = Assert.Throws<ProjectFormatException>(() => ProjectFormat.Deserialize(Files.Minimal().With(ProjectLayout.DevicesFile, devices)));

        Assert.Equal(ProjectLayout.DevicesFile, error.File);
    }

    [Fact]
    public void MissingMigrationStep_IsReported()
    {
        var error = Assert.Throws<ProjectFormatException>(() => ProjectFormat.Deserialize(V0Project()));

        Assert.Contains("No migration from format version 0", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Runner_RejectsBadMigrationSets()
    {
        Assert.Throws<ArgumentException>(() => new MigrationRunner([new V0ToV1(), new V0ToV1()], 1));
        Assert.Throws<ArgumentException>(() => new MigrationRunner([new Backwards()], 1));
        Assert.Throws<ArgumentNullException>(() => new MigrationRunner(null!, 1));
        Assert.Equal(1, Runner.Migrate(new Dictionary<string, JsonNode>()));
        Assert.Empty(ProjectMigrations.All);
    }

    private static Dictionary<string, byte[]> V0Project() => new()
    {
        [ProjectLayout.ProjectFile] = Encoding.UTF8.GetBytes("{\"formatVersion\":0,\"title\":\"Old\"}"),
        [ProjectLayout.DevicesFile] = Encoding.UTF8.GetBytes("{\"formatVersion\":0,\"devices\":[]}"),
    };

    /// <summary>Fake format 0: the project name was stored as "title" at the root.</summary>
    private sealed class V0ToV1 : IMigration
    {
        public int FromVersion => 0;

        public int ToVersion => 1;

        public void Apply(IDictionary<string, JsonNode> files)
        {
            var project = files[ProjectLayout.ProjectFile].AsObject();
            var title = project["title"]!.GetValue<string>();
            project.Remove("title");
            project["meta"] = new JsonObject { ["name"] = title, ["createdAt"] = "2026-10-18T00:00:00Z" };
        }
    }

    private sealed class Backwards : IMigration
    {
        public int FromVersion => 2;

        public int ToVersion => 1;

        public void Apply(IDictionary<string, JsonNode> files)
        {
        }
    }
}
