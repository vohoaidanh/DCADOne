// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

namespace Dcad.IO.Project.Tests;

/// <summary>M5-T12: autosave snapshots in <c>.autosave/</c> (docs/05-file-format.md, docs/07-ui-ux.md section 9).</summary>
public sealed class AutosaveStoreTests
{
    private readonly ManualTime _time = new(new DateTimeOffset(2026, 10, 22, 8, 0, 0, TimeSpan.Zero));

    [Fact]
    public void WriteThenLoad_ReturnsTheDocumentAndWhenItWasSaved()
    {
        using var temp = new TempFolder();
        new ProjectStorage(_time).Save(temp.Project, RandomDocuments.Create(1));
        var edited = RandomDocuments.Create(2);

        new AutosaveStore(_time).Write(temp.Project, edited);

        var snapshot = AutosaveStore.TryLoad(temp.Project);
        Assert.NotNull(snapshot);
        Assert.Equal(edited, snapshot.Document);
        Assert.Equal(_time.Now, snapshot.SavedAt);
        Assert.Equal(RandomDocuments.Create(1), ProjectStorage.Load(temp.Project).Document); // the project itself is untouched
    }

    [Fact]
    public void OnlyTheNewestSnapshotIsKept()
    {
        using var temp = new TempFolder();
        var autosave = new AutosaveStore(_time);
        autosave.Write(temp.Project, RandomDocuments.Create(1));
        _time.Now = _time.Now.AddMinutes(5);

        autosave.Write(temp.Project, RandomDocuments.Create(2));

        Assert.Single(Directory.GetDirectories(temp.File(ProjectLayout.AutosaveFolder)));
        Assert.Equal(RandomDocuments.Create(2), AutosaveStore.TryLoad(temp.Project)!.Document);
    }

    [Fact]
    public void ASnapshotCutOffBeforeItsMarker_IsIgnored_InFavourOfTheLastCompleteOne()
    {
        using var temp = new TempFolder();
        new AutosaveStore(_time).Write(temp.Project, RandomDocuments.Create(1));

        // A crash while writing the next snapshot: files present, completion marker missing.
        var partial = temp.File(ProjectLayout.AutosaveFolder, "20991231T235959000Z");
        Directory.CreateDirectory(partial);
        File.WriteAllText(Path.Combine(partial, ProjectLayout.ProjectFile), "{ truncated");

        Assert.Equal(RandomDocuments.Create(1), AutosaveStore.TryLoad(temp.Project)!.Document);
    }

    [Fact]
    public void Delete_RemovesEverySnapshot_AndNothingLeftMeansNoRecovery()
    {
        using var temp = new TempFolder();
        Assert.Null(AutosaveStore.TryLoad(temp.Project));
        new AutosaveStore(_time).Write(temp.Project, RandomDocuments.Create(1));

        AutosaveStore.Delete(temp.Project);

        Assert.Null(AutosaveStore.TryLoad(temp.Project));
        Assert.False(Directory.Exists(temp.File(ProjectLayout.AutosaveFolder)));
        AutosaveStore.Delete(temp.Project); // idempotent
    }

    [Fact]
    public void ACorruptSnapshot_IsNotOffered()
    {
        using var temp = new TempFolder();
        new AutosaveStore(_time).Write(temp.Project, RandomDocuments.Create(1));
        var snapshot = Directory.GetDirectories(temp.File(ProjectLayout.AutosaveFolder)).Single();
        File.WriteAllText(Path.Combine(snapshot, ProjectLayout.ProjectFile), "not json");

        Assert.Null(AutosaveStore.TryLoad(temp.Project));
    }
}
