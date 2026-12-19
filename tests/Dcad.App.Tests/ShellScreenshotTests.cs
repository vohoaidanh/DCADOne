// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Dcad.App.Parts;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.App.Views;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Modules.Schematic.Navigation;
using Dcad.Modules.Schematic.Pages;

namespace Dcad.App.Tests;

/// <summary>
/// The U2 gate's screenshots (docs/ui/PLAN.md step template 5, acceptance.md U2): the real main window rendered by Skia
/// at 1920 × 1080 and 1366 × 768, light and dark, with no project (Welcome page) and with the headlamp sample open, for
/// the owner to compare with docs/ui/shell/shell.html. <c>DCAD_UI_SCREENSHOTS=1</c> writes them to docs/ui/shots/U2/ (where
/// acceptance.md keeps the screenshots of our own app);
/// otherwise a run renders them into a temporary folder and never writes into the repository.
/// </summary>
public sealed class ShellScreenshotTests
{
    private static string RepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "dcad.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("Could not find the repository root.");
    }

    private static void CopyFolder(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var file in Directory.GetFiles(from))
        {
            File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
        }

        foreach (var folder in Directory.GetDirectories(from))
        {
            CopyFolder(folder, Path.Combine(to, Path.GetFileName(folder)));
        }
    }

    [AvaloniaTheory]
    [InlineData(1920, 1080, false)]
    [InlineData(1920, 1080, true)]
    [InlineData(1366, 768, false)]
    [InlineData(1366, 768, true)]
    public void TheShell_IsCaptured_WithAndWithoutAProject(int width, int height, bool dark)
    {
        var root = RepoRoot();
        var output = Environment.GetEnvironmentVariable("DCAD_UI_SCREENSHOTS") == "1"
            ? Path.Combine(root, "docs", "ui", "shots", "U2")
            : Path.Combine(Path.GetTempPath(), "dcad-screenshots-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(output);
        var temp = Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString());
        var project = Path.Combine(temp, "headlamp.dcad");
        CopyFolder(Path.Combine(root, "samples", "headlamp.dcad"), project); // never opened from the repository itself

        var shell = new MainWindowViewModel(new AppSettingsStore(Path.Combine(temp, "settings.json")));
        var application = Avalonia.Application.Current!;
        var window = new MainWindow { DataContext = shell, Width = width, Height = height };
        var theme = dark ? "dark" : "light";
        try
        {
            (dark ? shell.SetThemeDarkCommand : shell.SetThemeLightCommand).Execute(null);
            window.Show();

            Save(window, Path.Combine(output, $"shell-welcome-{width}-{theme}.png"));

            shell.Session.OpenRecentCommand.Execute(project);
            Assert.NotNull(shell.Session.Store);
            Save(window, Path.Combine(output, $"shell-headlamp-{width}-{theme}.png"));
        }
        finally
        {
            window.Close();
            application.RequestedThemeVariant = ThemeVariant.Default; // the theme is app-wide: leave it as other tests expect
        }
    }

    /// <summary>
    /// CR-36 d…g, in the whole shell with a library on disk: a company frame is made, a title block put on it from the gallery, the frame
    /// used by a project, the block changed in the library, and the project brought up to date.
    /// </summary>
    [AvaloniaFact]
    public void ACompanyFrame_IsMade_Used_ChangedInTheLibrary_AndUpdatedInTheProject()
    {
        var output = Environment.GetEnvironmentVariable("DCAD_UI_SCREENSHOTS") == "1"
            ? Path.Combine(RepoRoot(), "docs", "ui", "shots", "CR36")
            : Path.Combine(Path.GetTempPath(), "dcad-screenshots-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(output);
        var temp = Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString());
        var settings = new AppSettingsStore(Path.Combine(temp, "settings.json"));
        using var library = new LibraryService(settings, defaultUserRoot: Path.Combine(temp, "user-library"), deleteFile: File.Delete);
        var shell = new MainWindowViewModel(settings, libraryService: library);
        Assert.Null(shell.Library.CreateSource(Path.Combine(temp, "library"), "acme.library", "ACME").Error);
        Assert.True(shell.Library.SaveTitleBlock("acme.library", Dcad.Core.Model.StandardTitleBlock.Create() with { Id = "acme/title", Description = "ACME title block" }).Succeeded);
        var blank = Dcad.Core.Model.PlotFrameDefaults.Shipped[Dcad.Core.Model.PlotFrameDefaults.DcadA3LandscapePlainId] with
        {
            Id = "acme/a3",
            Names = Dcad.Core.Collections.ValueDictionary.Create([new KeyValuePair<string, string>("en", "ACME A3")]),
        };
        Assert.True(shell.Library.SavePlotFrame("acme.library", blank).Succeeded);
        var store = new DocumentStore(Dcad.Core.Model.ProjectDocument.Create("Excavator", DateTimeOffset.UtcNow), new CommandContext(shell.Library.Catalog));
        shell.Session.Store = store;
        var page = new Dcad.Core.Model.Sheet { Id = Dcad.Core.SheetId.New(), Number = 1, Title = "Power supply", PlotFrameId = Dcad.Core.Model.PlotFrameDefaults.A3LandscapeId };
        Assert.True(store.Execute(new Dcad.Core.Commands.Sheets.AddSheet(page)).Succeeded);
        var window = new MainWindow { DataContext = shell, Width = 1500, Height = 940 };
        try
        {
            window.Show();

            // Made: the block goes from the gallery onto the frame, and the frame is saved.
            shell.CommandLine.Invoke("EDITPLOTFRAME acme/a3");
            Save(window, Path.Combine(output, "frame-editor-start.png"));
            var frame = Assert.IsType<Dcad.Modules.Library.PlotFrames.Editor.PlotFrameEditorViewModel>(
                window.GetVisualDescendants().OfType<Dcad.Modules.Library.Frames.DrawingEditorView>().Single().DataContext);
            shell.CommandLine.Invoke("FRAMEEDIT titleblock");
            frame.BlockGallery.Take(frame.BlockGallery.Cards.Single(c => c.Id == "acme/title"));
            frame.Drawing.Move(new Point2(330, 30), Dcad.Drawing.ToolModifiers.None, 1);
            Save(window, Path.Combine(output, "frame-editor-gallery.png"));
            frame.Drawing.Press(new Point2(330, 30), Dcad.Drawing.ToolModifiers.None, 1);
            shell.CommandLine.Invoke("FRAMEEDIT expressions");
            Save(window, Path.Combine(output, "frame-editor-expressions.png"));
            Assert.True(shell.Ribbon.FindItem("FE-EXPRESSIONS")?.IsChecked);
            shell.CommandLine.Invoke("FRAMEEDIT save");
            Assert.Equal("acme/title", shell.Library.PlotFrames.Single(f => f.Id == "acme/a3").TitleBlocks.Single().Block.Id);

            // Used by the project.
            Assert.Null(PlotFrameChange.Plan(store, shell.Library.PlotFrames.Single(f => f.Id == "acme/a3"), [page.Id]).Apply(store, "use", moveInside: false, alsoForNewPages: true));

            // Changed in the library: a double click on the block opens it there; its save reaches the library's frame.
            Assert.True(frame.OpenAt(new Point2(330, 30)));
            Dispatcher.UIThread.RunJobs();
            var block = Assert.IsType<Dcad.Modules.Library.TitleBlocks.TitleBlockEditorViewModel>(
                window.GetVisualDescendants().OfType<Dcad.Modules.Library.Frames.DrawingEditorView>().Single(v => v.IsEffectivelyVisible).DataContext);
            block.Session.Apply(Dcad.Modules.Library.TitleBlocks.TitleBlockEdits.Description("ACME title block, rev 2"));
            Save(window, Path.Combine(output, "title-block-editor.png"));
            shell.CommandLine.Invoke("FRAMEEDIT save");
            Assert.Equal("ACME title block, rev 2", shell.Library.PlotFrames.Single(f => f.Id == "acme/a3").TitleBlocks.Single().Block.Description);
            Assert.Equal("ACME title block, rev 2", frame.Frame.TitleBlocks.Single().Block.Description);
            Assert.False(frame.IsDirty);
            Assert.Equal("ACME title block", store.Current.PlotFrames["acme/a3"].TitleBlocks.Single().Block.Description); // the project waits to be asked

            // Updated in the project.
            shell.CommandLine.Invoke("PLOTFRAMES");
            Dispatcher.UIThread.RunJobs();
            var frames = Assert.IsType<Dcad.Modules.Library.PlotFrames.PlotFramesViewModel>(window.GetVisualDescendants().OfType<Dcad.Modules.Library.PlotFrames.PlotFramesView>().Single().DataContext);
            frames.Selected = frames.Cards.Single(c => c.Id == "acme/a3");
            Assert.Equal(1, frames.UpdateCount);
            Save(window, Path.Combine(output, "plot-frames.png"));
            var more = window.GetVisualDescendants().OfType<Button>().Single(b => b.IsEffectivelyVisible && b.Flyout is MenuFlyout { Placement: PlacementMode.BottomEdgeAlignedLeft } && b.Content is "⋯");
            more.Flyout!.ShowAt(more);
            Dispatcher.UIThread.RunJobs();
            var items = ((MenuFlyout)more.Flyout).Items.OfType<MenuItem>().ToList();
            Assert.Contains(items, i => i.Header is "Delete from ACME" && i.Command is not null && i.IsEnabled); // the menu reads the page, not the list
            Save(window, Path.Combine(output, "plot-frames-menu.png"));
            more.Flyout.Hide();
            var dialog = new PlotFrameDialog { DataContext = new PlotFrameDialogViewModel(store, shell.Library.PlotFrames, new Dictionary<string, string> { ["acme.library"] = "ACME" }, page.Id, "en", titleBlocks: shell.Library.TitleBlocks) };
            dialog.Show();
            Save(dialog, Path.Combine(output, "plot-frame-dialog.png"));
            dialog.Close();
            frames.UpdateAllCommand.Execute(null);
            Assert.Equal("ACME title block, rev 2", store.Current.PlotFrames["acme/a3"].TitleBlocks.Single().Block.Description);
            Assert.False(frames.HasUpdates);
            frames.SelectedTab = 1;
            Save(window, Path.Combine(output, "title-blocks.png"));

            // A shipped frame opens to be looked at.
            shell.CommandLine.Invoke("EDITPLOTFRAME dcad/a3-cover");
            Save(window, Path.Combine(output, "frame-read-only.png"));
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>F6: a Device list page of the trial machine, and Promote to library for a part made in the project.</summary>
    [AvaloniaFact]
    public void TheDeviceListPage_AndThePromoteDialog_AreCaptured()
    {
        var root = RepoRoot();
        var output = Environment.GetEnvironmentVariable("DCAD_UI_SCREENSHOTS") == "1"
            ? Path.Combine(root, "docs", "ui", "shots", "F6")
            : Path.Combine(Path.GetTempPath(), "dcad-screenshots-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(output);
        var temp = Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString());
        var project = Path.Combine(temp, "machine-24v.dcad");
        CopyFolder(Path.Combine(root, "samples", "machine-24v.dcad"), project);
        var settings = new AppSettingsStore(Path.Combine(temp, "settings.json"));
        using var library = new LibraryService(settings, defaultUserRoot: Path.Combine(temp, "user-library"), deleteFile: File.Delete);
        var shell = new MainWindowViewModel(settings, libraryService: library);
        Assert.Null(shell.Library.CreateSource(Path.Combine(temp, "library"), "acme.library", "ACME").Error);
        var window = new MainWindow { DataContext = shell, Width = 1500, Height = 940 };
        try
        {
            window.Show();
            shell.Session.OpenRecentCommand.Execute(project);
            shell.CommandLine.Invoke("NEWDEVICELIST");
            Save(window, Path.Combine(output, "device-list-page.png"));
            Assert.Contains(SchematicPages.For(shell.Host).Active!.Scene.Items.OfType<Dcad.Canvas.Rendering.TextRenderItem>(), t => t.Text == "Device list");

            var store = shell.Session.Store!;
            var part = store.Current.LocalParts.Values.First() with { Id = PartId.Parse("project/valve-block"), Description = "Valve block, own design", SourceLibrary = null };
            Assert.True(store.Execute(new Dcad.Core.Commands.Parts.AddLocalPart(part)).Succeeded);
            var promote = new Dcad.Modules.Library.Upkeep.PromoteViewModel(shell.Host);
            var dialog = new Dcad.Modules.Library.Upkeep.PromoteDialog { DataContext = promote };
            dialog.Show();
            Save(dialog, Path.Combine(output, "promote.png"));
            promote.PromoteCommand.Execute(null);
            Assert.False(dialog.IsVisible);
            Assert.Equal("acme.library", shell.Library.SourceOf(part.Id)); // on disk, and read again
            Assert.Equal("acme.library", store.Current.LocalParts[part.Id].SourceLibrary);
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>CR-46: the title block editor with its Fields list, and the form of a field of one's own.</summary>
    [AvaloniaFact]
    public void TheTitleBlockFields_AreCaptured()
    {
        var root = RepoRoot();
        var output = Environment.GetEnvironmentVariable("DCAD_UI_SCREENSHOTS") == "1"
            ? Path.Combine(root, "docs", "ui", "shots", "CR46")
            : Path.Combine(Path.GetTempPath(), "dcad-screenshots-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(output);
        var temp = Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString());
        var shell = new MainWindowViewModel(new AppSettingsStore(Path.Combine(temp, "settings.json")));
        var serial = new Dcad.Core.Model.FrameField
        {
            Key = "Serial",
            Names = Dcad.Core.Collections.ValueDictionary.Create([new KeyValuePair<string, string>("en", "Serial no. from")]),
            Owner = Dcad.Core.Model.FieldOwner.ProjectThenPage,
        };
        var block = Dcad.Core.Model.StandardTitleBlock.Create() with { Id = "acme/title", OwnFields = [serial] };
        var session = new Dcad.Modules.Library.TitleBlocks.TitleBlockEditSession(block, new Dcad.Modules.Library.PlotFrames.PlotFrameTarget("acme", "My library"));
        var editor = new Dcad.Modules.Library.TitleBlocks.TitleBlockEditorViewModel(shell.Host, session);
        var window = new Window { Width = 1400, Height = 860, Content = new Dcad.Modules.Library.Frames.DrawingEditorView { DataContext = editor } };
        try
        {
            window.Show();
            var customer = editor.FieldList.Rows.Single(r => r.Field?.Key == Dcad.Core.Model.FrameFields.Customer);
            editor.FieldList.ToggleCommand.Execute(customer);
            editor.FieldList.ToggleCommand.Execute(editor.FieldList.Rows.Single(r => r.Field?.Key == "Serial"));
            editor.Drawing.Press(new Point2(63.5, 8.5), Dcad.Drawing.ToolModifiers.None, 0.5);
            Save(window, Path.Combine(output, "title-block-fields.png"));
            editor.FieldList.OpenFormCommand.Execute(null);
            Save(window, Path.Combine(output, "title-block-own-field.png"));
            Assert.Contains(window.GetVisualDescendants().OfType<CheckBox>(), c => c.IsChecked == true);
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>CR-46: a page's properties - the fields its plot frame prints - in the column and in the dialog.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void PageProperties_AreCaptured(bool dark)
    {
        var root = RepoRoot();
        var output = Environment.GetEnvironmentVariable("DCAD_UI_SCREENSHOTS") == "1"
            ? Path.Combine(root, "docs", "ui", "shots", "CR46")
            : Path.Combine(Path.GetTempPath(), "dcad-screenshots-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(output);
        var temp = Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString());
        var project = Path.Combine(temp, "machine-24v.dcad");
        CopyFolder(Path.Combine(root, "samples", "machine-24v.dcad"), project);

        var shell = new MainWindowViewModel(new AppSettingsStore(Path.Combine(temp, "settings.json")));
        var application = Avalonia.Application.Current!;
        var window = new MainWindow { DataContext = shell, Width = 1280, Height = 900 };
        var theme = dark ? "dark" : "light";
        try
        {
            (dark ? shell.SetThemeDarkCommand : shell.SetThemeLightCommand).Execute(null);
            window.Show();
            shell.Session.OpenRecentCommand.Execute(project);
            var store = shell.Session.Store!;
            var sheet = store.Current.Sheets.Values.OrderBy(s => s.Number).First();
            Assert.True(store.Execute(new Dcad.Core.Commands.Sheets.UpdateSheet(sheet with
            {
                Title = "Hydraulic power unit, main pump, solenoid valves and all the pressure switches of the boom and the outriggers",
                TitleBlock = Dcad.Core.Collections.ValueDictionary.Create([
                    new KeyValuePair<string, string>("CreatedBy", "A. Nguyen"), new("CreatedDate", "2026-12-10"), new("DocumentNumber", "DWG-2026-042-E"), new("Zone", "Boom")]),
            })).Succeeded);
            shell.ShowNavTabCommand.Execute(shell.NavTabs.Single(t => t.Id == "schematic.project"));
            shell.ProjectTab.SelectedSheet = shell.ProjectTab.Sheets.First();
            Save(window, Path.Combine(output, $"page-column-{theme}.png"));
            Assert.Contains(shell.Properties.Sections, s => s.Title == Dcad.Sdk.Library.FrameFieldNames.Of(Dcad.Core.Model.FieldGroup.SignOff));

            var dialog = new PagePropertiesDialog { DataContext = new PagePropertiesViewModel(store, sheet.Id, shell.Library.PlotFrames), Width = 740, Height = 620 };
            dialog.Show();
            dialog.GetVisualDescendants().OfType<TabControl>().First().SelectedIndex = 1;
            Save(dialog, Path.Combine(output, $"page-dialog-{theme}.png"));
            dialog.Close();
        }
        finally
        {
            window.Close();
            application.RequestedThemeVariant = ThemeVariant.Default;
        }
    }

    /// <summary>CR-45: the left column's navigators, light and dark: Devices with one device opened, then Project.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheNavigators_AreCaptured(bool dark)
    {
        var root = RepoRoot();
        var output = Environment.GetEnvironmentVariable("DCAD_UI_SCREENSHOTS") == "1"
            ? Path.Combine(root, "docs", "ui", "shots", "CR45")
            : Path.Combine(Path.GetTempPath(), "dcad-screenshots-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(output);
        var temp = Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString());
        var project = Path.Combine(temp, "headlamp.dcad");
        CopyFolder(Path.Combine(root, "samples", "headlamp.dcad"), project);

        var shell = new MainWindowViewModel(new AppSettingsStore(Path.Combine(temp, "settings.json")));
        var application = Avalonia.Application.Current!;
        var window = new MainWindow { DataContext = shell, Width = 1000, Height = 900 };
        var theme = dark ? "dark" : "light";
        try
        {
            (dark ? shell.SetThemeDarkCommand : shell.SetThemeLightCommand).Execute(null);
            window.Show();
            shell.Session.OpenRecentCommand.Execute(project);
            shell.ShowNavTabCommand.Execute(shell.NavTabs.Single(t => t.Id == "schematic.design"));
            Dispatcher.UIThread.RunJobs();
            var view = Assert.Single(window.GetVisualDescendants().OfType<DesignTabView>());
            var devices = Assert.IsType<DesignTabViewModel>(view.DataContext);
            Save(window, Path.Combine(output, $"devices-{theme}.png"));

            // The segments stand on one line in a column of the default width.
            var segments = view.GetVisualDescendants().OfType<ListBox>().Single(l => l.Classes.Contains("segments"));
            Assert.Single(segments.GetVisualDescendants().OfType<ListBoxItem>().Select(i => i.Bounds.Y).Distinct());

            var relay = devices.Groups.SelectMany(g => g.Devices).Single(d => d.Tag == "K1");
            devices.SelectedDevice = relay;
            relay.IsExpanded = true;
            devices.Groups[0].IsExpanded = false;
            devices.SearchText = "r";
            Save(window, Path.Combine(output, $"devices-open-{theme}.png"));

            shell.ShowNavTabCommand.Execute(shell.NavTabs.Single(t => t.Id == "schematic.project"));
            Save(window, Path.Combine(output, $"project-{theme}.png"));
        }
        finally
        {
            window.Close();
            application.RequestedThemeVariant = ThemeVariant.Default;
        }
    }

    [AvaloniaFact]
    public void TheNewProjectDialog_IsCaptured()
    {
        var output = Environment.GetEnvironmentVariable("DCAD_UI_SCREENSHOTS") == "1"
            ? Path.Combine(RepoRoot(), "docs", "ui", "shots", "U3")
            : Path.Combine(Path.GetTempPath(), "dcad-screenshots-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(output);
        var dialog = new NewProjectDialog { DataContext = new NewProjectViewModel(output) };
        try
        {
            dialog.Show();
            Save(dialog, Path.Combine(output, "new-project-dialog.png"));
            Assert.True(File.Exists(Path.Combine(output, "new-project-dialog.png")));
        }
        finally
        {
            dialog.Close();
        }
    }

    /// <summary>U3.2: a page placed through the module, the same way the user does: relay coil and contact, a lamp and a wire,
    /// then a symbol in hand with the Tool tab, then the Parts tab.</summary>
    /// <summary>S3 c (D-67, D-69): the Library Manager over the sample, taking the whole width; a symbol selected too.</summary>
    [AvaloniaFact]
    public void TheLibraryManager_IsCaptured()
    {
        var root = RepoRoot();
        var output = Environment.GetEnvironmentVariable("DCAD_UI_SCREENSHOTS") == "1"
            ? Path.Combine(root, "docs", "ui", "shots", "S3")
            : Path.Combine(Path.GetTempPath(), "dcad-screenshots-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(output);
        var temp = Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString());
        var project = Path.Combine(temp, "headlamp.dcad");
        CopyFolder(Path.Combine(root, "samples", "headlamp.dcad"), project);

        var shell = new MainWindowViewModel(new AppSettingsStore(Path.Combine(temp, "settings.json")));
        var window = new MainWindow { DataContext = shell, Width = 1600, Height = 900 };
        try
        {
            window.Show();
            shell.Session.OpenRecentCommand.Execute(project);
            Dispatcher.UIThread.RunJobs();
            shell.CommandLine.Invoke("LIBRARY");
            Dispatcher.UIThread.RunJobs();
            var view = Assert.Single(window.GetVisualDescendants().OfType<Dcad.Modules.Library.Browser.LibraryManagerView>());
            var vm = Assert.IsType<Dcad.Modules.Library.Browser.LibraryManagerViewModel>(view.DataContext);
            vm.State.SearchText = "relay";
            Dispatcher.UIThread.RunJobs();
            Save(window, Path.Combine(output, "library-manager-parts.png"));

            vm.Details.SelectedSection = vm.Details.Sections.FirstOrDefault(s => s.Id == "functions");
            Dispatcher.UIThread.RunJobs();
            Save(window, Path.Combine(output, "library-manager-functions.png"));

            vm.State.SearchText = string.Empty;
            vm.IsSymbols = true;
            Dispatcher.UIThread.RunJobs();
            Save(window, Path.Combine(output, "library-manager-symbols.png"));
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>CR-41: the symbol groups arranged on the Library page, with the real libraries: a group, a symbol moved and one hidden,
    /// Undo of the page's own, the move dialog, dark, and Ctrl+S.</summary>
    [AvaloniaFact]
    public void TheSymbolGroups_AreArranged_AndCaptured()
    {
        var root = RepoRoot();
        var output = Environment.GetEnvironmentVariable("DCAD_UI_SCREENSHOTS") == "1"
            ? Path.Combine(root, "docs", "ui", "shots", "CR42")
            : Path.Combine(Path.GetTempPath(), "dcad-screenshots-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(output);
        var temp = Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString());
        var settings = new AppSettingsStore(Path.Combine(temp, "settings.json"));
        var shell = new MainWindowViewModel(settings, libraryService: new LibraryService(settings, defaultUserRoot: Path.Combine(temp, "user-library")));
        var window = new MainWindow { DataContext = shell, Width = 1600, Height = 900 };
        try
        {
            window.Show();
            shell.CommandLine.Invoke("LIBRARY");
            Dispatcher.UIThread.RunJobs();
            var view = Assert.Single(window.GetVisualDescendants().OfType<Dcad.Modules.Library.Browser.LibraryManagerView>());
            var vm = Assert.IsType<Dcad.Modules.Library.Browser.LibraryManagerViewModel>(view.DataContext);
            vm.IsSymbols = true;
            Assert.Empty(shell.Library.Problems);
            Assert.True(shell.Library.CreateSource(Path.Combine(temp, "my-library"), "acme.schematic", "ACME schematic").Succeeded);
            Dispatcher.UIThread.RunJobs();
            var fuse = vm.State.Index.Symbols.First(s => s.Symbol?.Id.Value == "dcad.iec/io-block-4-ai");
            Assert.True(vm.Arranging.Move(fuse.Symbol!, SymbolGroupId.Parse("dcad/sensors"))); // written at once: the page with one custom place
            vm.State.Selected = vm.State.Index.Symbols.First(s => s.Id == fuse.Id);
            vm.State.Scope = new Dcad.Modules.Library.Catalog.LibraryScope(null, "dcad/sensors");
            vm.State.Selected = vm.State.Index.Symbols.First(s => s.Id == fuse.Id);
            Dispatcher.UIThread.RunJobs();
            Save(window, Path.Combine(output, "library-symbols.png"));
            RightClickAGroup(window, view, vm, output);
            vm.ShowPartsCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            Save(window, Path.Combine(output, "library-parts.png"));
            vm.ShowSymbolsCommand.Execute(null);
            vm.ShowCardsCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            Save(window, Path.Combine(output, "library-cards.png"));

            vm.ShowGroupsCommand.Execute(null);
            Assert.True(vm.Arranging.IsActive);
            vm.Arranging.ShowGroup("dcad/protection");
            vm.ShowListCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            Save(window, Path.Combine(output, "library-arrange-group.png"));

            var lamp = vm.State.Index.Symbols.First(s => s.Symbol?.Id.Value == "dcad.iec/fuse");
            Assert.True(vm.Arranging.Move(lamp.Symbol!, SymbolGroupId.Parse("dcad/sensors")));
            vm.Arranging.Hide(vm.State.Index.Symbols.First(s => s.Symbol is not null).Symbol!, hidden: true);
            vm.State.Scope = new Dcad.Modules.Library.Catalog.LibraryScope(null, "dcad/sensors");
            vm.State.Selected = vm.State.Index.Symbols.First(s => s.Symbol?.Id.Value == "dcad.iec/fuse");
            Dispatcher.UIThread.RunJobs();
            Assert.True(shell.CanUndo); // the page's own steps, not the project's
            Assert.Equal(2, vm.Arranging.Changes);
            Save(window, Path.Combine(output, "library-arrange.png"));
            shell.UndoCommand.Execute(null);
            Assert.Equal(1, vm.Arranging.Changes);

            vm.MoveToGroupAction.Run();
            Dispatcher.UIThread.RunJobs();
            Save(window, Path.Combine(output, "library-move-to-group.png"));
            vm.Arranging.Moving!.CancelCommand.Execute(null);

            shell.SetThemeDarkCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            Save(window, Path.Combine(output, "library-arrange-dark.png"));
            shell.SaveCommand.Execute(null); // Ctrl+S: the groups, not the project
            Dispatcher.UIThread.RunJobs();
            Assert.False(vm.IsDirty);
            Assert.True(File.Exists(Path.Combine(temp, "my-library", "symbol-groups.json")));
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>CR-44: the menu by a real right click, a name typed in the tree.</summary>
    private static void RightClickAGroup(Window window, Control view, Dcad.Modules.Library.Browser.LibraryManagerViewModel vm, string output)
    {
        var tree = view.GetVisualDescendants().OfType<TreeView>().Single();
        Control Label(string text) => tree.GetVisualDescendants().OfType<TextBlock>().First(t => t.Text == text && t.IsEffectivelyVisible);
        ContextMenu Open(string text)
        {
            var at = Label(text).TranslatePoint(new Point(5, 5), window)!.Value;
            window.MouseDown(at, MouseButton.Right);
            window.MouseUp(at, MouseButton.Right);
            Dispatcher.UIThread.RunJobs();
            return window.GetVisualDescendants().OfType<ContextMenu>().Single(m => m.IsOpen);
        }

        var shown = vm.State.Scope;
        var menu = Open("Protection");
        Assert.Equal(shown, vm.State.Scope); // the page shows what it did
        Save(window, Path.Combine(output, "library-group-menu.png"));
        var first = menu.GetVisualDescendants().OfType<MenuItem>().First();
        var on = first.TranslatePoint(new Point(10, 8), window)!.Value;
        window.MouseDown(on, MouseButton.Left);
        window.MouseUp(on, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        Assert.IsType<TextBox>(window.FocusManager!.GetFocusedElement());
        window.KeyTextInput("Blade fuses");
        Dispatcher.UIThread.RunJobs();
        Save(window, Path.Combine(output, "library-group-new.png"));
        window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        Dispatcher.UIThread.RunJobs();
        Assert.NotNull(Label("Blade fuses"));
        Assert.False(vm.IsError);
        Assert.Equal(shown, vm.State.Scope);
    }

    /// <summary>Step R (CR-16; before it, the evidence): the Library page and the component editor over the trial drawing's parts - a relay drawn by shared symbols,
    /// an ECU with no drawing yet, a valve.</summary>
    [AvaloniaFact]
    public void TheComponentEditor_IsCaptured()
    {
        var root = RepoRoot();
        var output = Environment.GetEnvironmentVariable("DCAD_UI_SCREENSHOTS") == "1"
            ? Path.Combine(root, "docs", "ui", "shots", "S4R")
            : Path.Combine(Path.GetTempPath(), "dcad-screenshots-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(output);
        var temp = Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString());
        var project = Path.Combine(temp, "machine-24v.dcad");
        CopyFolder(Path.Combine(root, "samples", "machine-24v.dcad"), project);

        var shell = new MainWindowViewModel(new AppSettingsStore(Path.Combine(temp, "settings.json")));
        var window = new MainWindow { DataContext = shell, Width = 1600, Height = 900 };
        try
        {
            window.Show();
            shell.Session.OpenRecentCommand.Execute(project);
            Dispatcher.UIThread.RunJobs();
            shell.CommandLine.Invoke("LIBRARY");
            Dispatcher.UIThread.RunJobs();
            Save(window, Path.Combine(output, "library.png"));
            shell.CommandLine.Invoke("EDITPART ref/relay-micro-24v-co-10a");
            Dispatcher.UIThread.RunJobs();
            Save(window, Path.Combine(output, "component-editor-relay.png"));
            shell.CommandLine.Invoke("EDITPART ref/controller-mobile-50");
            Dispatcher.UIThread.RunJobs();
            Save(window, Path.Combine(output, "component-editor-ecu.png"));
            shell.CommandLine.Invoke("PARTEDIT pinsgroup"); // D-97: the 50 pins drawn by I/O group
            Dispatcher.UIThread.RunJobs();
            Save(window, Path.Combine(output, "component-editor-ecu-groups.png"));
            // D-100: the New component gallery, on the relay type.
            var start = new Dcad.Modules.Library.PartEditor.Editor.NewPartViewModel(shell.Host);
            start.SelectStartCommand.Execute(start.Starts.Single(c => c.Start.Id == "relay"));
            var gallery = new Dcad.Modules.Library.PartEditor.Views.NewPartDialog { DataContext = start, Width = 980, Height = 640 };
            gallery.Show();
            Dispatcher.UIThread.RunJobs();
            Save(gallery, Path.Combine(output, "new-component.png"));
            gallery.Close();
            shell.CommandLine.Invoke("EDITPART ref/solenoid-valve-24v-1.5a");
            Dispatcher.UIThread.RunJobs();
            Save(window, Path.Combine(output, "component-editor-valve.png"));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void ThePlacing_IsCaptured()
    {
        var root = RepoRoot();
        var output = Environment.GetEnvironmentVariable("DCAD_UI_SCREENSHOTS") == "1"
            ? Path.Combine(root, "docs", "ui", "shots", "U3")
            : Path.Combine(Path.GetTempPath(), "dcad-screenshots-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(output);
        var temp = Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString());
        var project = Path.Combine(temp, "headlamp.dcad");
        CopyFolder(Path.Combine(root, "samples", "headlamp.dcad"), project);

        var shell = new MainWindowViewModel(new AppSettingsStore(Path.Combine(temp, "settings.json")));
        var window = new MainWindow { DataContext = shell, Width = 1366, Height = 768 };
        try
        {
            window.Show();
            shell.Session.OpenRecentCommand.Execute(project);
            Dispatcher.UIThread.RunJobs();
            shell.CommandLine.Invoke("NEWSHEET");
            Dispatcher.UIThread.RunJobs();
            var page = SchematicPages.For(shell.Host).Active!;
            page.State.Viewport = page.State.Viewport with { Zoom = 6, Center = new Dcad.Core.Point2(70, 60) };

            void Click(double x, double y)
            {
                page.PointerMove(new Dcad.Core.Point2(x, y));
                page.PointerDown(new Dcad.Core.Point2(x, y));
                page.PointerUp(new Dcad.Core.Point2(x, y));
            }

            var relay = Dcad.Core.PartId.Parse("generic/micro-relay-5pin");
            page.UsePlacePart(relay);
            Click(25, 70);
            page.Cancel();
            var k = shell.Session.Store!.Current.Devices.Values.Single(d => Dcad.Core.Model.DeviceParts.MainId(d) == relay && !d.Tag.Equals("K1", StringComparison.Ordinal));
            page.UsePlaceDevice(k.Id);
            Click(75, 80);
            page.UsePlacePart(Dcad.Core.PartId.Parse("generic/lamp-h7-12v-55w"));
            Click(105, 60);
            page.PointerMove(new Dcad.Core.Point2(55, 40));
            Save(window, Path.Combine(output, "placing-ghost-and-tool-tab.png"));

            page.PlacementRotate();
            page.PlacementRotate();
            page.PointerMove(new Dcad.Core.Point2(55, 40));
            page.Cancel();
            shell.Host.ShowNavigationTab(DesignTab.TabId);
            Save(window, Path.Combine(output, "placed-and-devices-tab.png"));

            // U3.3: the lamp dragged by its body.
            page.UseSelect();
            page.PointerDown(new Dcad.Core.Point2(112.5, 60));
            page.PointerMove(new Dcad.Core.Point2(127.5, 35));
            Save(window, Path.Combine(output, "dragging-a-symbol.png"));
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>U3.4: the sample's first page with a wire selected: its route, number, grips, the Properties of a wire, and the wire tool's Tool tab.</summary>
    [AvaloniaFact]
    public void TheWires_AreCaptured()
    {
        var root = RepoRoot();
        var output = Environment.GetEnvironmentVariable("DCAD_UI_SCREENSHOTS") == "1"
            ? Path.Combine(root, "docs", "ui", "shots", "U3")
            : Path.Combine(Path.GetTempPath(), "dcad-screenshots-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(output);
        var temp = Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString());
        var project = Path.Combine(temp, "headlamp.dcad");
        CopyFolder(Path.Combine(root, "samples", "headlamp.dcad"), project);

        var shell = new MainWindowViewModel(new AppSettingsStore(Path.Combine(temp, "settings.json")));
        var window = new MainWindow { DataContext = shell, Width = 1366, Height = 768 };
        try
        {
            window.Show();
            shell.Session.OpenRecentCommand.Execute(project);
            Dispatcher.UIThread.RunJobs();
            var page = SchematicPages.For(shell.Host).Active!;
            page.State.Viewport = page.State.Viewport with { Zoom = 5, Center = new Dcad.Core.Point2(120, 90) };
            var wire = page.Scene.Items.OfType<Dcad.Canvas.Rendering.WireRenderItem>().First(w => w.Points.Count > 3);
            page.State.ReplaceSelection([wire.Owner]);
            Save(window, Path.Combine(output, "wire-selected-grips-and-properties.png"));

            page.State.ClearSelection();
            page.UseWire();
            var free = page.Scene.Items.OfType<Dcad.Canvas.Rendering.PinMarkerRenderItem>().First(p => !p.Connected);
            page.PointerDown(free.Position);
            page.PointerMove(new Dcad.Core.Point2(free.Position.X + 40, free.Position.Y + 25));
            Save(window, Path.Combine(output, "wire-tool-route-and-tool-tab.png"));
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>CR-22: the Text properties dialog over a tag of the sample, light and dark, with its preview.</summary>
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheTextPropertiesDialog_IsCaptured(bool dark)
    {
        var root = RepoRoot();
        var output = Environment.GetEnvironmentVariable("DCAD_UI_SCREENSHOTS") == "1"
            ? Path.Combine(root, "docs", "ui", "shots", "CR22")
            : Path.Combine(Path.GetTempPath(), "dcad-screenshots-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(output);
        var temp = Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString());
        var project = Path.Combine(temp, "headlamp.dcad");
        CopyFolder(Path.Combine(root, "samples", "headlamp.dcad"), project);

        var shell = new MainWindowViewModel(new AppSettingsStore(Path.Combine(temp, "settings.json")));
        var application = Avalonia.Application.Current!;
        application.RequestedThemeVariant = dark ? Avalonia.Styling.ThemeVariant.Dark : Avalonia.Styling.ThemeVariant.Light;
        var window = new MainWindow { DataContext = shell, Width = 1366, Height = 768 };
        Window? dialog = null;
        try
        {
            window.Show();
            shell.Session.OpenRecentCommand.Execute(project);
            Dispatcher.UIThread.RunJobs();
            var page = SchematicPages.For(shell.Host).Active!;
            var tag = page.Scene.Items.OfType<Dcad.Canvas.Rendering.SymbolTextRenderItem>().First(t => t.Kind == Dcad.Canvas.Rendering.SymbolTextKind.Tag);
            var model = new Dcad.Modules.Schematic.Pages.TextStyleViewModel(page.TextPropertiesAt(tag.Bounds.Centre)!)
            {
                HeightText = "3.5",
                FontIndex = 3,
                Bold = true,
                Mask = true,
                Frame = true,
                Color = 0x0050C0,
            };
            dialog = new Dcad.Modules.Schematic.Pages.TextStyleDialog { DataContext = model };
            dialog.Show();
            Dispatcher.UIThread.RunJobs();
            Save(dialog, Path.Combine(output, dark ? "text-properties-dark.png" : "text-properties-light.png"));
        }
        finally
        {
            dialog?.Close();
            window.Close();
            application.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Default;
        }
    }

    private static void Save(Window window, string path)
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        using var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        Assert.Equal((int)window.Width, frame.PixelSize.Width);
        frame.Save(path, new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
        Assert.True(new FileInfo(path).Length > 0);
    }
}
