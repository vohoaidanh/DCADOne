// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using System.IO.Compression;
using System.Text;
using Dcad.IO.Project.Library;

namespace Dcad.IO.Project.Tests;

/// <summary>S6 d (LB-32, LB-33, 14 §4): a package round trip, and every bad package refused with nothing written.</summary>
public sealed class LibraryPackageTests
{
    private const string Manifest = "{\"formatVersion\":1,\"id\":\"acme.pack\",\"name\":\"Pack\"}";

    private static MemoryStream Zip(params (string Path, string Text)[] entries)
    {
        var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (path, text) in entries)
            {
                using var entry = zip.CreateEntry(path).Open();
                entry.Write(Encoding.UTF8.GetBytes(text));
            }
        }

        stream.Position = 0;
        return stream;
    }

    [Fact]
    public void ExportThenImport_GivesTheSamePartsAndSymbols()
    {
        var bundled = LibraryStore.Load(Repo.Libraries);
        using var package = new MemoryStream();
        LibraryPackage.Export(package, "acme.pack", "Pack", "1.2.0", bundled.Parts, bundled.Symbols,
            File.ReadAllBytes(Path.Combine(Repo.Library, ProjectLayout.AttributeDefsFile)), vocabulary: LibraryPackage.VocabularyOf(Repo.Library));
        package.Position = 0;

        var info = LibraryPackage.Inspect(package);
        Assert.Equal(("acme.pack", "Pack", "1.2.0", bundled.Parts.Count(), bundled.Symbols.Count()), (info.Id, info.Name, info.Version, info.Parts, info.Symbols));

        using var temp = new TempFolder();
        package.Position = 0;
        var target = Path.Combine(temp.Path, "pack");
        LibraryPackage.Extract(package, target);
        var imported = LibraryStore.Load([target]);

        Assert.Empty(imported.Issues);
        Assert.Equal(bundled.Parts.Select(p => p with { SourceLibrary = null }), imported.Parts.Select(p => p with { SourceLibrary = null }));
        Assert.Equal(bundled.Symbols.Select(s => s.Id), imported.Symbols.Select(s => s.Id));
        Assert.Equal(bundled.AttributeDefs.Count, imported.AttributeDefs.Count);
    }

    [Theory]
    [InlineData("../evil.json")]
    [InlineData("parts/../../evil.json")]
    [InlineData("/abs/evil.json")]
    [InlineData("C:/evil.json")]
    public void APathOutsideThePackage_IsRefused_AndNothingIsWritten(string path)
    {
        using var temp = new TempFolder();
        var target = Path.Combine(temp.Path, "pack");

        Assert.Throws<InvalidDataException>(() => LibraryPackage.Extract(Zip(("library.json", Manifest), (path, "{}")), target));

        Assert.False(Directory.Exists(target) && Directory.EnumerateFileSystemEntries(target).Any());
        Assert.False(File.Exists(Path.Combine(temp.Path, "evil.json")));
    }

    [Fact]
    public void BadJson_NoManifest_OrAStrayFile_IsRefused_NamingTheEntry()
    {
        var bad = Assert.Throws<InvalidDataException>(() => LibraryPackage.Inspect(Zip(("library.json", Manifest), ("parts/acme/x.json", "{bad"))));
        Assert.Contains("parts/acme/x.json", bad.Message, StringComparison.Ordinal);

        Assert.Throws<InvalidDataException>(() => LibraryPackage.Inspect(Zip(("parts/acme/x.json", "{}"))));
        Assert.Throws<InvalidDataException>(() => LibraryPackage.Inspect(Zip(("library.json", Manifest), ("project.json", "{}"))));
        Assert.Throws<InvalidDataException>(() => LibraryPackage.Inspect(new MemoryStream(Encoding.UTF8.GetBytes("not a zip"))));
    }

    [Fact]
    public void TooManyEntries_IsRefused()
    {
        var entries = Enumerable.Range(0, LibraryPackage.MaxEntries + 1).Select(i => ($"docs/{i}.txt", "x")).Prepend(("library.json", Manifest)).ToArray();

        Assert.Throws<InvalidDataException>(() => LibraryPackage.Inspect(Zip(entries)));
    }
}
