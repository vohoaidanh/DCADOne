// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.App.Services;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Core;
using Dcad.Core.Collections;
using Dcad.Core.Commands;
using Dcad.Core.Commands.Sheets;
using Dcad.Core.Model;
using Dcad.IO.Project;

namespace Dcad.App.Tests;

/// <summary>M5-T3: New/Open/Save/Save As, recent projects, dirty tracking and the unsaved-changes prompt.</summary>
public sealed class ProjectSessionViewModelTests
{
    private static string NewTempFolder() => Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString());

    private static AppSettingsStore NewSettingsStore() => new(Path.Combine(NewTempFolder(), "settings.json"));

    private static AddSheet AddASheet() => new(new Sheet
    {
        Id = SheetId.New(),
        Number = 10, // a new project has page 1 already
        PlotFrameId = PlotFrameDefaults.A4LandscapeId,
    });

    private sealed class FakeProjectDialogService : IProjectDialogService
    {
        public string? NewProjectFolder { get; set; }

        public string? OpenFolder { get; set; }

        public string? SaveAsFolder { get; set; }

        public UnsavedChangesChoice UnsavedChoice { get; set; } = UnsavedChangesChoice.Cancel;

        public int UnsavedPromptCount { get; private set; }

        public Task<string?> PickNewProjectFolderAsync() => Task.FromResult(NewProjectFolder);

        public Task<string?> PickOpenFolderAsync() => Task.FromResult(OpenFolder);

        public Task<string?> PickSaveAsFolderAsync() => Task.FromResult(SaveAsFolder);

        public Task<UnsavedChangesChoice> ConfirmUnsavedChangesAsync()
        {
            UnsavedPromptCount++;
            return Task.FromResult(UnsavedChoice);
        }

        public bool ReplaceAnswer { get; set; }

        public List<(string Folder, string Name)> ReplacePrompts { get; } = [];

        public Task<bool> ConfirmReplaceProjectAsync(string folder, string projectName)
        {
            ReplacePrompts.Add((folder, projectName));
            return Task.FromResult(ReplaceAnswer);
        }
    }

    private static string ExistingProject(string name, out ProjectDocument document)
    {
        var folder = NewTempFolder();
        document = ProjectDocument.Create(name, DateTimeOffset.UtcNow);
        new ProjectStorage().Save(folder, document);
        return folder;
    }

    [Fact]
    public async Task AnUnexpectedSaveFailure_IsReported_AndLaterSavesStillRun()
    {
        // A failure that is not an IO error (here the serializer's invariant guard: an orphan topology) must not poison
        // the queue of writes: later saves and autosaves still run, and closing the app can still await the queue.
        var folder = NewTempFolder();
        var orphan = TopologyId.New();
        var broken = ProjectDocument.Create("Broken", DateTimeOffset.UtcNow) with
        {
            Topologies = ValueDictionary<TopologyId, Topology>.Empty.Add(orphan, new Topology { Id = orphan }),
        };
        var session = new ProjectSessionViewModel(new FakeProjectDialogService(), NewSettingsStore())
        {
            Store = new DocumentStore(broken, new CommandContext(TestParts.Catalog)),
            ProjectFolder = folder,
        };

        await session.SaveProjectCommand.ExecuteAsync(null);
        Assert.NotNull(session.LastError);
        Assert.False(session.IsSaving);

        session.Store = new DocumentStore(ProjectDocument.Create("Fixed", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        await session.SaveProjectCommand.ExecuteAsync(null);
        await session.WaitForWritesAsync();

        Assert.Equal("Fixed", ProjectStorage.Load(folder).Document.Meta.Name);
        await session.ResolveUnsavedChangesAsync(); // awaits the queue: must not rethrow the old failure
    }

    [Fact]
    public async Task NewProject_IntoAnExistingProject_AsksAndCancelLeavesItUnchanged()
    {
        var folder = ExistingProject("Headlamp", out var existing);
        var dialogs = new FakeProjectDialogService { NewProjectFolder = folder };
        var session = new ProjectSessionViewModel(dialogs, NewSettingsStore());

        await session.NewProjectCommand.ExecuteAsync(null);

        Assert.Equal([(folder, "Headlamp")], dialogs.ReplacePrompts);
        Assert.Null(session.Store);
        Assert.Equal(existing, ProjectStorage.Load(folder).Document);
    }

    [Fact]
    public async Task NewProject_IntoAnExistingProject_ReplacesOnlyWhenConfirmed()
    {
        var folder = ExistingProject("Headlamp", out _);
        var dialogs = new FakeProjectDialogService { NewProjectFolder = folder, ReplaceAnswer = true };
        var session = new ProjectSessionViewModel(dialogs, NewSettingsStore());

        await session.NewProjectCommand.ExecuteAsync(null);

        Assert.NotEqual("Headlamp", ProjectStorage.Load(folder).Document.Meta.Name);
        Assert.Equal(folder, session.ProjectFolder);
        Assert.NotEmpty(ProjectStorage.ListBackups(folder)); // the replaced project stays recoverable
    }

    [Fact]
    public async Task SaveAs_OntoAnotherProject_AsksAndCancelLeavesItUnchanged()
    {
        var other = ExistingProject("Other", out var otherDocument);
        var dialogs = new FakeProjectDialogService { NewProjectFolder = NewTempFolder(), SaveAsFolder = other };
        var session = new ProjectSessionViewModel(dialogs, NewSettingsStore());
        await session.NewProjectCommand.ExecuteAsync(null);
        var ownFolder = session.ProjectFolder;

        await session.SaveProjectAsCommand.ExecuteAsync(null);

        Assert.Single(dialogs.ReplacePrompts);
        Assert.Equal(ownFolder, session.ProjectFolder);
        Assert.Equal(otherDocument, ProjectStorage.Load(other).Document);
    }

    [Fact]
    public async Task SaveAs_OntoTheProjectsOwnFolder_SavesWithoutAsking()
    {
        var folder = NewTempFolder();
        var dialogs = new FakeProjectDialogService { NewProjectFolder = folder, SaveAsFolder = folder + Path.DirectorySeparatorChar };
        var session = new ProjectSessionViewModel(dialogs, NewSettingsStore());
        await session.NewProjectCommand.ExecuteAsync(null);
        session.Store!.Execute(AddASheet());

        await session.SaveProjectAsCommand.ExecuteAsync(null);

        Assert.Empty(dialogs.ReplacePrompts);
        Assert.False(session.IsDirty);
    }

    [Theory]
    [InlineData("MyCar.dcad", "MyCar")]
    [InlineData("MyCar", "MyCar")]
    [InlineData("My.Car", "My.Car")]
    public void ProjectName_DropsTheDcadExtensionOfTheFolder(string folderName, string expected) =>
        Assert.Equal(expected, ProjectSessionViewModel.ProjectNameFor(Path.Combine(Path.GetTempPath(), folderName)));

    [Fact]
    public async Task NewProject_CreatesAndSavesAtThePickedFolder()
    {
        var folder = NewTempFolder();
        var dialogs = new FakeProjectDialogService { NewProjectFolder = folder };
        var session = new ProjectSessionViewModel(dialogs, NewSettingsStore());

        await session.NewProjectCommand.ExecuteAsync(null);

        Assert.NotNull(session.Store);
        Assert.Equal(folder, session.ProjectFolder);
        Assert.False(session.IsDirty);
        Assert.True(File.Exists(Path.Combine(folder, ProjectLayout.ProjectFile)));
        Assert.Contains(folder, session.RecentProjects);
    }

    [Fact]
    public async Task ExecutingACommand_MarksDirty_AndSavingClearsIt()
    {
        var folder = NewTempFolder();
        var dialogs = new FakeProjectDialogService { NewProjectFolder = folder };
        var session = new ProjectSessionViewModel(dialogs, NewSettingsStore());
        await session.NewProjectCommand.ExecuteAsync(null);

        session.Store!.Execute(AddASheet());
        Assert.True(session.IsDirty);

        await session.SaveProjectCommand.ExecuteAsync(null);
        Assert.False(session.IsDirty);

        var reloaded = ProjectStorage.Load(folder);
        Assert.Equal(2, reloaded.Document.Sheets.Count); // page 1 of the new project and the one added
    }

    [Fact]
    public async Task UndoBackToTheSavedState_ClearsDirty()
    {
        var folder = NewTempFolder();
        var dialogs = new FakeProjectDialogService { NewProjectFolder = folder };
        var session = new ProjectSessionViewModel(dialogs, NewSettingsStore());
        await session.NewProjectCommand.ExecuteAsync(null);
        session.Store!.Execute(AddASheet());
        Assert.True(session.IsDirty);

        session.Undo();

        Assert.False(session.IsDirty);
    }

    [Fact]
    public async Task OpenProject_LoadsAnExistingProject_AndAddsToRecent()
    {
        var folder = NewTempFolder();
        new ProjectStorage().Save(folder, ProjectDocument.Create("Harness Alpha", DateTimeOffset.UtcNow));
        var dialogs = new FakeProjectDialogService { OpenFolder = folder };
        var session = new ProjectSessionViewModel(dialogs, NewSettingsStore());

        await session.OpenProjectCommand.ExecuteAsync(null);

        Assert.Equal("Harness Alpha", session.ProjectName);
        Assert.False(session.IsDirty);
        Assert.Equal(folder, session.RecentProjects[0]);
    }

    [Fact]
    public async Task OpenProject_WithAMissingFolder_SetsLastErrorInsteadOfThrowing()
    {
        var dialogs = new FakeProjectDialogService { OpenFolder = NewTempFolder() };
        var session = new ProjectSessionViewModel(dialogs, NewSettingsStore());

        await session.OpenProjectCommand.ExecuteAsync(null);

        Assert.Null(session.Store);
        Assert.NotNull(session.LastError);
    }

    [Fact]
    public async Task OpenProject_WithALockedFile_SetsLastErrorInsteadOfCrashing()
    {
        // ProjectFormatException/ProjectVersionException are the only exceptions ProjectStorage.Load
        // wraps; an OS-level failure reading the raw file (locked, permission denied) surfaces as a
        // raw IOException/UnauthorizedAccessException that OpenFolderAsync must also catch, since this
        // runs off an async RelayCommand where an uncaught exception would otherwise crash the app.
        var folder = NewTempFolder();
        new ProjectStorage().Save(folder, ProjectDocument.Create("Locked", DateTimeOffset.UtcNow));
        var projectFile = Path.Combine(folder, ProjectLayout.ProjectFile);
        using var exclusiveLock = new FileStream(projectFile, FileMode.Open, FileAccess.Read, FileShare.None);
        var dialogs = new FakeProjectDialogService { OpenFolder = folder };
        var session = new ProjectSessionViewModel(dialogs, NewSettingsStore());

        await session.OpenProjectCommand.ExecuteAsync(null);

        Assert.Null(session.Store);
        Assert.NotNull(session.LastError);
    }

    [Fact]
    public async Task SaveProjectAs_SavesToTheNewFolder_AndSwitchesTheOpenFolder()
    {
        var original = NewTempFolder();
        var dialogs = new FakeProjectDialogService { NewProjectFolder = original };
        var session = new ProjectSessionViewModel(dialogs, NewSettingsStore());
        await session.NewProjectCommand.ExecuteAsync(null);
        session.Store!.Execute(AddASheet());

        var destination = NewTempFolder();
        dialogs.SaveAsFolder = destination;
        await session.SaveProjectAsCommand.ExecuteAsync(null);

        Assert.Equal(destination, session.ProjectFolder);
        Assert.False(session.IsDirty);
        Assert.True(File.Exists(Path.Combine(destination, ProjectLayout.ProjectFile)));
    }

    [Theory]
    [InlineData(UnsavedChangesChoice.Discard, true)]
    [InlineData(UnsavedChangesChoice.Cancel, false)]
    public async Task ResolveUnsavedChanges_RespectsTheUsersChoice(UnsavedChangesChoice choice, bool expectedProceed)
    {
        var folder = NewTempFolder();
        var dialogs = new FakeProjectDialogService { NewProjectFolder = folder, UnsavedChoice = choice };
        var session = new ProjectSessionViewModel(dialogs, NewSettingsStore());
        await session.NewProjectCommand.ExecuteAsync(null);
        session.Store!.Execute(AddASheet());

        var proceed = await session.ResolveUnsavedChangesAsync();

        Assert.Equal(expectedProceed, proceed);
        Assert.Equal(1, dialogs.UnsavedPromptCount);
    }

    [Fact]
    public async Task ResolveUnsavedChanges_WhenNotDirty_ProceedsWithoutPrompting()
    {
        var folder = NewTempFolder();
        var dialogs = new FakeProjectDialogService { NewProjectFolder = folder };
        var session = new ProjectSessionViewModel(dialogs, NewSettingsStore());
        await session.NewProjectCommand.ExecuteAsync(null);

        var proceed = await session.ResolveUnsavedChangesAsync();

        Assert.True(proceed);
        Assert.Equal(0, dialogs.UnsavedPromptCount);
    }

    [Fact]
    public async Task ResolveUnsavedChanges_Save_SavesAndProceeds()
    {
        var folder = NewTempFolder();
        var dialogs = new FakeProjectDialogService { NewProjectFolder = folder, UnsavedChoice = UnsavedChangesChoice.Save };
        var session = new ProjectSessionViewModel(dialogs, NewSettingsStore());
        await session.NewProjectCommand.ExecuteAsync(null);
        session.Store!.Execute(AddASheet());

        var proceed = await session.ResolveUnsavedChangesAsync();

        Assert.True(proceed);
        Assert.False(session.IsDirty);
    }

    [Fact]
    public async Task OpeningAProject_WhenDirty_AsksFirst_AndCancellingLeavesTheOriginalProjectOpen()
    {
        var originalFolder = NewTempFolder();
        var otherFolder = NewTempFolder();
        new ProjectStorage().Save(otherFolder, ProjectDocument.Create("Other", DateTimeOffset.UtcNow));
        var dialogs = new FakeProjectDialogService
        {
            NewProjectFolder = originalFolder,
            OpenFolder = otherFolder,
            UnsavedChoice = UnsavedChangesChoice.Cancel,
        };
        var session = new ProjectSessionViewModel(dialogs, NewSettingsStore());
        await session.NewProjectCommand.ExecuteAsync(null);
        session.Store!.Execute(AddASheet());

        await session.OpenProjectCommand.ExecuteAsync(null);

        Assert.Equal(originalFolder, session.ProjectFolder);
        Assert.True(session.IsDirty);
    }

    [Fact]
    public async Task RecentProjects_MostRecentFirst_AndDeduplicated()
    {
        var folderA = NewTempFolder();
        var folderB = NewTempFolder();
        var dialogs = new FakeProjectDialogService();
        var session = new ProjectSessionViewModel(dialogs, NewSettingsStore());

        dialogs.NewProjectFolder = folderA;
        await session.NewProjectCommand.ExecuteAsync(null);
        dialogs.NewProjectFolder = folderB;
        await session.NewProjectCommand.ExecuteAsync(null);
        dialogs.OpenFolder = folderA;
        await session.OpenProjectCommand.ExecuteAsync(null);

        Assert.Equal([folderA, folderB], session.RecentProjects);
    }

    [Fact]
    public void HasRecentProjects_ReflectsWhetherTheListIsEmpty()
    {
        var session = new ProjectSessionViewModel(new FakeProjectDialogService(), NewSettingsStore());
        Assert.False(session.HasRecentProjects);
    }

    [Fact]
    public async Task HasRecentProjects_BecomesTrueOnceAProjectIsOpened()
    {
        var folder = NewTempFolder();
        var dialogs = new FakeProjectDialogService { NewProjectFolder = folder };
        var session = new ProjectSessionViewModel(dialogs, NewSettingsStore());

        await session.NewProjectCommand.ExecuteAsync(null);

        Assert.True(session.HasRecentProjects);
    }

    [Fact]
    public async Task Save_RunsInTheBackground_AndReportsIsSaving()
    {
        var folder = NewTempFolder();
        var session = new ProjectSessionViewModel(new FakeProjectDialogService { NewProjectFolder = folder }, NewSettingsStore());
        await session.NewProjectCommand.ExecuteAsync(null);
        session.Store!.Execute(AddASheet());
        var savingStates = new List<bool>();
        session.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ProjectSessionViewModel.IsSaving))
            {
                savingStates.Add(session.IsSaving);
            }
        };

        await session.SaveProjectCommand.ExecuteAsync(null);

        Assert.Equal([true, false], savingStates);
        Assert.False(session.IsDirty);
        Assert.Equal(2, ProjectStorage.Load(folder).Document.Sheets.Count); // page 1 of the new project and the one added
    }

    [Fact]
    public async Task AnEditMadeWhileASaveIsRunning_KeepsTheProjectDirty_AndIsNotWritten()
    {
        var folder = NewTempFolder();
        var session = new ProjectSessionViewModel(new FakeProjectDialogService { NewProjectFolder = folder }, NewSettingsStore());
        await session.NewProjectCommand.ExecuteAsync(null);
        session.Store!.Execute(AddASheet());

        var save = session.SaveProjectCommand.ExecuteAsync(null);
        session.Store!.Execute(AddASheet() with { Sheet = new Sheet { Id = SheetId.New(), Number = 2, PlotFrameId = PlotFrameDefaults.A4LandscapeId } });
        await save;

        Assert.True(session.IsDirty);
        Assert.Equal(2, ProjectStorage.Load(folder).Document.Sheets.Count); // page 1 of the new project and the one added
    }

    [Fact]
    public async Task ResolveUnsavedChanges_WaitsForASaveStillRunning()
    {
        var folder = NewTempFolder();
        var session = new ProjectSessionViewModel(new FakeProjectDialogService { NewProjectFolder = folder }, NewSettingsStore());
        await session.NewProjectCommand.ExecuteAsync(null);
        session.Store!.Execute(AddASheet());

        var save = session.SaveProjectCommand.ExecuteAsync(null);
        var proceed = await session.ResolveUnsavedChangesAsync();

        Assert.True(proceed);
        Assert.False(session.IsSaving);
        Assert.False(session.IsDirty);
        await save;
    }
}
