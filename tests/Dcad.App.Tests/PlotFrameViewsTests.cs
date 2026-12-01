// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Avalonia.Headless.XUnit;
using Dcad.App.Parts;
using Dcad.App.Settings;
using Dcad.App.ViewModels;
using Dcad.Canvas.Avalonia;
using Dcad.Core;
using Dcad.Core.Commands;
using Dcad.Core.Model;
using Dcad.Modules.Library.PlotFrames;
using Dcad.Modules.Library.PlotFrames.Editing;
using Dcad.Modules.Library.PlotFrames.Editor;

namespace Dcad.App.Tests;

/// <summary>CR-34 T3: the views of the page of templates and its form load, bind and draw (the logic is tested in the module's own tests).</summary>
public sealed class PlotFrameViewsTests
{
    private static MainWindowViewModel Shell()
    {
        var shell = new MainWindowViewModel(
            new AppSettingsStore(Path.Combine(Path.GetTempPath(), "dcad-app-tests", Guid.NewGuid().ToString(), "settings.json")),
            libraryService: new FixedLibraryService(TestParts.Catalog));
        shell.Session.Store = new DocumentStore(ProjectDocument.Create("Views", DateTimeOffset.UtcNow), new CommandContext(TestParts.Catalog));
        return shell;
    }

    [AvaloniaFact]
    public void ThePage_LoadsItsView_AndEveryCardHasAPicture()
    {
        var shell = Shell();
        using var page = new PlotFramesViewModel(shell.Host, "en");
        var view = new PlotFramesView { DataContext = page };

        Assert.NotEmpty(page.Cards);
        Assert.All(page.Cards, card => Assert.True(card.Thumbnail.PixelSize.Width > 0));
        Assert.NotNull(view);
    }

    /// <summary>CR-36 b: the New plot frame dialog loads, and its preview follows the chosen start.</summary>
    [AvaloniaFact]
    public void TheNewFrameDialog_Loads_AndItsPreviewFollowsTheStart()
    {
        var shell = Shell();
        var wizard = new Dcad.Modules.Library.PlotFrames.Creation.NewPlotFrameViewModel(shell.Host, language: "en");
        var dialog = new Dcad.Modules.Library.PlotFrames.Creation.NewPlotFrameDialog { DataContext = wizard };

        var landscape = Assert.IsType<Avalonia.Media.Imaging.Bitmap>(wizard.Preview);
        wizard.SelectedStart = wizard.Starts.First(s => s.IsBlank && s.Frame.Format.Orientation == PaperOrientation.Portrait);
        var portrait = Assert.IsType<Avalonia.Media.Imaging.Bitmap>(wizard.Preview);

        Assert.True(landscape.PixelSize.Width > landscape.PixelSize.Height);
        Assert.True(portrait.PixelSize.Height > portrait.PixelSize.Width);
        Assert.All(wizard.Starts, s => Assert.NotNull(s.Thumbnail));
        Assert.NotNull(dialog);
    }

    [AvaloniaFact]
    public void TheTitleBlockEditor_LoadsTheSameView()
    {
        var shell = Shell();
        var key = Dcad.Modules.Library.TitleBlocks.TitleBlockEditorOpening.Key("dcad.base", StandardTitleBlock.Id);
        var editor = new Dcad.Modules.Library.TitleBlocks.TitleBlockEditorViewModel(shell.Host, Dcad.Modules.Library.TitleBlocks.TitleBlockEditorOpening.Session(shell.Host, key));
        var view = new Dcad.Modules.Library.Frames.DrawingEditorView { DataContext = editor };

        Assert.True(editor.IsReadOnly); // the shell's fixed library service has no writable source
        Assert.Equal((180.0, 40.0), (editor.Page.Format.WidthMm, editor.Page.Format.HeightMm));
        Assert.NotNull(view);
    }

    [AvaloniaFact]
    public void TheEditor_LoadsItsView_AndAFieldTypedIntoChangesThePageItDraws()
    {
        var shell = Shell();
        var session = PlotFrameEditorOpening.Session(shell.Host, "|" + PlotFrameDefaults.A3LandscapeId);
        var editor = new PlotFrameEditorViewModel(shell.Host, session, "en");
        var view = new Dcad.Modules.Library.Frames.DrawingEditorView { DataContext = editor };
        var left = editor.Sections.SelectMany(section => section.Fields).Single(f => f.Key == "marginLeft");

        left.Value = "30";
        left.Commit();
        editor.Undo();
        editor.Redo();

        Assert.Equal(30, editor.Frame.Format.MarginLeftMm);
        Assert.True(editor.IsDirty);
        Assert.NotNull(view);
    }

    [AvaloniaFact]
    public void AThumbnail_HasTheProportionsOfThePaper()
    {
        var a4 = PlotFrameDefaults.Shipped[PlotFrameDefaults.DcadA4LandscapeId];

        using var picture = PlotFrameThumbnail.Render(a4, null, 400);

        Assert.Equal(400, picture.PixelSize.Width);
        Assert.Equal((int)Math.Round(400 * a4.Format.HeightMm / a4.Format.WidthMm), picture.PixelSize.Height);
    }

    [AvaloniaFact]
    public void ABrokenPaperSize_GetsABoundedPicture()
    {
        var thin = PlotFrameDefaults.Shipped[PlotFrameDefaults.DcadA3LandscapeId] with { Format = PlotFrameDefaults.Shipped[PlotFrameDefaults.DcadA3LandscapeId].Format with { WidthMm = 4, HeightMm = 297 } };
        var zero = thin with { Format = thin.Format with { WidthMm = 0, HeightMm = 0 } };

        using var a = PlotFrameThumbnail.Render(thin, null, 420);
        using var b = PlotFrameThumbnail.Render(zero, null, 420);

        Assert.True(a.PixelSize.Height <= 420 * 3);
        Assert.True(b.PixelSize.Width > 0 && b.PixelSize.Height > 0);
    }
}

