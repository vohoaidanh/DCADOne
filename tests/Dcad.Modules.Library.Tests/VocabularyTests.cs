// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.Core;
using Dcad.Core.Library;
using Dcad.Modules.Library.Parts.Vocabulary;

namespace Dcad.Modules.Library.Tests;

/// <summary>P9: product groups and function types of a library of the user's own, edited as tables.</summary>
public sealed class VocabularyTests
{
    private static (VocabularyPageViewModel Page, FakeLibraryService Library) Page(IVocabulary vocabulary)
    {
        var library = Samples.Service();
        return (new VocabularyPageViewModel(new TestHost(library), vocabulary), library);
    }

    private static int Column(VocabularyPageViewModel page, string key) => page.Columns.ToList().FindIndex(c => c.Key == key);

    [Fact]
    public void OnlyTheUsersWritableLibraries_AreOffered()
    {
        var (page, _) = Page(new ProductGroupVocabulary());

        Assert.Equal(["user.local"], page.Sources.Select(s => s.Id));
    }

    [Fact]
    public void AGroupIsAddedAndTyped_AndSavedAsTheLibrarysWholeList()
    {
        var (page, library) = Page(new ProductGroupVocabulary());

        page.AddCommand.Execute(null);
        var row = page.Rows.Single();
        row.Cells[Column(page, "id")].Text = "electrical/relays/latching";
        row.Cells[Column(page, "name.en")].Text = "Latching relay";
        row.Cells[Column(page, "functions")].Text = "user/latch, dcad/contact-co";
        row.Cells[Column(page, "kind")].Text = "not a kind";
        page.SaveCommand.Execute(null);

        var group = Assert.Single(library.Groups["user.local"]);
        Assert.Equal(("electrical/relays/latching", "Latching relay"), (group.Id.Value, group.Names["en"]));
        Assert.Equal(2, group.Functions.Count);
        Assert.Null(group.Kind);
        Assert.False(page.IsDirty);
    }

    [Fact]
    public void AFunctionTypeThatDoesNotHoldTogether_OrAnIdTwice_IsNotSaved()
    {
        var (page, library) = Page(new FunctionTypeVocabulary());

        page.AddCommand.Execute(null);
        page.AddCommand.Execute(null);
        page.Rows[1].Cells[Column(page, "id")].Text = page.Rows[0].Cells[Column(page, "id")].Text;
        page.SaveCommand.Execute(null);
        Assert.True(page.MessageIsError);

        page.DeleteCommand.Execute(null);
        page.Rows[0].Cells[Column(page, "minPoints")].Text = "2";
        page.SaveCommand.Execute(null);
        Assert.True(page.MessageIsError); // points and a least count both
        Assert.False(library.Types.ContainsKey("user.local"));

        page.Rows[0].Cells[Column(page, "points")].Text = string.Empty;
        page.Rows[0].Cells[Column(page, "links")].Text = "1-2 Coil";
        page.SaveCommand.Execute(null);
        Assert.Equal(2, Assert.Single(library.Types["user.local"]).MinPoints);
    }

    [Fact]
    public void Links_AreReadAsPointsAndKind_ShortWhenLeftOut()
    {
        var links = FunctionTypeVocabulary.Links("A1-A2 Coil; 11-14 contactno;3-4");

        Assert.Equal([new FunctionLink("A1", "A2", InternalLinkKind.Coil), new("11", "14", InternalLinkKind.ContactNO), new("3", "4", InternalLinkKind.Short)], links);
        Assert.Null(FunctionTypeVocabulary.Links("A1 Coil"));
        Assert.Null(FunctionTypeVocabulary.Links("A1-A2 Nothing"));
    }
}
