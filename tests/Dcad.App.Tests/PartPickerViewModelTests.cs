// This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this
// file, You can obtain one at https://mozilla.org/MPL/2.0/.

using Dcad.App.ViewModels;
using Dcad.Core;
using Dcad.Core.Library;

namespace Dcad.App.Tests;

/// <summary>M5-T6: choosing a part from the project, the library or the built-in parts.</summary>
public sealed class PartPickerViewModelTests
{
    private static readonly Part Housing = new()
    {
        Id = PartId.Parse("te/2way-housing"),
        Manufacturer = "TE",
        Mpn = "2way-housing",
        Category = PartCategory.ConnectorHousing,
    };

    private static PartPickerViewModel NewPicker(params Part[] projectParts) =>
        new(projectParts, [TestParts.Lamp, TestParts.Relay, Housing]);

    [Fact]
    public void Offers_ProjectParts_LibraryParts_AndBuiltInParts()
    {
        var picker = NewPicker();

        var ids = picker.Results.Select(r => r.Part.Id).ToList();
        Assert.Contains(TestParts.Lamp.Id, ids);
        Assert.Contains(TestParts.Relay.Id, ids);
        Assert.Contains(BuiltInParts.Generic2Pin, ids);
        Assert.Contains(BuiltInParts.GenericDevice, ids);
    }

    [Fact]
    public void AProjectCopy_WinsOverTheLibraryCopy_AndIsListedOnce()
    {
        var projectLamp = TestParts.Lamp with { Description = "project copy" };

        var picker = NewPicker(projectLamp);

        var lamp = Assert.Single(picker.Results, r => r.Part.Id == TestParts.Lamp.Id);
        Assert.Equal("project copy", lamp.Description);
        Assert.Equal("Project", lamp.Source);
    }

    [Fact]
    public void PartsThatAreNeverADevice_AreNotOffered()
    {
        var picker = NewPicker();

        Assert.DoesNotContain(picker.Results, r => r.Part.Id == Housing.Id);
        Assert.DoesNotContain(picker.Categories, c => c.Value == PartCategory.ConnectorHousing);
    }

    [Theory]
    [InlineData("lamp-h4")]
    [InlineData("HELLA")]
    [InlineData("hella lamp")]
    public void Search_MatchesMpnManufacturerOrId_CaseInsensitively_AllTermsRequired(string text)
    {
        var picker = NewPicker();

        picker.SearchText = text;

        var result = Assert.Single(picker.Results);
        Assert.Equal(TestParts.Lamp.Id, result.Part.Id);
    }

    [Fact]
    public void Search_MatchesTheDescription()
    {
        var picker = NewPicker();

        picker.SearchText = "two-pin";

        Assert.Equal(BuiltInParts.Generic2Pin, Assert.Single(picker.Results).Part.Id);
    }

    [Fact]
    public void Search_WithATermThatMatchesNothing_ReturnsNothing()
    {
        var picker = NewPicker();

        picker.SearchText = "hella relay";

        Assert.Empty(picker.Results);
    }

    [Fact]
    public void CategoryFilter_LimitsTheResults()
    {
        var picker = NewPicker();

        picker.SelectedCategory = picker.Categories.Single(c => c.Value == PartCategory.Relay);

        Assert.Equal(TestParts.Relay.Id, Assert.Single(picker.Results).Part.Id);
    }

    [Fact]
    public void Filtering_KeepsTheSelectionWhileItIsStillListed_AndClearsItOtherwise()
    {
        var picker = NewPicker();
        picker.SelectedPart = picker.Results.Single(r => r.Part.Id == TestParts.Lamp.Id);

        picker.SearchText = "hella";
        Assert.Equal(TestParts.Lamp.Id, picker.SelectedPart?.Part.Id);

        picker.SearchText = "bosch";
        Assert.Null(picker.SelectedPart);
    }

    [Fact]
    public void Select_ClearsTheFilters_AndSelectsThePart()
    {
        var picker = NewPicker();
        picker.SearchText = "bosch";

        Assert.True(picker.Select(BuiltInParts.GenericDevice));

        Assert.Equal(string.Empty, picker.SearchText);
        Assert.Null(picker.SelectedCategory?.Value);
        Assert.Equal(BuiltInParts.GenericDevice, picker.SelectedPart?.Part.Id);
    }
}
