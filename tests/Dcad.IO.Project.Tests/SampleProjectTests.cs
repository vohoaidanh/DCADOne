// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Validation;
using Dcad.IO.Project.Library;

namespace Dcad.IO.Project.Tests;

/// <summary>M2-T6/T7: the sample is built by commands, committed as golden files, and opens without any library.</summary>
public sealed class SampleProjectTests
{
    private static readonly LibraryStore Bundled = LibraryStore.Load(Repo.Libraries);

    [Fact]
    public void Sample_IsValid_WithoutAnyLibrary()
    {
        var doc = HeadlampSample.Build(Bundled);

        Assert.Empty(DocumentValidator.Validate(doc, InMemoryPartCatalog.Empty));
        Assert.Equal(14, doc.Wires.Count);
        Assert.Equal(2, doc.Sheets.Count);
        Assert.Equal(2, doc.Harnesses.Count);
    }

    [Fact]
    public void Sample_MatchesTheCommittedFiles()
    {
        var files = ProjectFormat.Serialize(HeadlampSample.Build(Bundled));
        if (Repo.UpdateGolden)
        {
            Repo.WriteTree(Repo.HeadlampSample, files);
        }

        var committed = Repo.ReadCommittedTree(Repo.HeadlampSample);

        Assert.Equal(files.Keys.Order(StringComparer.Ordinal), committed.Keys.Order(StringComparer.Ordinal));
        Assert.All(files, f => Assert.True(f.Value.AsSpan().SequenceEqual(committed[f.Key]), $"{f.Key} differs; rerun with DCAD_UPDATE_GOLDEN=1 if the change is intended."));
    }

    [Fact]
    public void CommittedSample_LoadsWithoutLibraries_AndWithoutErrors()
    {
        var result = ProjectStorage.Load(Repo.HeadlampSample);

        Assert.DoesNotContain(result.Issues, i => i.Severity != ProjectIssueSeverity.Info);
        Assert.Equal(HeadlampSample.Build(Bundled), result.Document);
    }

    [Fact]
    public void EmbeddedParts_RecordTheirLibraryAndRevision()
    {
        var doc = HeadlampSample.Build(Bundled);

        var lamp = doc.LocalParts[PartId.Parse("generic/lamp-h7-12v-55w")];

        Assert.Equal("dcad.test", lamp.SourceLibrary); // the test parts (ADR 0023 P3)
        Assert.Equal(1, lamp.Revision);
        Assert.Contains(PartId.Parse("generic/housing-2way-f"), doc.LocalParts.Keys);
        Assert.Contains(PartId.Parse("generic/flry-b-0.5"), doc.LocalParts.Keys);
        Assert.DoesNotContain(BuiltInParts.Splice, doc.LocalParts.Keys);
        Assert.Contains("\"sourceLibrary\": \"dcad.test\"", ProjectFormat.Serialize(doc).Text("parts/generic/lamp-h7-12v-55w.json"), StringComparison.Ordinal);
    }
}
