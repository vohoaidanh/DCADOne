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
using Dcad.Modules.Library.Templates;

namespace Dcad.App.Tests;

/// <summary>CR-34 T3: the views of the page of templates and its form load, bind and draw (the logic is tested in the module's own tests).</summary>
public sealed class TemplateViewsTests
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
        using var page = new TemplatesViewModel(shell.Host, "en");
        var view = new TemplatesView { DataContext = page };

        Assert.NotEmpty(page.Cards);
        Assert.All(page.Cards, card => Assert.True(card.Thumbnail.PixelSize.Width > 0));
        Assert.NotNull(view);
    }

    [AvaloniaFact]
    public void TheForm_LoadsItsDialog_AndDrawsThePreviewOfWhatItMakes()
    {
        var shell = Shell();
        var draft = TemplateDraft.Blank();
        draft.Id = "acme/preview";
        draft.RevisionTable = true;
        using var form = new TemplateFormViewModel(shell.Host, draft, isNew: true, fixedTarget: null, "en");
        var dialog = new TemplateFormDialog { DataContext = form };

        Assert.NotNull(form.Preview);
        var first = form.Preview!.PixelSize;
        draft.UsePaper("A4", PaperOrientation.Portrait);
        Assert.True(form.Preview!.PixelSize.Height > form.Preview.PixelSize.Width);
        Assert.NotEqual(first, form.Preview.PixelSize);
        Assert.NotNull(dialog);
    }

    [AvaloniaFact]
    public void AThumbnail_HasTheProportionsOfThePaper()
    {
        var a4 = SheetTemplateDefaults.Shipped[SheetTemplateDefaults.DcadA4LandscapeId];

        using var picture = TemplateThumbnail.Render(a4, null, 400);

        Assert.Equal(400, picture.PixelSize.Width);
        Assert.Equal((int)Math.Round(400 * a4.HeightMm / a4.WidthMm), picture.PixelSize.Height);
    }

    [AvaloniaFact]
    public void ABrokenPaperSize_GetsABoundedPicture()
    {
        var thin = SheetTemplateDefaults.Shipped[SheetTemplateDefaults.DcadA3LandscapeId] with { WidthMm = 4, HeightMm = 297 };
        var zero = thin with { WidthMm = 0, HeightMm = 0 };

        using var a = TemplateThumbnail.Render(thin, null, 420);
        using var b = TemplateThumbnail.Render(zero, null, 420);

        Assert.True(a.PixelSize.Height <= 420 * 3);
        Assert.True(b.PixelSize.Width > 0 && b.PixelSize.Height > 0);
    }
}

