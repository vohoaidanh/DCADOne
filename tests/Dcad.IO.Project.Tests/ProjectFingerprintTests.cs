// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core.Commands;
using Dcad.Core.Commands.Project;
using Dcad.Core.Model;
using Dcad.IO.Project.Library;

namespace Dcad.IO.Project.Tests;

/// <summary>CR-48: whether a project has changed since it was released.</summary>
public sealed class ProjectFingerprintTests
{
    private static readonly LibraryStore Bundled = LibraryStore.Load(Repo.Libraries);

    private static readonly Revision B = new("B", new DateTimeOffset(2026, 12, 19, 0, 0, 0, TimeSpan.Zero), "dcad", "Second issue");

    private static ProjectDocument Run(ProjectDocument document, IDocumentCommand command) =>
        command.Apply(document, CommandContext.Default) is { Succeeded: true } done ? done.Document : throw new InvalidOperationException("failed");

    [Fact]
    public void ReleasingAProject_AndSavingIt_DoesNotChangeIt()
    {
        var document = HeadlampSample.Build(Bundled);
        var fingerprint = ProjectFingerprint.Of(document);

        var released = Run(document, new ReleaseRevision(B with { Fingerprint = fingerprint }));
        var loaded = ProjectFormat.Deserialize(ProjectFormat.Serialize(released)).Document;

        Assert.NotEqual(document, released);
        Assert.Equal(fingerprint, loaded.Revisions[^1].Fingerprint);
        Assert.Equal(fingerprint, ProjectFingerprint.Of(loaded));
        Assert.Equal(fingerprint, ProjectFingerprint.Of(Run(loaded, new SetRevisions([loaded.Revisions[^1] with { Rev = "C", Description = "Other text" }]))));
    }

    [Fact]
    public void AnyOtherChange_IsSeen_AndGoneWhenItIsUndone()
    {
        var store = new DocumentStore(HeadlampSample.Build(Bundled), CommandContext.Default);
        var fingerprint = ProjectFingerprint.Of(store.Current);

        Assert.True(store.Execute(new UpdateMeta(store.Current.Meta with { Name = "Another lamp" })).Succeeded);
        Assert.NotEqual(fingerprint, ProjectFingerprint.Of(store.Current));

        store.Undo();
        Assert.Equal(fingerprint, ProjectFingerprint.Of(store.Current));
    }
}
