// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Diagnostics;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.Modules.Library.Catalog;

namespace Dcad.Modules.Library.Tests;

/// <summary>D-67, LB-01, LB-05: the index, the search and the tree - plain C#, no view.</summary>
public sealed class LibraryCatalogTests
{
    private static LibraryIndex Index(ProjectDocument? project = null) => LibraryIndex.Build(Samples.Service(), project);

    [Fact]
    public void TheIndex_ListsEveryCopy_AndMarksTheHiddenOnes()
    {
        var index = Index();

        var fuse = index.Parts.Where(p => p.Id == "generic/fuse-10a").ToList();
        Assert.Equal(["acme", "dcad.base"], fuse.Select(p => p.SourceId));
        Assert.Null(fuse[0].HiddenBy);
        Assert.Equal("acme", fuse[1].HiddenBy);
        Assert.DoesNotContain(index.Parts, p => p.SourceId == LibraryIndex.BuiltInId); // ADR 0023 §3: no built-in parts
        Assert.DoesNotContain(index.Sources, s => s.Id == LibraryIndex.ProjectId); // no project open
    }

    [Fact]
    public void TheProjectsCopy_WinsOverTheLibrarys()
    {
        var lamp = Samples.Part("generic/lamp-h7", "lamp-h7", "Generic", ProductGroupId.Lamp, 2, "Project copy");
        var project = ProjectDocument.Create("p", DateTimeOffset.UnixEpoch) with
        {
            LocalParts = ValueDictionary.Create([new KeyValuePair<PartId, Part>(lamp.Id, lamp)]),
        };

        var index = Index(project);

        Assert.Equal("P", index.Sources[0].Badge);
        var copies = index.Parts.Where(p => p.Id == "generic/lamp-h7").ToList();
        Assert.Equal(LibraryIndex.ProjectId, copies.Single(p => !p.IsShadowed).SourceId);
        Assert.Equal(LibraryIndex.ProjectId, copies.Single(p => p.SourceId == "dcad.base").HiddenBy);
    }

    [Fact]
    public void Search_EveryTermMustMatch_AndKeysMatchOneField()
    {
        var index = Index();
        string[] Find(string text) => [.. index.Parts.Where(p => !p.IsShadowed && LibraryQuery.Parse(text).Matches(p, index)).Select(p => p.Id)];

        Assert.Equal(["acme/relay-xyz"], Find("relay 12"));
        Assert.Contains("generic/lamp-h7", Find("status:partial")); // D-100 chips
        Assert.DoesNotContain("acme/relay-xyz", Find("is:attention"));
        Assert.Contains("generic/lamp-h7", Find("is:attention"));
        Assert.Equal(["acme/relay-xyz"], Find("cat:relay"));
        Assert.Contains("generic/fuse-10a", Find("maker:generic"));
        Assert.Equal(["acme/relay-xyz"], Find("pins:>=5 source:acme"));
        Assert.Equal(["user/horn"], Find("source:my"));
        Assert.Empty(Find("pins:abc"));
        Assert.Equal(index.Parts.Count(p => !p.IsShadowed), Find("  ").Length);
    }

    [Fact]
    public void TheLibraries_AreListedApartFromTheGroupsOfTheOneChosen()
    {
        var index = Index();

        var libraries = LibraryTree.Libraries(index, EntryKind.Part);

        Assert.Equal([LibraryStrings.AllLibraries, "ACME vehicle", "My library", "dcad base"], libraries.Select(n => n.Label)); // the built-in source holds no part
        Assert.Equal(index.Parts.Count(p => !p.IsShadowed), libraries[0].Count);
        Assert.Equal(2, libraries[1].Count);
        Assert.Equal(2, libraries.Single(n => n.Scope.SourceId == "dcad.base").Count); // the lamp and the hidden fuse

        var acme = LibraryTree.Groups(index, EntryKind.Part, "acme");
        Assert.Equal((LibraryStrings.AllParts, 2), (acme[0].Label, acme[0].Count));
        Assert.Equal(2, acme.Count - 1); // fuse, relay
        Assert.Equal(libraries[0].Count, LibraryTree.Groups(index, EntryKind.Part, null)[0].Count);
    }

    [Fact]
    public void Search_TenThousandParts_WithinTheBudget()
    {
        var parts = Enumerable.Range(0, 10_000).Select(i => Samples.Part(
            $"bench/part-{i}", $"P{i}", i % 3 == 0 ? "ACME" : "Generic", i % 2 == 0 ? ProductGroupId.Relay : ProductGroupId.Fuse, 2 + (i % 12),
            $"Part number {i} 12 V"));
        var service = new FakeLibraryService(FakeLibraryService.Bundled()) { Catalog = new InMemoryPartCatalog(parts) };
        var index = LibraryIndex.Build(service, null);
        var query = LibraryQuery.Parse("relay 12 maker:acme pins:>=5");
        var best = TimeSpan.MaxValue;
        for (var run = 0; run < 5; run++)
        {
            var clock = Stopwatch.StartNew();
            _ = index.Parts.Count(p => query.Matches(p, index));
            best = clock.Elapsed < best ? clock.Elapsed : best;
        }

        Assert.True(best < TimeSpan.FromMilliseconds(50), $"best of 5: {best.TotalMilliseconds} ms (LB-05 budget 50 ms)");
    }
}
