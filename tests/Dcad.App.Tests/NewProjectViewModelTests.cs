// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Dcad.App.Services;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.App.Views;
using Dcad.Core.Model;
using Dcad.IO.Project;

namespace Dcad.App.Tests;

/// <summary>PR-01 step 1: a new project gets a typed name and a parent folder.</summary>
public sealed class NewProjectViewModelTests : IDisposable
{
    private readonly string _parent = Directory.CreateTempSubdirectory("dcad-new-project-").FullName;

    public void Dispose() => Directory.Delete(_parent, recursive: true);

    [Fact]
    public void TheTypedName_BecomesAFolderUnderTheParent()
    {
        var viewModel = new NewProjectViewModel(_parent) { Name = "Headlamp" };

        Assert.Equal(Path.Combine(_parent, "Headlamp.dcad"), viewModel.TargetFolder);
        Assert.True(viewModel.CanCreate);
        Assert.Equal("Headlamp", ProjectSessionViewModel.ProjectNameFor(viewModel.TargetFolder!));
    }

    [Theory]
    [InlineData("Headlamp.dcad")]
    [InlineData("  Headlamp  ")]
    public void AnExtensionOrSpacesAroundTheName_AreNotDoubled(string typed)
    {
        var viewModel = new NewProjectViewModel(_parent) { Name = typed };

        Assert.Equal(Path.Combine(_parent, "Headlamp.dcad"), viewModel.TargetFolder);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("a/b")]
    [InlineData("a\\b")]
    [InlineData("a:b")]
    [InlineData("a?")]
    [InlineData("con")]
    [InlineData("name.")]
    [InlineData("..")]
    [InlineData(".dcad")]
    public void ABadName_CannotBeCreated(string typed)
    {
        var viewModel = new NewProjectViewModel(_parent) { Name = typed };

        Assert.False(viewModel.CanCreate);
        Assert.Null(viewModel.TargetFolder);
        Assert.False(string.IsNullOrEmpty(viewModel.Error));
    }

    [Fact]
    public void NoParentFolder_CannotBeCreated()
    {
        var viewModel = new NewProjectViewModel(string.Empty) { Name = "Headlamp" };

        Assert.False(viewModel.CanCreate);
        Assert.False(string.IsNullOrEmpty(viewModel.Error));
    }

    [Theory]
    [InlineData("projects")]
    [InlineData("D:")]
    [InlineData("..")]
    public void ARelativeParent_CannotBeCreated(string parent)
    {
        var viewModel = new NewProjectViewModel(parent) { Name = "Headlamp" };

        Assert.False(viewModel.CanCreate);
        Assert.Null(viewModel.TargetFolder);
    }

    [Fact]
    public void AParentThatIsAFile_CannotBeCreated()
    {
        var file = Path.Combine(_parent, "notes.txt");
        File.WriteAllText(file, "mine");

        Assert.False(new NewProjectViewModel(file) { Name = "Headlamp" }.CanCreate);
        Assert.False(new NewProjectViewModel(Path.Combine(file, "sub")) { Name = "Headlamp" }.CanCreate);
    }

    [Theory]
    [InlineData("a?b")]
    [InlineData("con")]
    public void ANewParentWithABadName_CannotBeCreated(string folder)
    {
        Assert.False(new NewProjectViewModel(Path.Combine(_parent, folder)) { Name = "Headlamp" }.CanCreate);
    }

    [Fact]
    public void AParentWithATrailingSeparator_CanBeCreated()
    {
        var parent = Path.Combine(_parent, "new") + Path.DirectorySeparatorChar;

        Assert.True(new NewProjectViewModel(parent) { Name = "Headlamp" }.CanCreate);
    }

    [Fact]
    public void AFolderWithOtherFiles_IsRefusedBeforeCreating()
    {
        var taken = Directory.CreateDirectory(Path.Combine(_parent, "Taken.dcad")).FullName;
        File.WriteAllText(Path.Combine(taken, "notes.txt"), "mine");

        var viewModel = new NewProjectViewModel(_parent) { Name = "Taken" };

        Assert.False(viewModel.CanCreate);
        Assert.Contains("Taken.dcad", viewModel.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void AFileWithThatName_IsRefusedBeforeCreating()
    {
        File.WriteAllText(Path.Combine(_parent, "Taken.dcad"), "mine");

        var viewModel = new NewProjectViewModel(_parent) { Name = "Taken" };

        Assert.False(viewModel.CanCreate);
    }

    [Fact]
    public void AnEmptyFolder_IsUsed()
    {
        Directory.CreateDirectory(Path.Combine(_parent, "Empty.dcad"));

        Assert.True(new NewProjectViewModel(_parent) { Name = "Empty" }.CanCreate);
    }

    [Fact]
    public void AFolderWithAProject_IsLeftToTheReplaceQuestion()
    {
        var existing = Path.Combine(_parent, "Old.dcad");
        new ProjectStorage().Create(existing, ProjectDocument.Create("Old", DateTimeOffset.UnixEpoch));

        Assert.True(new NewProjectViewModel(_parent) { Name = "Old" }.CanCreate);
    }

    [Fact]
    public void ThePreviewAndError_FollowTheParentFolder()
    {
        var viewModel = new NewProjectViewModel(string.Empty) { Name = "Headlamp" };
        var changed = new List<string?>();
        viewModel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        viewModel.ParentFolder = _parent;

        Assert.True(viewModel.CanCreate);
        Assert.Null(viewModel.Error);
        Assert.Contains(nameof(NewProjectViewModel.TargetFolder), changed);
        Assert.Contains(nameof(NewProjectViewModel.CanCreate), changed);
    }

    [Fact]
    public void TheDefaultName_IsFreeInTheParent()
    {
        var first = new NewProjectViewModel(_parent);
        Assert.True(first.CanCreate);

        new ProjectStorage().Create(first.TargetFolder!, ProjectDocument.Create("x", DateTimeOffset.UnixEpoch));
        var second = new NewProjectViewModel(_parent);

        Assert.True(second.CanCreate);
        Assert.NotEqual(first.TargetFolder, second.TargetFolder);
        Assert.False(Directory.Exists(second.TargetFolder));
    }

    [Fact]
    public void TheSuggestedName_FollowsTheParent_UntilOneIsTyped()
    {
        var other = Directory.CreateDirectory(Path.Combine(_parent, "other")).FullName;
        var suggested = new NewProjectViewModel(other);
        new ProjectStorage().Create(suggested.TargetFolder!, ProjectDocument.Create("x", DateTimeOffset.UnixEpoch));

        var untouched = new NewProjectViewModel(_parent);
        untouched.ParentFolder = other;
        Assert.False(Directory.Exists(untouched.TargetFolder));

        var typed = new NewProjectViewModel(_parent) { Name = "Headlamp" };
        typed.ParentFolder = other;
        Assert.Equal("Headlamp", typed.Name);
    }

    [Fact]
    public void TheDefaultParent_IsBesideTheLastProject()
    {
        var recent = Path.Combine(_parent, "Last.dcad");

        Assert.Equal(_parent, NewProjectViewModel.DefaultParent([recent]));
    }

    [Fact]
    public void TheDefaultParent_SkipsAFolderThatIsGone()
    {
        var gone = Path.Combine(_parent, "gone", "Last.dcad");

        var parent = NewProjectViewModel.DefaultParent([gone]);

        Assert.NotEqual(Path.Combine(_parent, "gone"), parent);
        Assert.False(string.IsNullOrEmpty(parent));
    }

    /// <summary>The owner's report: a typed name must end in a project on disk, its folder made on the way.</summary>
    [Fact]
    public async Task ATypedName_EndsInAProjectOnDisk()
    {
        var parent = Path.Combine(_parent, "not", "yet");
        var folder = new NewProjectViewModel(parent) { Name = "Rear lamp" }.TargetFolder!;
        var settings = new AppSettingsStore(Path.Combine(_parent, "settings.json"));
        var session = new ProjectSessionViewModel(new PickedFolder(folder), settings);

        await session.NewProjectCommand.ExecuteAsync(null);

        Assert.Null(session.LastError);
        Assert.Equal("Rear lamp", session.Store!.Current.Meta.Name);
        Assert.Equal("Rear lamp", ProjectStorage.Load(folder).Document.Meta.Name);
        Assert.Equal(parent, NewProjectViewModel.DefaultParent(session.RecentProjects));
    }

    private sealed class PickedFolder(string folder) : IProjectDialogService
    {
        public Task<string?> PickNewProjectFolderAsync() => Task.FromResult<string?>(folder);

        public Task<string?> PickOpenFolderAsync() => Task.FromResult<string?>(null);

        public Task<string?> PickSaveAsFolderAsync() => Task.FromResult<string?>(null);

        public Task<UnsavedChangesChoice> ConfirmUnsavedChangesAsync() => Task.FromResult(UnsavedChangesChoice.Cancel);
    }

    [AvaloniaFact]
    public void TheCreateButton_FollowsTheName()
    {
        var viewModel = new NewProjectViewModel(_parent) { Name = "Headlamp" };
        var dialog = new NewProjectDialog { DataContext = viewModel };
        try
        {
            dialog.Show();
            var name = dialog.GetVisualDescendants().OfType<TextBox>().First();
            Assert.Equal("Headlamp", name.Text);

            name.Text = "a/b";
            var create = dialog.GetVisualDescendants().OfType<Button>().First(b => b.IsDefault);
            Assert.False(create.IsEnabled);

            name.Text = "Rear lamp";
            Assert.True(create.IsEnabled);
            Assert.Equal(Path.Combine(_parent, "Rear lamp.dcad"), viewModel.TargetFolder);
        }
        finally
        {
            dialog.Close();
        }
    }

    [AvaloniaFact]
    public async Task TheDialog_ReturnsTheFolder_OnlyOnCreate()
    {
        var owner = new Window();
        owner.Show();
        try
        {
            Assert.Equal(Path.Combine(_parent, "Headlamp.dcad"), await ClickAsync(owner, b => b.IsDefault));
            Assert.Null(await ClickAsync(owner, b => b.IsCancel));
        }
        finally
        {
            owner.Close();
        }
    }

    private async Task<string?> ClickAsync(Window owner, Func<Button, bool> which)
    {
        var dialog = new NewProjectDialog { DataContext = new NewProjectViewModel(_parent) { Name = "Headlamp" } };
        var result = dialog.ShowDialog<string?>(owner);
        dialog.GetVisualDescendants().OfType<Button>().First(which).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        return await result;
    }
}
