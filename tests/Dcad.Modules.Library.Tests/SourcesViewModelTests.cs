// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Modules.Library.Sources;
using Dcad.Sdk.Library;

namespace Dcad.Modules.Library.Tests;

/// <summary>LB-03: Settings ▸ Libraries over the library service.</summary>
public sealed class SourcesViewModelTests
{
    private static FakeLibraryService Service() =>
        new(FakeLibraryService.User("acme", "ACME vehicle"), FakeLibraryService.User(SourcesViewModel.MyLibraryId, "My library"), FakeLibraryService.Bundled());

    [Fact]
    public void Rows_AreTheSourcesInPriorityOrder_AndTheBundledOneIsFixed()
    {
        using var vm = new SourcesViewModel(Service());

        Assert.Equal(["ACME vehicle", "My library", "dcad base"], vm.Rows.Select(r => r.Name));
        var bundled = vm.Rows[^1];
        Assert.True(bundled.IsBundled);
        Assert.Equal(LibraryStrings.Bundled, bundled.Folder);
        bundled.IsEnabled = false;
        Assert.True(bundled.IsEnabled);
    }

    [Fact]
    public void TheSwitches_GoToTheService_AndTheRowFollows()
    {
        var service = Service();
        using var vm = new SourcesViewModel(service);
        var acme = vm.Rows[0];

        acme.IsEnabled = false;
        acme.ToggleLockCommand.Execute(null);

        Assert.False(service.Sources[0].Enabled);
        Assert.True(service.Sources[0].ReadOnly);
        Assert.False(acme.IsEnabled);
        Assert.True(acme.IsReadOnly);
    }

    [Fact]
    public void Moving_StaysAmongTheUserSources()
    {
        var service = Service();
        using var vm = new SourcesViewModel(service);

        vm.SelectedRow = vm.Rows[0];
        Assert.False(vm.MoveUpCommand.CanExecute(null));
        vm.MoveDownCommand.Execute(null);
        Assert.Equal(["My library", "ACME vehicle", "dcad base"], service.Sources.Select(s => s.Name));
        Assert.Same(vm.Rows[1], vm.SelectedRow);
        Assert.False(vm.MoveDownCommand.CanExecute(null)); // the bundled library stays last

        vm.SelectedRow = vm.Rows[^1];
        Assert.False(vm.MoveUpCommand.CanExecute(null));
        Assert.False(vm.RemoveCommand.CanExecute(null));
    }

    [Fact]
    public void Remove_AsksFirst_ThenForgetsTheSource()
    {
        var service = Service();
        using var vm = new SourcesViewModel(service);
        vm.SelectedRow = vm.Rows[0];

        vm.RemoveCommand.Execute(null);
        Assert.Equal(LibraryStrings.Format(LibraryStrings.RemoveConfirm, "ACME vehicle"), vm.RemoveQuestion);
        Assert.Equal(3, service.Sources.Count);

        vm.ConfirmRemoveCommand.Execute(null);
        Assert.Equal(["My library", "dcad base"], vm.Rows.Select(r => r.Name));
        Assert.Null(vm.PendingRemove);
        Assert.False(vm.IsError);
    }

    [Fact]
    public async Task AddFolder_ShowsTheServicesRefusal()
    {
        var service = Service();
        service.OnAdd = _ => new LibraryResult(false, "This folder is not a dcad library (no library.json).");
        using var vm = new SourcesViewModel(service, new Picker("/x/empty"));

        await vm.AddFolderCommand.ExecuteAsync(null);

        Assert.True(vm.IsError);
        Assert.Equal("This folder is not a dcad library (no library.json).", vm.Message);
    }

    [Fact]
    public void NewLibrary_SuggestsTheIdAndFolder_UntilTheIdIsTyped()
    {
        var service = Service();
        using var vm = new SourcesViewModel(service);

        vm.StartCreateCommand.Execute(null);
        vm.NewName = "Xưởng Đông Á";
        Assert.Equal("user.xuong-dong-a", vm.NewId);
        Assert.EndsWith(Path.Combine("dcad", "xuong-dong-a"), vm.NewFolder, StringComparison.Ordinal);

        vm.NewId = "user.workshop";
        vm.NewName = "Workshop parts";
        Assert.Equal("user.workshop", vm.NewId);

        vm.CreateCommand.Execute(null);
        Assert.False(vm.IsCreating);
        Assert.Equal("Workshop parts", vm.Rows[0].Name);
    }

    [Fact]
    public void NewLibrary_NeedsAName()
    {
        using var vm = new SourcesViewModel(Service());
        vm.StartCreateCommand.Execute(null);

        vm.CreateCommand.Execute(null);

        Assert.True(vm.IsCreating);
        Assert.Equal(LibraryStrings.NameRequired, vm.Message);
    }

    [Fact]
    public void Reset_KeepsMyLibraryAndTheBundledOne()
    {
        var service = Service();

        SourcesSettingsPage.ResetSources(service);

        Assert.Equal(["My library", "dcad base"], service.Sources.Select(s => s.Name));
    }

    [Fact]
    public void AChangeElsewhere_UpdatesTheRows_AndKeepsTheSelection()
    {
        var service = Service();
        using var vm = new SourcesViewModel(service);
        vm.SelectedRow = vm.Rows[1];

        service.CreateSource("/libs/new", "user.new", "New one");

        Assert.Equal("New one", vm.Rows[0].Name);
        Assert.Equal("My library", vm.SelectedRow?.Name);
    }

    private sealed class Picker(string? folder) : ISourcesShell
    {
        public Task<string?> PickFolderAsync(string title) => Task.FromResult(folder);

        public void OpenFolder(string path)
        {
        }
    }
}
