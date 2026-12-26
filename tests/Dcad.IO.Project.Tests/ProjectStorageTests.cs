// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Library;
using Dcad.Core.Model;

namespace Dcad.IO.Project.Tests;

/// <summary>M2-T8: saving never leaves a half-written project, keeps backups, and never touches foreign files.</summary>
public sealed class ProjectStorageTests
{
    private readonly ManualTime _time = new(new DateTimeOffset(2026, 10, 18, 8, 0, 0, TimeSpan.Zero));

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void SaveThenLoad_RoundTrips(int seed)
    {
        using var temp = new TempFolder();
        var doc = RandomDocuments.Create(seed);

        var saved = Storage().Save(temp.Project, doc);

        Assert.True(saved.Changed);
        Assert.Null(saved.BackupId);
        Assert.Equal(doc, ProjectStorage.Load(temp.Project).Document);
        Assert.Contains(".backup/", File.ReadAllText(temp.File(".gitignore")), StringComparison.Ordinal);
    }

    [Fact]
    public void SavingAnUnchangedDocument_WritesNothing()
    {
        using var temp = new TempFolder();
        Storage().Save(temp.Project, RandomDocuments.Create(4));
        var before = Repo.ReadTree(temp.Project);

        var result = Storage().Save(temp.Project, ProjectStorage.Load(temp.Project).Document);

        Assert.False(result.Changed);
        Assert.Empty(ProjectStorage.ListBackups(temp.Project));
        Assert.Equal(before.Keys, Repo.ReadTree(temp.Project).Keys);
    }

    [Fact]
    public void SavingAChange_BacksUpThePreviousVersion()
    {
        using var temp = new TempFolder();
        var doc = Files.Minimal();
        Storage().Save(temp.Project, doc);
        var oldProject = File.ReadAllBytes(temp.File("project.json"));

        var result = Storage().Save(temp.Project, Renamed("Renamed"));

        Assert.Equal(1, result.FilesWritten);
        Assert.Equal("20261018T080000000Z", result.BackupId);
        Assert.Equal(oldProject, File.ReadAllBytes(temp.File(".backup", result.BackupId!, "project.json")));
        Assert.Equal("Renamed", ProjectStorage.Load(temp.Project).Document.Meta.Name);
    }

    [Fact]
    public void Backups_ArePrunedToTheNewestK()
    {
        using var temp = new TempFolder();
        var storage = Storage(backups: 2);
        for (var i = 0; i < 5; i++)
        {
            storage.Save(temp.Project, Renamed($"v{i}"));
            _time.Now = _time.Now.AddMinutes(1);
        }

        Assert.Equal(["20261018T080400000Z", "20261018T080300000Z"], ProjectStorage.ListBackups(temp.Project));
    }

    [Fact]
    public void SameTimestamp_GetsASuffix()
    {
        using var temp = new TempFolder();
        var storage = Storage();
        foreach (var name in new[] { "a", "b", "c" })
        {
            storage.Save(temp.Project, Renamed(name));
        }

        Assert.Equal(["20261018T080000000Z-2", "20261018T080000000Z"], ProjectStorage.ListBackups(temp.Project));
    }

    [Fact]
    public void RemovedEntities_DeleteTheirFiles_AndEmptyPartFolders()
    {
        using var temp = new TempFolder();
        var doc = RandomDocuments.Create(9) with { Sheets = ValueDictionary.FromValues([new Sheet { Id = new SheetId(Guid.NewGuid()), Number = 1, PlotFrameId = "t" }], s => s.Id) };
        Storage().Save(temp.Project, doc);

        Storage().Save(temp.Project, doc with { Sheets = ValueDictionary<SheetId, Sheet>.Empty, LocalParts = ValueDictionary<PartId, Part>.Empty });

        Assert.Empty(Directory.EnumerateFiles(temp.File("sheets")));
        Assert.Empty(Directory.EnumerateFileSystemEntries(temp.File("parts")));
    }

    [Fact]
    public void ForeignFiles_AreNeverTouched_AndReported()
    {
        using var temp = new TempFolder();
        Storage().Save(temp.Project, Files.Minimal());
        File.WriteAllText(temp.File("README.md"), "mine");
        Directory.CreateDirectory(temp.File("sheets"));
        File.WriteAllText(temp.File("sheets", "notes.txt"), "mine");
        File.WriteAllText(temp.File(".gitignore"), "custom\n");

        Storage().Save(temp.Project, Renamed("x"));
        var result = ProjectStorage.Load(temp.Project);

        Assert.Equal("mine", File.ReadAllText(temp.File("README.md")));
        Assert.Equal("mine", File.ReadAllText(temp.File("sheets", "notes.txt")));
        Assert.Equal("custom\n", File.ReadAllText(temp.File(".gitignore")));
        Assert.Contains(result.Issues, i => i.Code == "FILE_IGNORED" && i.Subject == "sheets/notes.txt");
    }

    [Fact]
    public void FolderThatIsNotAProject_IsRefused()
    {
        using var temp = new TempFolder();
        Directory.CreateDirectory(temp.Project);
        File.WriteAllText(temp.File("thesis.docx"), "x");

        Assert.Throws<IOException>(() => Storage().Save(temp.Project, Files.Minimal()));
        Assert.Throws<DirectoryNotFoundException>(() => ProjectStorage.Load(temp.File("missing")));
    }

    [Fact]
    public void Create_WritesANewProject()
    {
        using var temp = new TempFolder();
        var doc = RandomDocuments.Create(5);

        Assert.False(ProjectStorage.IsProject(temp.Project));
        Storage().Create(temp.Project, doc);

        Assert.True(ProjectStorage.IsProject(temp.Project));
        Assert.Equal(doc, ProjectStorage.Load(temp.Project).Document);
    }

    [Fact]
    public void Create_RefusesAFolderThatIsAlreadyAProject_AndLeavesItUnchanged()
    {
        using var temp = new TempFolder();
        var existing = RandomDocuments.Create(6);
        Storage().Save(temp.Project, existing);

        var error = Assert.Throws<ProjectExistsException>(() => Storage().Create(temp.Project, Files.Minimal()));

        Assert.Equal(temp.Project, error.Folder);
        Assert.IsAssignableFrom<IOException>(error);
        Assert.Equal(existing, ProjectStorage.Load(temp.Project).Document);
        Assert.Empty(ProjectStorage.ListBackups(temp.Project));
    }

    [Fact]
    public void CrashWhileWritingTemporaryFiles_LeavesThePreviousVersionIntact()
    {
        using var temp = new TempFolder();
        var doc = Enumerable.Range(12, 50).Select(RandomDocuments.Create).First(d => d.Wires.Count > 0); // wires.json has to change
        Storage().Save(temp.Project, doc);
        Directory.CreateDirectory(temp.File("wires.json.tmp"));
        var changed = doc with { Meta = doc.Meta with { Name = "new" }, Wires = ValueDictionary<WireId, Wire>.Empty };

        Assert.ThrowsAny<Exception>(() => Storage().Save(temp.Project, changed));

        Assert.Null(ProjectStorage.CheckInterruptedSave(temp.Project));
        Assert.Equal(doc, ProjectStorage.Load(temp.Project).Document);
        Assert.False(File.Exists(temp.File("project.json.tmp")));
        Assert.Empty(ProjectStorage.ListBackups(temp.Project));
    }

    [Fact]
    public void CrashWhileReplacingFiles_IsDetected_AndTheBackupRestoresThePreviousVersion()
    {
        using var temp = new TempFolder();
        var original = RandomDocuments.Create(21);
        Storage().Save(temp.Project, original);
        var calls = 0;
        var crashing = new ProjectStorage(_time)
        {
            BeforeReplace = _ =>
            {
                if (++calls == 2)
                {
                    throw new IOException("power cut");
                }
            },
        };

        Assert.Throws<IOException>(() => crashing.Save(temp.Project, RandomDocuments.Create(22)));

        var recovery = ProjectStorage.CheckInterruptedSave(temp.Project);
        Assert.NotNull(recovery?.BackupId);
        var restored = Storage().RestoreBackup(temp.Project, recovery.BackupId);
        Assert.NotNull(restored.BackupId);
        Assert.Null(ProjectStorage.CheckInterruptedSave(temp.Project));
        Assert.Equal(original, ProjectStorage.Load(temp.Project).Document);
    }

    [Fact]
    public void InterruptedFirstSave_IsReportedOnLoad()
    {
        using var temp = new TempFolder();
        var crashing = new ProjectStorage(_time)
        {
            BeforeReplace = path =>
            {
                if (path == ProjectLayout.WiresFile)
                {
                    throw new IOException("power cut");
                }
            },
        };

        Assert.Throws<IOException>(() => crashing.Save(temp.Project, Files.Minimal()));
        var result = ProjectStorage.Load(temp.Project);

        Assert.Equal(new SaveRecovery(null), result.InterruptedSave);
        Assert.Equal("SAVE_INTERRUPTED", result.Issues[0].Code);
    }

    [Fact]
    public void InterruptedSave_NamesTheBackupOnLoad()
    {
        using var temp = new TempFolder();
        Storage().Save(temp.Project, Files.Minimal());
        var crashing = new ProjectStorage(_time) { BeforeReplace = _ => throw new IOException("power cut") };

        Assert.Throws<IOException>(() => crashing.Save(temp.Project, Renamed("x")));
        var result = ProjectStorage.Load(temp.Project);

        Assert.Contains("20261018T080000000Z", result.Issues[0].Message, StringComparison.Ordinal);
    }

    [Fact]
    public void RestoreBackup_RejectsUnknownIds()
    {
        using var temp = new TempFolder();
        Storage().Save(temp.Project, Files.Minimal());

        Assert.Throws<ArgumentException>(() => Storage().RestoreBackup(temp.Project, "../x"));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ProjectStorage(backupsToKeep: 0));
    }

    [Fact]
    public void TooLargeFileOnDisk_IsRefused()
    {
        using var temp = new TempFolder();
        Storage().Save(temp.Project, Files.Minimal());
        using (var stream = File.OpenWrite(temp.File("wires.json")))
        {
            stream.SetLength(ProjectFormat.MaxFileBytes + 1L);
        }

        Assert.Throws<ProjectFormatException>(() => ProjectStorage.Load(temp.Project));
    }

    [Fact]
    public void LinksInsideTheProject_AreRefused()
    {
        using var temp = new TempFolder();
        Storage().Save(temp.Project, Files.Minimal());
        var outside = Path.Combine(temp.Path, "outside");
        Directory.CreateDirectory(outside);
        try
        {
            Directory.CreateSymbolicLink(temp.File("sheets"), outside);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Assert.Skip("Creating symbolic links is not permitted here: " + ex.Message);
        }

        Assert.Throws<IOException>(() => ProjectStorage.Load(temp.Project));
        Assert.Throws<IOException>(() => Storage().Save(temp.Project, RandomDocuments.Create(2)));
    }

    private static ProjectDocument Renamed(string name) => Files.Minimal() with { Meta = Files.Minimal().Meta with { Name = name } };

    private ProjectStorage Storage(int backups = ProjectStorage.DefaultBackupsToKeep) => new(_time, backups);
}
