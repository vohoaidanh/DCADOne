// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Model;

namespace Dcad.IO.Project.Tests;

/// <summary>M2-T1/T2: random documents survive save → load unchanged, and saving is byte-for-byte deterministic.</summary>
public sealed class RoundTripTests
{
    public static TheoryData<int> Seeds => new(Enumerable.Range(1, 60));

    [Theory]
    [MemberData(nameof(Seeds))]
    public void RandomDocument_RoundTripsExactly(int seed)
    {
        var document = RandomDocuments.Create(seed);

        var files = ProjectFormat.Serialize(document);
        var loaded = ProjectFormat.Deserialize(files).Document;

        AssertSameDocument(document, loaded);
        Assert.Equal(files, ProjectFormat.Serialize(loaded));
    }

    [Fact]
    public void Serialize_IsDeterministic()
    {
        var first = ProjectFormat.Serialize(RandomDocuments.Create(7));
        var second = ProjectFormat.Serialize(RandomDocuments.Create(7));

        Assert.Equal(first.Keys, second.Keys);
        Assert.All(first, f => Assert.Equal(f.Value, second[f.Key]));
    }

    [Fact]
    public void NewProject_RoundTrips()
    {
        var document = Files.Minimal();

        Assert.Equal(document, ProjectFormat.Deserialize(ProjectFormat.Serialize(document)).Document);
    }

    /// <summary>Compares part by part first so a failure names the area that differs.</summary>
    private static void AssertSameDocument(ProjectDocument expected, ProjectDocument actual)
    {
        Assert.Equal(expected.Meta, actual.Meta);
        Assert.Equal(expected.Settings, actual.Settings);
        Assert.Equal(expected.Locations, actual.Locations);
        Assert.Equal(expected.ColorTable, actual.ColorTable);
        Assert.Equal(expected.SheetTemplates, actual.SheetTemplates);
        Assert.Equal(expected.Options, actual.Options);
        Assert.Equal(expected.Configurations, actual.Configurations);
        Assert.Equal(expected.Revisions, actual.Revisions);
        Assert.Equal(expected.Devices, actual.Devices);
        Assert.Equal(expected.Wires, actual.Wires);
        Assert.Equal(expected.Cables, actual.Cables);
        Assert.Equal(expected.Networks, actual.Networks);
        Assert.Equal(expected.Sheets, actual.Sheets);
        Assert.Equal(expected.Harnesses, actual.Harnesses);
        Assert.Equal(expected.Topologies, actual.Topologies);
        Assert.Equal(expected.LocalParts, actual.LocalParts);
        Assert.Equal(expected.ExtFiles, actual.ExtFiles);
        Assert.Equal(expected, actual);
    }
}
