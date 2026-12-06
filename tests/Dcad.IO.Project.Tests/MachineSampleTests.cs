// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Validation;
using Dcad.IO.Project.Library;

namespace Dcad.IO.Project.Tests;

/// <summary>The S2c trial drawing (24 V machine, reference parts): valid alone, committed as golden files, reopens unchanged.</summary>
public sealed class MachineSampleTests
{
    private static readonly LibraryStore Bundled = LibraryStore.Load(Repo.Libraries);

    [Fact]
    public void Sample_IsValid_WithoutAnyLibrary()
    {
        var doc = MachineSample.Build(Bundled);

        Assert.Empty(DocumentValidator.Validate(doc, InMemoryPartCatalog.Empty));
        Assert.Equal(4, doc.Sheets.Count);
        Assert.Equal(23, doc.Devices.Count);
        Assert.Contains(doc.Sheets.Values.SelectMany(s => s.Symbols.Values), s => s.Function == "hs1"); // ECU channels are functions of the part (owner, 2026-12-06)
    }

    [Fact]
    public void Sample_MatchesTheCommittedFiles()
    {
        var files = ProjectFormat.Serialize(MachineSample.Build(Bundled));
        if (Repo.UpdateGolden)
        {
            Repo.WriteTree(Repo.MachineSample, files);
        }

        var committed = Repo.ReadCommittedTree(Repo.MachineSample);

        Assert.Equal(files.Keys.Order(StringComparer.Ordinal), committed.Keys.Order(StringComparer.Ordinal));
        Assert.All(files, f => Assert.True(f.Value.AsSpan().SequenceEqual(committed[f.Key]), $"{f.Key} differs; rerun with DCAD_UPDATE_GOLDEN=1 if the change is intended."));
    }

    [Fact]
    public void CommittedSample_LoadsWithoutLibraries_AndWithoutErrors()
    {
        var result = ProjectStorage.Load(Repo.MachineSample);

        Assert.DoesNotContain(result.Issues, i => i.Severity != ProjectIssueSeverity.Info);
        Assert.Equal(MachineSample.Build(Bundled), result.Document);
    }
}
