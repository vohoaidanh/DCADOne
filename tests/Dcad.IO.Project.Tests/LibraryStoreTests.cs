// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.Text;
using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Core.Model;
using Dcad.IO.Project.Library;

namespace Dcad.IO.Project.Tests;

/// <summary>M2-T5: libraries load in priority order; problems are reported, never fatal.</summary>
public sealed class LibraryStoreTests
{
    private static readonly PartId Fuse = PartId.Parse("generic/fuse-ato-10a");

    [Fact]
    public void TheTestParts_LoadCleanly_WithTheBundledLibrary_AndEveryPartIsComplete()
    {
        var store = LibraryStore.Load(Repo.Libraries);

        Assert.Empty(store.Issues);
        Assert.Equal(["dcad.test", "dcad.base"], store.Libraries.Select(l => l.Id));
        var testParts = store.Parts.Where(p => p.SourceLibrary == "dcad.test").ToList();
        Assert.True(testParts.Count >= 20);
        Assert.All(testParts, p =>
        {
            var report = PartValidator.Validate(p);
            Assert.Equal(report.Completeness, p.Completeness);

            // A generic part with a connector port names no housing: it is partial for that reason alone (SF-08).
            var onlyMatingMissing = p.Manufacturer == "Generic" && report.Missing.All(m => m.StartsWith("mating part for port", StringComparison.Ordinal));
            Assert.True(report.Completeness == Completeness.Complete || onlyMatingMissing, $"{p.Id} is {report.Completeness}: {string.Join(", ", report.Missing)}");
        });
    }

    [Fact]
    public void BundledSymbolFiles_AreInCanonicalForm() =>
        AssertCanonical(Path.Combine(Repo.Library, "symbols"), (bytes, file) => SymbolFile.Write(SymbolFile.Read(bytes, file)));

    [Fact]
    public void TestPartFiles_AreInCanonicalForm() =>
        AssertCanonical(Path.Combine(Repo.TestLibrary, "parts"), (bytes, file) => PartFile.Write(PartFile.Read(bytes, file)));

    private static void AssertCanonical(string folder, Func<byte[], string, byte[]> rewrite)
    {
        foreach (var file in Directory.EnumerateFiles(folder, "*.json", SearchOption.AllDirectories))
        {
            var bytes = File.ReadAllBytes(file);
            var canonical = rewrite(bytes, file);
            if (Repo.UpdateGolden)
            {
                File.WriteAllBytes(file, canonical);
                bytes = canonical;
            }

            Assert.True(bytes.AsSpan().SequenceEqual(canonical), $"{file} is not canonical; rerun with DCAD_UPDATE_GOLDEN=1.");
        }
    }

    [Fact]
    public void HigherPriorityLibrary_Wins_AndDifferentCopiesAreReported()
    {
        using var temp = new TempFolder();
        var user = Library(temp, "user", "com.example.user");
        WritePart(user, BundledFuse() with { Description = "Our fuse" });

        var store = LibraryStore.Load([user, .. Repo.Libraries]);

        Assert.True(store.TryGetPart(Fuse, out var part));
        Assert.Equal("Our fuse", part.Description);
        Assert.Equal("com.example.user", part.SourceLibrary);
        Assert.Contains(store.Issues, i => i.Code == "PART_SHADOWED");
    }

    [Fact]
    public void IdenticalCopies_AreNotReported()
    {
        using var temp = new TempFolder();
        var user = Library(temp, "user", "com.example.user");
        WritePart(user, BundledFuse());

        Assert.Empty(LibraryStore.Load([user, .. Repo.Libraries]).Issues);
    }

    [Fact]
    public void ProjectCopy_WinsOverEveryLibrary()
    {
        var library = LibraryStore.Load(Repo.Libraries);
        var local = BundledFuse() with { Description = "project copy" };
        var doc = Files.Minimal() with { LocalParts = Files.Minimal().LocalParts.Add(Fuse, local) };

        Assert.True(PartResolver.TryResolve(doc, library, Fuse, out var resolved));
        Assert.Equal("project copy", resolved.Description);
    }

    [Fact]
    public void BadFilesAndLibraries_AreReportedAndSkipped()
    {
        using var temp = new TempFolder();
        var lib = Library(temp, "lib", "com.example.lib");
        var good = BundledFuse() with { Functions = [] }; // this library has no symbols; the test is about files
        Write(lib, "parts/generic/fuse-ato-10a.json", PartFile.Write(good));
        Write(lib, "parts/generic/fuse-ato-10b.json", PartFile.Write(good));
        Write(lib, "parts/generic/broken.json", "{"u8.ToArray());
        Write(lib, "parts/generic/newer.json", Encoding.UTF8.GetBytes("{\"formatVersion\":9}"));
        Write(lib, "parts/generic/invalid.json", PartFile.Write(good with { Id = PartId.Parse("generic/invalid"), Mpn = " " }));
        Write(lib, "parts/generic/misplaced.json", PartFile.Write(good with { Id = PartId.Parse("generic/elsewhere") }));
        Write(lib, "parts/readme.txt", "x"u8.ToArray());
        var noManifest = Path.Combine(temp.Path, "empty");
        Directory.CreateDirectory(noManifest);
        var badManifest = Path.Combine(temp.Path, "bad");
        Write(badManifest, "library.json", "{\"formatVersion\":1}"u8.ToArray());
        var duplicate = Library(temp, "dup", "com.example.lib");

        var store = LibraryStore.Load([lib, noManifest, badManifest, duplicate]);

        Assert.Equal(
            ["FILE_IGNORED", "LIBRARY_DUPLICATE", "LIBRARY_MANIFEST_INVALID", "LIBRARY_MANIFEST_MISSING", "PART_DUPLICATE", "PART_INVALID", "PART_INVALID", "PART_INVALID", "PART_PATH_MISMATCH", "PART_PATH_MISMATCH"],
            store.Issues.Select(i => i.Code).Order(StringComparer.Ordinal));
        Assert.True(store.TryGetPart(Fuse, out _));
        Assert.True(store.TryGetPart(PartId.Parse("generic/elsewhere"), out _));
        Assert.All(store.Issues, i => Assert.StartsWith(i.Code, i.ToString(), StringComparison.Ordinal));
    }

    [Fact]
    public void MissingPartsFolder_IsFine()
    {
        using var temp = new TempFolder();

        var store = LibraryStore.Load([Library(temp, "lib", "com.example.lib")]);

        Assert.Empty(store.Parts);
        Assert.Empty(store.Issues);
    }

    [Fact]
    public void PartFile_ReportsFileAndPath()
    {
        var error = Assert.Throws<ProjectFormatException>(() => PartFile.Read("{\"formatVersion\":1,\"id\":\"a/b\"}"u8.ToArray(), "parts/a/b.json"));

        Assert.Equal("parts/a/b.json", error.File);
        Assert.Throws<ArgumentNullException>(() => PartFile.Write(null!));
        Assert.Throws<ArgumentNullException>(() => LibraryStore.Load(null!));
    }

    [Fact]
    public void TheBundledLibrary_DefinesThePe09Attributes()
    {
        var defs = LibraryStore.Load([Repo.Library]).AttributeDefs;

        var rating = Assert.Single(defs, d => d.Key == "rating");
        Assert.Equal((AttributeKind.Number, "current", true), (rating.Kind, rating.Quantity, rating.Required));
        Assert.Equal("Điện áp cuộn", defs.Single(d => d.Key == "coilVoltage").NameIn("vi"));
        Assert.Equal(21, defs.Count);
        var blocks = LibraryStore.Load([Repo.Library]).FunctionTypes;
        Assert.Contains("rating", blocks.Single(b => b.Id == FunctionTypeId.Parse("dcad/fuse")).Properties);
        Assert.All(blocks.SelectMany(b => b.Properties), key => Assert.Contains(defs, d => d.Key == key));
    }

    [Fact]
    public void AttributeDefinitions_MergeByKey_TheHigherLibraryWins_AndABadFileIsReported()
    {
        using var temp = new TempFolder();
        var user = Library(temp, "user", "user.lib");
        var bad = Library(temp, "bad", "bad.lib");
        Write(user, ProjectLayout.AttributeDefsFile, Encoding.UTF8.GetBytes(
            "{\"formatVersion\":1,\"properties\":[{\"key\":\"rating\",\"type\":\"number\",\"quantity\":\"current\",\"required\":false}," +
            "{\"key\":\"mounting\",\"type\":\"choice\",\"choices\":[\"socket\",\"pcb\"]}]}"));
        Write(bad, ProjectLayout.AttributeDefsFile, Encoding.UTF8.GetBytes("{\"formatVersion\":1,\"properties\":[{\"key\":\"x\",\"type\":\"colour\"}]}"));

        var store = LibraryStore.Load([user, bad, Repo.Library]);

        Assert.False(store.AttributeDefs.Single(d => d.Key == "rating").Required); // the user library's
        Assert.Equal(["socket", "pcb"], store.AttributeDefs.Single(d => d.Key == "mounting").Choices);
        Assert.Contains(store.Issues, i => i.Code == "ATTRIBUTE_DEFS_INVALID");
        Assert.Contains(store.AttributeDefs, d => d.Key == "coilVoltage");
    }

    private static Part BundledFuse() => LibraryStore.Load(Repo.Libraries).Parts.Single(p => p.Id == Fuse) with { SourceLibrary = null };

    private static string Library(TempFolder temp, string name, string id)
    {
        var root = Path.Combine(temp.Path, name);
        Write(root, "library.json", Encoding.UTF8.GetBytes($"{{\"formatVersion\":1,\"id\":\"{id}\",\"name\":\"{name}\"}}"));
        return root;
    }

    private static void WritePart(string root, Part part) => Write(root, ProjectLayout.PartPath(part.Id), PartFile.Write(part));

    private static void Write(string root, string relative, byte[] bytes)
    {
        var path = Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, bytes);
    }
}
